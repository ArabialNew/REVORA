using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace Revora {
    // Control traffic is reliable and ordered. A stale position must never block
    // a newer one. Keep both channels below the path MTU, including Relay/DTLS.
    internal enum Message : byte {
        Challenge,Join,Reject,Welcome,Room,Ready,Chat,Load,Loaded,Start,Return,
        Warp,Teleport,Reset,Bye,Ping,Pong,Input,Cars,Flow,Handling
    }

    internal sealed class Packet {
        public const int Limit=1160;
        public readonly byte[] Bytes=new byte[Limit];
        readonly MemoryStream stream;
        public readonly BinaryWriter W;
        public readonly BinaryReader R;
        public int Size=>(int)stream.Position;
        public Packet(){
            stream=new MemoryStream(Bytes);
            W=new BinaryWriter(stream);R=new BinaryReader(stream);
        }
        public BinaryWriter Begin(Message m){
            stream.Position=0;W.Write((byte)m);return W;
        }
        public BinaryReader Read(int size){
            stream.SetLength(size);stream.Position=0;return R;
        }
        public static string Text(BinaryReader r,int length){
            string value=r.ReadString();
            if(value.Length>length)throw new InvalidDataException();
            foreach(char c in value)if(char.IsControl(c) || c=='<' || c=='>')throw new InvalidDataException();
            return value;
        }
        public static int Index(BinaryReader r,int count){
            int i=r.ReadByte();
            if(i>=count)throw new InvalidDataException();
            return i;
        }
        public static float Number(BinaryReader r,float max){
            float f=r.ReadSingle();
            if(!(Mathf.Abs(f)<=max))throw new InvalidDataException();
            return f;
        }
    }

    internal sealed class RoomLink : IDisposable {
        public const ushort Port=28470;
        public const int Protocol=0x52455605;
        public readonly Packet Out=new();
        readonly Packet input=new();
        NetworkDriver driver;
        NetworkPipeline ordered;
        public NetworkConnection Server;
        public bool Active=>driver.IsCreated;
        public bool Hosting {get;private set;}
        public bool Pending {get;private set;}
        public bool Relay {get;private set;}
        public string Code {get;private set;}="";
        public string Address {get;private set;}="";
        public Action<NetworkConnection> Connected,Lost;
        public Action<NetworkConnection,Message,BinaryReader> Receive;
        public Action<string> Failed;
        public Action Listening;
        int generation;
        readonly Dictionary<NetworkConnection,float> closing=new();
        readonly List<NetworkConnection> expired=new();
        static readonly string alphabet="0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        // A direct invitation contains an IPv4 address and checksum. It does
        // not pretend to traverse NAT. Actual cloud codes are issued by Relay.
        public static string DirectCode(IPAddress address){
            uint n=0;
            foreach(byte b in address.GetAddressBytes())n=(n<<8)|b;
            string s="";
            for(int i=0;i<7;i++){s=alphabet[(int)(n&31)]+s;n>>=5;}
            int sum=0;foreach(char c in s)sum=(sum*17+c)%32;
            return "IP-"+s+alphabet[sum];
        }
        public static bool Direct(string value,out IPAddress address){
            value=value.Trim().ToUpperInvariant();address=null;
            if(value.StartsWith("IP-") && value.Length==11){
                long n=0;
                for(int i=3;i<10;i++){
                    int k=alphabet.IndexOf(value[i]);if(k<0)return false;
                    n=(n<<5)+(uint)k;
                }
                address=new IPAddress(new[]{(byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n});
                if(DirectCode(address)!=value)return false;
            }else if(value.Split('.').Length!=4 || !IPAddress.TryParse(value,out address))return false;
            return address.AddressFamily==AddressFamily.InterNetwork && address.GetAddressBytes()[0] is >0 and <224;
        }
        public static List<IPAddress> Addresses(){
            var list=new List<IPAddress>();
            try{
                foreach(var ip in Dns.GetHostAddresses(Dns.GetHostName()))
                    if(ip.AddressFamily==AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))list.Add(ip);
            }catch(SocketException){}
            if(list.Count==0)list.Add(IPAddress.Loopback);
            return list;
        }
        public void Open(bool host,bool cloud,string target){
            Dispose();Hosting=host;Relay=cloud;
            if(cloud){
                if(string.IsNullOrEmpty(Application.cloudProjectId)){
                    Failed("Relay не привязан. Выберите IP / LAN или подключите проект Unity Cloud.");return;
                }
                Pending=true;OpenCloud(generation,target);return;
            }
            if(!Direct(target,out var ip)){Failed("Проверьте IPv4 или код IP-XXXXXXXX.");return;}
            Address=ip.ToString();Code=DirectCode(ip);
            try{Bind(default);}catch(Exception e){Error(e);}
        }
        async void OpenCloud(int attempt,string target){
            try{
                if(UnityServices.State!=ServicesInitializationState.Initialized)await UnityServices.InitializeAsync();
                if(attempt!=generation)return;
                if(!AuthenticationService.Instance.IsSignedIn)await AuthenticationService.Instance.SignInAnonymouslyAsync();
                if(attempt!=generation)return;
                RelayServerData relay;
                if(Hosting){
                    var allocation=await RelayService.Instance.CreateAllocationAsync(7);
                    if(attempt!=generation)return;
                    var code=await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                    if(attempt!=generation)return;
                    Code=code;relay=allocation.ToRelayServerData("dtls");
                }else{
                    var allocation=await RelayService.Instance.JoinAllocationAsync(target);
                    if(attempt!=generation)return;
                    Code=target;relay=allocation.ToRelayServerData("dtls");
                }
                Bind(relay);
            }catch(Exception e){if(attempt==generation)Error(e);}
        }
        void Error(Exception e){
            LogError(e);
            string reason=Relay?"Relay недоступен. Проверьте проект, подключение и код комнаты.":"Не удалось открыть UDP. Проверьте адрес и порт "+Port+".";
            Dispose();Failed(reason);
        }
        static void LogError(Exception e){
            var detail=e is RequestFailedException rpc?" ("+rpc.ErrorCode+")":"";
            Debug.LogWarning("REVORA transport: "+e.GetType().Name+detail);
        }
        void Bind(RelayServerData data){
            var settings=new NetworkSettings();
            try{
                settings.WithNetworkConfigParameters(connectTimeoutMS:650,maxConnectAttempts:12,
                    disconnectTimeoutMS:20000,heartbeatTimeoutMS:450,reconnectionTimeoutMS:1800,
                    sendQueueCapacity:256,receiveQueueCapacity:256);
                if(Relay)settings.WithRelayParameters(ref data);
                if(RoomTest.Enabled && (RoomTest.Latency!=0 || RoomTest.Loss!=0 || RoomTest.Outage))
                    settings.WithNetworkSimulatorParameters(sendPacketLossPercent:RoomTest.Loss,
                        sendDelayMS:(uint)RoomTest.Latency/2,sendJitterMS:(uint)RoomTest.Latency/12);
                driver=NetworkDriver.Create(settings);
            }finally{settings.Dispose();}
            ordered=driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            var endpoint=NetworkEndpoint.AnyIpv4;
            if(Hosting && !Relay)endpoint.Port=Port;
            if(driver.Bind(endpoint)!=0)throw new IOException();
            if(Hosting){
                if(driver.Listen()!=0)throw new IOException();
                if(!Relay)Listening();
            }else Server=Relay?driver.Connect():driver.Connect(NetworkEndpoint.Parse(Address,Port));
        }
        internal void InterruptTest(bool interrupted){
            if(!RoomTest.Enabled || !RoomTest.Outage)return;
            driver.ModifyNetworkSimulatorParameters(new NetworkSimulatorParameter{
                ReceivePacketLossPercent=interrupted?100:0,SendPacketLossPercent=interrupted?100:RoomTest.Loss,
                SendDelayMS=(uint)RoomTest.Latency/2,SendJitterMS=(uint)RoomTest.Latency/12
            });
        }
        public void Send(NetworkConnection c,bool reliable=true){
            if(!Active || !c.IsCreated)return;
            int result=driver.BeginSend(reliable?ordered:NetworkPipeline.Null,c,out var w,Out.Size);
            if(result!=0){if(reliable)Drop(c);return;}
            for(int i=0,n=Out.Size;i<n;i++)w.WriteByte(Out.Bytes[i]);
            if(driver.EndSend(w)<0 && reliable)Drop(c);
        }
        public void Drop(NetworkConnection c){
            if(Active && c.IsCreated)closing.TryAdd(c,Time.realtimeSinceStartup+.36f);
        }
        public void Update(){
            if(!Active)return;
            driver.ScheduleUpdate().Complete();
            if(Relay){
                var status=driver.GetRelayConnectionStatus();
                if(status==RelayConnectionStatus.AllocationInvalid){Failed("Срок действия комнаты Relay истёк.");return;}
                if(Pending && status==RelayConnectionStatus.Established){
                    Pending=false;if(Hosting)Listening();
                }
            }
            if(Hosting){
                NetworkConnection c;
                while((c=driver.Accept()).IsCreated)Connected(c);
            }
            while(Active){
                var type=driver.PopEvent(out var c,out var data);
                if(type==NetworkEvent.Type.Empty)break;
                if(type==NetworkEvent.Type.Disconnect){closing.Remove(c);Lost(c);continue;}
                if(closing.ContainsKey(c))continue;
                if(type==NetworkEvent.Type.Connect){if(!Hosting)Connected(c);continue;}
                if(type!=NetworkEvent.Type.Data || data.Length<1 || data.Length>Packet.Limit)continue;
                var r=input.Read(data.Length);
                for(int i=0;i<data.Length;i++)input.Bytes[i]=data.ReadByte();
                try{Receive(c,(Message)r.ReadByte(),r);}
                catch(Exception e) when(e is IOException or ArgumentException or FormatException or InvalidDataException){
                    Drop(c);
                }
            }
            expired.Clear();
            foreach(var pair in closing)if(pair.Value<=Time.realtimeSinceStartup)expired.Add(pair.Key);
            foreach(var c in expired){
                if(!Active)break;
                closing.Remove(c);driver.Disconnect(c);Lost(c);
            }
        }
        public void Dispose(){
            generation++;Pending=false;closing.Clear();
            if(Active){driver.ScheduleFlushSend().Complete();driver.Dispose();driver=default;}
            Server=default;Code=Address="";
        }
    }

    internal sealed class LanRooms : IDisposable {
        const int Discovery=RoomLink.Port+1;
        const string Query="REVORA/5?";
        UdpClient socket;
        float next;
        public struct Offer {public string address,label;public float expires;}
        public readonly List<Offer> Found=new();
        public void Open(bool host){
            Dispose();
            try{
                socket=new UdpClient(host?Discovery:0){EnableBroadcast=true};
                socket.Client.Blocking=false;
            }catch(SocketException){Dispose();}
        }
        public void Tick(string offer){
            if(socket==null)return;
            float now=Time.realtimeSinceStartup;
            try{
                if(offer==null && now>=next){
                    next=now+1.5f;
                    var query=Encoding.ASCII.GetBytes(Query);
                    socket.Send(query,query.Length,new IPEndPoint(IPAddress.Broadcast,Discovery));
                    socket.Send(query,query.Length,new IPEndPoint(IPAddress.Loopback,Discovery));
                }
                for(int i=Found.Count-1;i>=0;i--)if(Found[i].expires<now)Found.RemoveAt(i);
                for(int i=0;i<24 && socket.Available>0;i++){
                    IPEndPoint from=null;
                    byte[] data=socket.Receive(ref from);
                    if(data.Length>240)continue;
                    string s=Encoding.UTF8.GetString(data);
                    if(offer!=null && s==Query){
                        byte[] reply=Encoding.UTF8.GetBytes("REVORA/5!"+offer);
                        socket.Send(reply,reply.Length,from);
                    }else if(offer==null && s.StartsWith("REVORA/5!") && from.Port==Discovery){
                        string ip=from.Address.ToString();
                        int k=Found.FindIndex(x=>x.address==ip);
                        var entry=new Offer{address=ip,label=s.Substring(9).Replace('\n',' ').Replace('\r',' '),expires=now+4};
                        if(k>=0)Found[k]=entry;else if(Found.Count<32)Found.Add(entry);
                    }
                }
            }catch(SocketException){}
        }
        public void Dispose(){socket?.Close();socket=null;next=0;Found.Clear();}
    }
}
