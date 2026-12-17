using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Unity.Networking.Transport;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Revora {
    internal sealed partial class RoadRoom {
        internal enum Stage {Offline,Connecting,Lobby,Loading,Countdown,Drive}
        internal enum Page {None,Home,Create,Join,Search,Lobby,Options,Members,Map,Chat,Pause,Wait}
        internal readonly RoomLink link=new();
        readonly LanRooms lan=new();
        readonly M6View view;
        readonly M6Drive car;
        internal readonly RoomDriver[] drivers=new RoomDriver[8];
        readonly Dictionary<NetworkConnection,(byte[] nonce,float deadline)> waiting=new();
        readonly List<NetworkConnection> stale=new();
        readonly List<string> chat=new();
        readonly List<System.Net.IPAddress> addresses;
        internal Stage stage;
        internal Page page;
        internal int local=-1,map,spawn,sunset,weather,density,limit=8,cap=1500;
        internal bool hits=true,allowWarp,cloud=true;
        internal string nick,password="",target="";
        string notice="";
        int address,round;
        float timeout,beginAt,heard,pingAt,noticeUntil,changed;
        int savedMap,savedSpawn,savedSun,savedWeather,savedDensity;
        bool passwordSet;
        internal bool Host=>local==0;
        internal bool Active=>stage!=Stage.Offline;
        internal bool Racing=>stage>=Stage.Loading;
        internal bool Driving=>stage==Stage.Drive && drivers[local]?.placed==true;
        internal bool Blocked=>Racing && (page!=Page.None || !Application.isFocused && !Application.isBatchMode || !Host && Now-heard>1.5f);
        internal int Count {get{int n=0;foreach(var d in drivers)if(d!=null)n++;return n;}}
        static float Now=>Time.realtimeSinceStartup;
        Packet Out=>link.Out;
        public RoadRoom(M6View v){
            view=v;car=v.m6;car.Room=this;
            nick=PlayerPrefs.GetString("RoomNick","Driver "+UnityEngine.Random.Range(100,999));
            nick=Clean(nick,16);
            map=v.Map;spawn=v.Spawn;sunset=Prefs.Sunset;weather=Prefs.Weather;density=v.Traffic.Level;
            addresses=RoomLink.Addresses();
            cloud=!string.IsNullOrEmpty(Application.cloudProjectId);
            link.Connected=Connected;link.Lost=Lost;link.Receive=Receive;link.Failed=Leave;
            link.Listening=()=>{
                local=0;stage=Stage.Lobby;passwordSet=password.Length>0;
                drivers[0]=new RoomDriver{id=0,name=nick,spec=CarSpec.From(car),ready=true};
                if(!cloud)lan.Open(true);
                Open(Page.Lobby);
            };
        }
        static string Clean(string text,int limit){
            var s=new StringBuilder();
            foreach(char c in text){
                if(!char.IsControl(c) && !char.IsSurrogate(c) && c!='<' && c!='>')s.Append(c);
                if(s.Length==limit)break;
            }
            return s.ToString();
        }
        internal void Connect(bool host){
            if(Active)return;
            nick=Clean(nick,16).Trim();target=target.Trim().ToUpperInvariant();
            if(nick.Length==0){Notify("Введите никнейм.");return;}
            if(!host && target.Length==0){Notify("Введите код комнаты или IP.");return;}
            if(!host)cloud=!target.StartsWith("IP-") && !target.Contains(".");
            if(!Application.isBatchMode && !RoomTest.Enabled)PlayerPrefs.SetString("RoomNick",nick);
            savedMap=view.Map;savedSpawn=view.Spawn;savedSun=Prefs.Sunset;savedWeather=Prefs.Weather;savedDensity=view.Traffic.Level;
            stage=Stage.Connecting;timeout=Now+35;heard=Now;notice="";chat.Clear();lan.Dispose();
            Application.runInBackground=true;
            Open(Page.Wait);
            link.Open(host,cloud,host?addresses[address].ToString():target);
        }
        void Notify(string text){notice=text;noticeUntil=Now+5;refresh=0;}
        static byte[] Proof(string password,byte[] challenge){
            using var mac=new HMACSHA256(Encoding.UTF8.GetBytes(password));
            return mac.ComputeHash(challenge);
        }
        void Connected(NetworkConnection c){
            if(!Host)return;
            if(waiting.Count>=12){link.Drop(c);return;}
            var challenge=Guid.NewGuid().ToByteArray();
            waiting[c]=(challenge,Now+8);
            var w=Out.Begin(Message.Challenge);w.Write(RoomLink.Protocol);w.Write(challenge);link.Send(c);
        }
        RoomDriver Find(NetworkConnection c){
            for(int i=1;i<8;i++)if(drivers[i]!=null && drivers[i].socket==c)return drivers[i];
            return null;
        }
        void Lost(NetworkConnection c){
            waiting.Remove(c);
            if(!Host){if(Active)Leave("Соединение с хостом потеряно.");return;}
            var d=Find(c);
            if(d==null)return;
            RemoveDriver(d.id);BroadcastRoom();TryStart();
        }
        void RemoveDriver(int id){
            drivers[id]?.Remove();drivers[id]=null;
            view.Sound.Mix.Remote(id,0,0,0,0,false,0);
        }
        void Reject(NetworkConnection c,string why){
            Out.Begin(Message.Reject).Write(why);link.Send(c);link.Drop(c);
        }
        internal void Kick(int id){
            if(!Host || id<=0 || id>=8 || drivers[id]==null)return;
            var c=drivers[id].socket;Reject(c,"Хост исключил вас из комнаты.");Lost(c);
        }
        void Admit(NetworkConnection c,BinaryReader r){
            if(!waiting.Remove(c,out var pending))return;
            if(r.ReadInt32()!=RoomLink.Protocol){Reject(c,"Другая версия REVORA.");return;}
            byte[] proof=r.ReadBytes(32);
            if(!CryptographicOperations.FixedTimeEquals(proof,Proof(password,pending.nonce))){Reject(c,"Неверный пароль.");return;}
            string name=Packet.Text(r,16).Trim();var spec=CarSpec.Read(r);
            if(Count>=limit){Reject(c,"Комната заполнена.");return;}
            if(name.Length==0){Reject(c,"Укажите никнейм.");return;}
            int slot=Array.IndexOf(drivers,null);
            foreach(var member in drivers)if(member!=null && member.name==name){
                name=Clean(name,12)+" #"+(slot+1);break;
            }
            var d=drivers[slot]=new RoomDriver{id=slot,socket=c,name=name,spec=spec,ready=Racing,joined=Now};
            Out.Begin(Message.Welcome).Write((byte)slot);link.Send(c);BroadcastRoom();
            if(Racing)SendLoad(c);
        }
        void Broadcast(bool ordered=true){
            for(int i=1;i<8;i++)if(drivers[i]!=null)link.Send(drivers[i].socket,ordered);
        }
        void BroadcastRoom(){
            if(!Host)return;
            var w=Out.Begin(Message.Room);
            w.Write((byte)map);w.Write((byte)spawn);w.Write((byte)sunset);w.Write((byte)weather);w.Write((byte)density);
            w.Write((byte)limit);w.Write((ushort)cap);w.Write(hits);w.Write(allowWarp);w.Write(passwordSet);
            foreach(var d in drivers){
                w.Write(d!=null);if(d==null)continue;
                w.Write(d.name);w.Write(d.ready);w.Write(d.loaded);w.Write((ushort)Clamp(d.ping,0,65535));d.spec.Write(w);
            }
            Broadcast();refresh=0;
        }
        void ReadRoom(BinaryReader r){
            int m=Packet.Index(r,2),start=Packet.Index(r,4);
            if(Racing && (m!=map || start!=spawn))throw new InvalidDataException();
            map=m;spawn=start;sunset=Packet.Index(r,2);weather=Packet.Index(r,3);density=Packet.Index(r,4);
            limit=Packet.Index(r,9);cap=Clamp((int)r.ReadUInt16(),727,1500);
            hits=r.ReadBoolean();allowWarp=r.ReadBoolean();passwordSet=r.ReadBoolean();
            for(int i=0;i<8;i++){
                if(!r.ReadBoolean()){if(drivers[i]!=null)RemoveDriver(i);continue;}
                var d=drivers[i]??=new RoomDriver{id=i};
                d.name=Packet.Text(r,16);d.ready=r.ReadBoolean();d.loaded=r.ReadBoolean();d.ping=r.ReadUInt16();d.spec=CarSpec.Read(r);
            }
            if(local<1 || drivers[local]==null || drivers[0]==null)throw new InvalidDataException();
            if(stage==Stage.Connecting){stage=Stage.Lobby;Open(Page.Lobby);}
            if(Racing)ApplySettings();
            refresh=0;
        }
        internal void Settings(bool resetReady=false){
            if(!Host)return;
            if(resetReady && !Racing)foreach(var d in drivers)if(d!=null && d.id>0)d.ready=false;
            if(Racing)ApplySettings();
            BroadcastRoom();
        }
        void ApplySettings(){
            if(Prefs.Weather!=weather || Prefs.Sunset!=sunset){
                Prefs.Weather=weather;Prefs.Sunset=sunset;view.Atmosphere();
            }
            car.Setup.SessionLimit=cap;
            if(Racing && !view.Loading)view.Traffic.ChangeRoomDensity(density);
        }
        void Line(string text){
            if(chat.Count==40)chat.RemoveAt(0);
            chat.Add(text);refresh=0;
            if(page==Page.None)Notify(text);
        }
        void Publish(RoomDriver sender,string text){
            if(sender.chatAt>Now || string.IsNullOrWhiteSpace(text))return;
            sender.chatAt=Now+.4f;
            string msg=sender.name+"  ·  "+text;
            Line(msg);Out.Begin(Message.Chat).Write(msg);Broadcast();
        }
        internal void Chat(string text){
            text=Clean(text,120).Trim();if(text.Length==0 || local<0)return;
            if(Host)Publish(drivers[0],text);
            else{Out.Begin(Message.Chat).Write(text);link.Send(link.Server);}
        }
        internal void Ready(){
            if(Host || stage!=Stage.Lobby)return;
            Out.Begin(Message.Ready).Write(!drivers[local].ready);link.Send(link.Server);
        }
        internal void HandlingChanged(){
            if(local<0)return;
            if(Host){
                drivers[0].spec.turn=car.TurnSpeed;drivers[0].spec.release=car.ReturnSpeed;drivers[0].spec.stability=car.Stability;
                return;
            }
            var w=Out.Begin(Message.Handling);
            w.Write((byte)car.TurnSpeed);w.Write((byte)car.ReturnSpeed);w.Write((byte)car.Stability);
            link.Send(link.Server);
        }
        void Receive(NetworkConnection c,Message m,BinaryReader r){
            if(Host){
                if(m==Message.Join){Admit(c,r);return;}
                var d=Find(c);if(d==null)return;
                switch(m){
                    case Message.Bye:link.Drop(c);Lost(c);break;
                    case Message.Ready:
                        if(stage==Stage.Lobby){d.ready=r.ReadBoolean();BroadcastRoom();}
                        break;
                    case Message.Chat:Publish(d,Packet.Text(r,120));break;
                    case Message.Handling:
                        d.spec.turn=Clamp((int)r.ReadByte(),50,200);
                        d.spec.release=Clamp((int)r.ReadByte(),50,200);
                        d.spec.stability=Clamp((int)r.ReadByte(),30,150);
                        if(d.car){
                            d.car.TurnSpeed=d.spec.turn;d.car.ReturnSpeed=d.spec.release;d.car.Stability=d.spec.stability;
                        }
                        break;
                    case Message.Loaded:
                        if(Racing && r.ReadInt32()==round && !d.loaded){
                            d.loaded=true;BroadcastRoom();
                            if(stage==Stage.Loading)TryStart();
                            else{SpawnDriver(d,drivers[0]);SendStart(c);}
                        }
                        break;
                    case Message.Teleport:
                        if(Driving && allowWarp && d.placed && d.moveAt<=Now)Move(d,Packet.Index(r,8));
                        break;
                    case Message.Reset:
                        if(Driving && d.placed && d.moveAt<=Now)Move(d,d.id);
                        break;
                    case Message.Input:
                        if(Driving && d.placed && r.ReadInt32()==round && r.ReadInt32()==d.warp){
                            int seq=r.ReadInt32();if(seq<=d.lastInput)return;
                            d.control=Control.Read(r);d.lastInput=seq;d.received=Now;
                        }
                        break;
                    case Message.Ping:
                        float stamp=Packet.Number(r,1e8f);d.ping=r.ReadUInt16();
                        var w=Out.Begin(Message.Pong);w.Write(stamp);w.Write(Now);link.Send(c,false);break;
                }
                return;
            }
            if(c!=link.Server)return;
            heard=Now;
            if(m==Message.Reject){Leave(Packet.Text(r,128));return;}
            if(m==Message.Bye){Leave("Хост закрыл комнату.");return;}
            if(m==Message.Challenge && stage==Stage.Connecting){
                if(r.ReadInt32()!=RoomLink.Protocol){Leave("Другая версия REVORA.");return;}
                var nonce=r.ReadBytes(16);if(nonce.Length!=16)throw new InvalidDataException();
                var w=Out.Begin(Message.Join);w.Write(RoomLink.Protocol);w.Write(Proof(password,nonce));w.Write(nick);
                CarSpec.From(car).Write(w);link.Send(c);return;
            }
            if(m==Message.Welcome && stage==Stage.Connecting){
                int slot=Packet.Index(r,8);if(slot==0)throw new InvalidDataException();
                local=slot;pingAt=0;return;
            }
            if(local<1)return;
            switch(m){
                case Message.Room:ReadRoom(r);break;
                case Message.Chat:Line(Packet.Text(r,144));break;
                case Message.Load:if(stage==Stage.Lobby){round=r.ReadInt32();Load();}break;
                case Message.Return:Lobby();break;
                case Message.Start:
                    if(stage==Stage.Loading && r.ReadInt32()==round){
                        beginAt=Now+Max(0,Packet.Number(r,10)-ping*.0005f);stage=Stage.Countdown;
                    }
                    break;
                case Message.Warp:if(Racing && !view.Loading && r.ReadInt32()==round)ReadWarp(r);break;
                case Message.Cars:if(Racing && !view.Loading && r.ReadInt32()==round)ReadCars(r);break;
                case Message.Flow:if(Racing && !view.Loading && r.ReadInt32()==round)view.Traffic.ReadFlow(r,Offset);break;
                case Message.Pong:
                    float delay=Clamp((Now-Packet.Number(r,1e8f))*1000,0,5000);
                    ping=ping==0?delay:Lerp(ping,delay,.3f);
                    break;
            }
        }
        float ping;
        void SendLoad(NetworkConnection c){Out.Begin(Message.Load).Write(round);link.Send(c);}
        void SendStart(NetworkConnection c){
            var w=Out.Begin(Message.Start);w.Write(round);w.Write(Max(0,beginAt-Now));link.Send(c);
        }
        internal void Launch(){
            if(!Host || stage!=Stage.Lobby)return;
            foreach(var d in drivers)if(d!=null && !d.ready){Notify("Дождитесь готовности всех участников.");return;}
            round++;BroadcastRoom();
            foreach(var d in drivers)if(d!=null && d.id>0)SendLoad(d.socket);
            Load();
        }
        void Load(){
            stage=Stage.Loading;timeout=Now+45;sequence=lastFrame=0;sendCars=sendTraffic=Now;
            view.Map=map;view.Spawn=spawn;
            view.Traffic.Room=this;
            foreach(var d in drivers)if(d!=null){d.loaded=d.placed=false;d.joined=Now;}
            Open(Page.Wait);ApplySettings();view.Begin();
        }
        internal void Loaded(){
            if(!Racing)return;
            drivers[local].car=car;
            if(Host){view.Traffic.Hold(true);drivers[0].loaded=true;BroadcastRoom();TryStart();}
            else{Out.Begin(Message.Loaded).Write(round);link.Send(link.Server);}
        }
        void TryStart(){
            if(!Host || stage!=Stage.Loading)return;
            foreach(var d in drivers)if(d!=null && !d.loaded)return;
            foreach(var d in drivers)if(d!=null)SpawnDriver(d,null);
            beginAt=Now+3;stage=Stage.Countdown;
            foreach(var d in drivers)if(d!=null && d.id>0)SendStart(d.socket);
        }
        internal void Return(){
            if(!Host || view.Loading)return;
            Out.Begin(Message.Return);Broadcast();Lobby();BroadcastRoom();
        }
        void Lobby(){
            stage=Stage.Lobby;
            foreach(var d in drivers)if(d!=null){d.Remove();d.ready=d.id==0;}
            ClearWorld();view.Cluster.Home();Open(Page.Lobby);
        }
        void ClearWorld(){
            road.Clear();car.Setup.SessionLimit=1500;view.Traffic.Room=null;
            view.Traffic.EndRoom();view.Started=false;car.SoundHorn=view.Sound.Mix.Horn=false;
            ResetPrediction();
            for(int i=0;i<8;i++)view.Sound.Mix.Remote(i,0,0,0,0,false,0);
        }
        internal void Leave(string reason=""){
            if(!Active)return;
            if(link.Active && local>=0){
                Out.Begin(Message.Bye);if(Host)Broadcast();else link.Send(link.Server);
            }
            link.Dispose();lan.Dispose();waiting.Clear();
            foreach(var d in drivers)d?.Remove();
            Array.Clear(drivers,0,8);stage=Stage.Offline;local=-1;ping=0;
            ClearWorld();view.Map=savedMap;view.Spawn=savedSpawn;
            Prefs.Weather=savedWeather;Prefs.Sunset=savedSun;view.Atmosphere();
            view.Traffic.Set(savedDensity);view.Cluster.Home();
            Application.runInBackground=RoomTest.Enabled;
            password="";allowWarp=false;
            Open(Page.Home);Notify(reason);
        }
        internal void Close(){
            if(link.Active && local>=0){Out.Begin(Message.Bye);if(Host)Broadcast();else link.Send(link.Server);}
            link.Dispose();lan.Dispose();road.Clear();CloseUI();
        }
        internal void Tick(){
            if(Active){
                RecordStep();
                link.Update();
                if(stage==Stage.Connecting && Now>timeout)Leave("Хост не отвечает. Проверьте код или адрес.");
                if(Host){
                    stale.Clear();
                    foreach(var pair in waiting)if(Now>pair.Value.deadline)stale.Add(pair.Key);
                    foreach(var id in stale){waiting.Remove(id);link.Drop(id);}
                    if(!cloud && Now>=changed){
                        changed=Now+.12f;
                        lan.Tick(nick+"     "+(map==1?"Bayside":"Перевал")+"    "+Count+"/"+limit+(passwordSet?"   •   Пароль":""));
                    }
                    if(Now>=pingAt){pingAt=Now+2;BroadcastRoom();}
                    if(Racing)foreach(var d in drivers)if(d!=null && d.id>0 && !d.loaded && Now>d.joined+35)Kick(d.id);
                }else if(local>0){
                    if(Now>heard+20){Leave("Связь с хостом потеряна.");return;}
                    if(Now>=pingAt){
                        pingAt=Now+.8f;
                        var w=Out.Begin(Message.Ping);w.Write(Now);w.Write((ushort)ping);link.Send(link.Server,false);
                    }
                }
                if(stage==Stage.Loading && Now>timeout){Leave("Истекло время загрузки заезда.");return;}
                if(stage==Stage.Countdown && Now>=beginAt && drivers[local].placed){
                    if(Host)view.Traffic.Hold(false);
                    stage=Stage.Drive;Open(Page.None);
                }
                if(Racing && !view.Loading)WorldTick();
            }else if(page==Page.Search)lan.Tick(null);
            DrawUI();
        }
    }
}
