using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Unity.Services.Core;
using Unity.Services.Authentication;
using static UnityEngine.Mathf;

namespace Revora {
    // Opt-in standalone integration run. Test processes use the production
    // driver and serializer; only the invitation is exchanged via a local file.
    internal static class RoomTest {
        static readonly string[] args=Environment.GetCommandLineArgs();
        internal static readonly bool Enabled=Array.IndexOf(args,"-roomTest")>=0;
        internal static bool Headless=>Enabled && SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null;
        static string Arg(string key,string fallback){
            int i=Array.IndexOf(args,key);return i>=0 && i+1<args.Length?args[i+1]:fallback;
        }
        internal static string Role=>Arg("-roomTest","host");
        internal static IEnumerator Run(M6View view){
            Application.runInBackground=true;
            yield return null;
            var run=view.Room.Test();
            while(true){
                bool more;
                try{more=run.MoveNext();}
                catch(Exception e){Debug.LogError("ROOM TEST FAIL "+e);Application.Quit(1);yield break;}
                if(!more)break;
                yield return run.Current;
            }
            Application.Quit(0);
        }
        internal static string Folder=>Path.Combine(Application.temporaryCachePath,"RoomCheck"+Arg("-roomRun","0"));
        internal static int Players=>int.Parse(Arg("-roomPlayers","2"));
        internal static bool Relay=>Array.IndexOf(args,"-roomRelay")>=0;
        internal static bool Pass=>Array.IndexOf(args,"-roomPass")>=0;
        internal static readonly bool Outage=Array.IndexOf(args,"-roomOutage")>=0;
        internal static readonly bool Separate=Array.IndexOf(args,"-roomSeparate")>=0;
        internal static readonly bool Bench=Array.IndexOf(args,"-roomBench")>=0;
        internal static readonly bool Menu=Array.IndexOf(args,"-roomMenu")>=0;
        internal static readonly bool Ride=Array.IndexOf(args,"-roomRide")>=0;
        internal static readonly bool Contact=Array.IndexOf(args,"-roomContact")>=0;
        internal static readonly bool Discover=Array.IndexOf(args,"-roomDiscover")>=0;
        internal static int Latency=>Clamp(int.Parse(Arg("-roomDelay","0")),0,500);
        internal static int Loss=>Clamp(int.Parse(Arg("-roomLoss","0")),0,20);
    }

    internal sealed partial class RoadRoom {
        float testStart;
        int rideSamples,unloaded;
        float maxPitch,maxRoll,maxHeight,maxSpeedRide,maxErrorRide;
        void MeasureRide(M6Drive c){
            var b=c.Body;var p=b.position;
            var road=Quaternion.Inverse(Expressway.Facing(p.z))*b.rotation;
            maxPitch=Max(maxPitch,Abs(DeltaAngle(0,road.eulerAngles.x)));
            maxRoll=Max(maxRoll,Abs(DeltaAngle(0,road.eulerAngles.z)));
            maxHeight=Max(maxHeight,Abs(p.y-Expressway.Height(p.z)));
            maxSpeedRide=Max(maxSpeedRide,c.Kmh);
            maxErrorRide=Max(maxErrorRide,Error);
            rideSamples++;
            foreach(var wheel in c.wheels)if(!wheel.isGrounded){unloaded++;break;}
        }
        void TestInput(ref float pedal,ref float turn,ref bool hand){
            float t=Now-testStart;
            if(RoomTest.Ride){
                if(Host){pedal=turn=0;hand=true;return;}
                if(t>.5f)MeasureRide(car);
                var b=car.Body;
                float speed=Max(0,car.Speed),z=b.position.z+Max(10,speed*.45f);
                var target=Expressway.Point(z,Expressway.Lane(1,1));
                turn=Clamp(car.transform.InverseTransformPoint(target).x*.19f,-1,1);
                pedal=RoomTest.Contact?(t<6?1:0):t<17?1:t<20?-.86f:0;hand=false;
                return;
            }
            hand=false;pedal=t<4?.68f:0;
            turn=0;
            var p=car.Body.position;
            float ahead=p.z+12;
            float x=map==1?Expressway.Center(ahead)+Expressway.Lane(1,1):ForestPass.Center(ahead)+1.72f;
            turn=Clamp(car.transform.InverseTransformPoint(new Vector3(x,p.y,ahead)).x*.2f,-1,1);
        }
        internal IEnumerator Test(){
            string role=RoomTest.Role;bool host=role=="host";string folder=RoomTest.Folder;
            Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,"invite.txt");
            void Check(bool ok,string s){if(!ok)throw new Exception(s+" / "+stage+" / "+notice);}
            void Shot(string name){if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,role+name+".png"));}
            Keyboard keys=null;
            IEnumerator Tap(params Key[] buttons){
                foreach(var key in buttons){
                    InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return null;
                    InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
                }
            }
            if(RoomTest.Menu){
                InputSystem.settings=UnityEngine.Object.Instantiate(InputSystem.settings);
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                keys=InputSystem.AddDevice<Keyboard>();
            }
            Debug.Log($"ROOM TEST {role} cloud={Application.cloudProjectId} folder={folder}");
            cloud=RoomTest.Relay;nick="Driver "+role;password="Комната";
            if(RoomTest.Bench && host){
                view.SetPreset(5,false);
                Screen.SetResolution(1920,1080,FullScreenMode.FullScreenWindow);
            }
            if(cloud){
                var options=new InitializationOptions().SetProfile("revora-test-"+role);
                var init=UnityServices.InitializeAsync(options);
                while(!init.IsCompleted)yield return null;
                Check(!init.IsFaulted,"UGS initialization");
            }
            map=RoomTest.Pass?0:1;density=3;weather=2;cap=900;allowWarp=false;
            if(RoomTest.Ride){map=1;spawn=1;density=0;weather=0;hits=RoomTest.Contact;car.Manual=false;}
            float deadline=Now+65;
            if(host){
                Open(Page.Create);yield return null;Shot("Create");yield return null;
            }else{
                while(!File.Exists(path) && Now<deadline)yield return null;
                Check(File.Exists(path),"invitation");
                target=File.ReadAllText(path);
                if(RoomTest.Discover && role=="guest1"){
                    Open(Page.Search);
                    while(lan.Found.Count==0 && Now<deadline)yield return null;
                    Check(lan.Found.Count>0 && lan.Found[0].label.Contains("Driver host"),"LAN discovery");
                    target=lan.Found[0].address;
                    Debug.Log("ROOM LAN OK");
                }
                if(role=="late"){
                    while(!File.Exists(path+".drive") && Now<deadline)yield return null;
                }
                if(role=="wrong")password="Wrong";
            }
            Connect(host);
            while(stage==Stage.Connecting && Now<deadline)yield return null;
            if(role=="wrong"){Check(!Active && notice=="Неверный пароль.","password");Debug.Log("ROOM TEST OK rejected");yield break;}
            Check(stage>=Stage.Lobby,"connect");
            if(RoomTest.Menu){
                selected=0;
                yield return Tap(Key.DownArrow,Key.Enter);
                Check(page==Page.Pause && view.Cluster.Paused && Time.timeScale==0,"lobby settings");
                yield return Tap(Key.Escape);
                Check(page==Page.Lobby,"lobby settings back");
                yield return Tap(Key.Escape,Key.DownArrow,Key.DownArrow,Key.Enter);
                Check(page==Page.Options,"lobby room options");
                yield return Tap(Key.Escape,Key.Escape);
                Check(page==Page.Lobby && Time.timeScale==0,"lobby pause back");
            }
            if(host){
                File.WriteAllText(path+".tmp",cloud?link.Code:RoomLink.DirectCode(System.Net.IPAddress.Loopback));
                File.Move(path+".tmp",path);
                while((Count<RoomTest.Players || !AllReady()) && Now<deadline)yield return null;
                Check(Count>=RoomTest.Players && AllReady(),"ready");
                Chat("Старт");yield return new WaitForSecondsRealtime(.35f);Shot("Lobby");yield return null;Launch();
            }else if(role!="late"){Chat("Привет");Ready();}
            while(!Driving && Active && Now<deadline)yield return null;
            Check(Driving && Count>=2,"start");testStart=Now;
            Check(car.Setup.Hp<=cap && cap==900,"power");
            if(host)File.WriteAllText(path+".drive","1");
            if(role!="late")Check(chat.Count>=2,"chat");
            car.lamps.leftIndicator=true;car.lamps.lowBeam=true;
            if(RoomTest.Ride){
                if(RoomTest.Contact && host){
                    float z=car.Body.position.z+90;
                    Place(drivers[0],Expressway.Point(z,Expressway.Lane(1,1),.065f),Expressway.Facing(z));
                }
                float impact=0,settled=0,postSpeed=0;
                while(Now-testStart<(host?23:21)){
                    Check(Driving,"ride");
                    if(host && Now-testStart>.5f && Now-testStart<21)MeasureRide(drivers[1].car);
                    var c=host?drivers[1].car:car;
                    impact=Max(impact,c.Impact);
                    if(Now-testStart>10){
                        postSpeed=Max(postSpeed,c.Kmh);
                        settled=Max(settled,Vector3.Angle(c.Body.rotation*Vector3.up,Expressway.Facing(c.Body.position.z)*Vector3.up));
                    }
                    yield return null;
                }
                Debug.Log($"ROOM RIDE {role} speed={maxSpeedRide:F1} unloaded={unloaded}/{rideSamples} pitch={maxPitch:F2} roll={maxRoll:F2} height={maxHeight:F3} maxError={maxErrorRide:F2} ping={ping:F1}");
                if(!host)while(Driving && Now<deadline)yield return null;
                Leave();
                if(RoomTest.Contact){
                    Debug.Log($"ROOM CONTACT {role} impact={impact:F2} settledTilt={settled:F2} postSpeed={postSpeed:F1}");
                    Check((!host || impact>.1f) && maxSpeedRide>80 && settled<5 && postSpeed<maxSpeedRide*.8f,"contact recovery");
                }else Check(maxSpeedRide>200 && unloaded==0 && maxPitch<5 && maxRoll<6 && maxHeight<.25f,"suspension");
                Debug.Log("ROOM TEST OK "+role);yield break;
            }
            bool toggled=false,moved=false,opened=false,offline=false,recovered=false,split=false,denied=false,live=false,menuChecked=false;
            float maxSpeed=0,maxError=0;int samples=0;float worst=0;
            int received=0,peak=0,slow=0;
            int lastBefore=0;
            float window=0,minRate=float.PositiveInfinity;
            int windowFrames=0;
            while(Now-testStart<(host?21:15)){
                Check(Driving,"drive");
                float t=Now-testStart;
                maxSpeed=Max(maxSpeed,car.Kmh);
                if(t>1 && t<(RoomTest.Bench?5.9f:4)){
                    samples++;worst=Max(worst,Time.unscaledDeltaTime);maxError=Max(maxError,Error);
                    window+=Time.unscaledDeltaTime;windowFrames++;
                    if(Time.unscaledDeltaTime>1f/45)slow++;
                    if(window>=1){minRate=Min(minRate,windowFrames/window);window=0;windowFrames=0;}
                }
                if(!opened && t>3){if(!RoomTest.Bench)Shot("Drive");opened=true;}
                if(!RoomTest.Bench && t>4 && t<5 && page==Page.None){Open(Page.Map);Shot("Map");}
                if(t>5 && page==Page.Map)Open(Page.None);
                if(RoomTest.Menu && t>5 && !menuChecked){
                    menuChecked=true;
                    int frame=host?flowTick:lastFrame;
                    bool hud=view.Cluster.Visible;
                    yield return Tap(Key.Escape);
                    Check(page==Page.Pause && Blocked && view.Cluster.Paused && Time.timeScale==1,"pause in drive");
                    yield return new WaitForSecondsRealtime(.24f);Shot("Pause");
                    yield return Tap(Key.DownArrow,Key.Enter);
                    yield return new WaitForSecondsRealtime(.24f);Shot("Settings");
                    yield return Tap(Key.Enter,Key.Escape,Key.DownArrow,Key.DownArrow,Key.Enter);
                    Check(view.Cluster.Visible!=hud && Time.timeScale==1,"local HUD setting");
                    yield return Tap(Key.Enter,Key.Escape,Key.DownArrow,Key.Enter);
                    Check(page==Page.Options && view.Cluster.Visible==hud,"pause to room settings");
                    Shot("Rules");
                    if(!host){
                        int before=weather;yield return Tap(Key.Enter);
                        Check(weather==before,"guest cannot change weather");
                    }
                    yield return Tap(Key.Escape,Key.Escape);
                    Check(page==Page.None && !view.Cluster.Paused && Time.timeScale==1 && Driving,"resume");
                    Check((host?flowTick:lastFrame)>frame,"traffic while paused");
                    Debug.Log("ROOM MENU OK "+role);
                }
                if(!host && role!="late" && t>2 && !denied){
                    Out.Begin(Message.Teleport).Write((byte)0);link.Send(link.Server);denied=true;
                }
                if(denied && t<4)Check(drivers[local].warp==1,"host-only warp");
                if(RoomTest.Outage && role=="guest1" && !recovered){
                    if(t>3 && !offline){offline=true;link.InterruptTest(true);}
                    if(t>5.7f && offline){
                        Check(Now-heard>2,"outage");
                        lastBefore=lastFrame;link.InterruptTest(false);recovered=true;
                    }
                }
                if(RoomTest.Separate && host && t>4.2f && !split){
                    float z=Expressway.Period+315;
                    Place(drivers[1],Expressway.Point(z,Expressway.Lane(1,1),.065f),Expressway.Facing(z));
                    split=true;
                }
                if(split && t>6 && t<7.5f){
                    var b=drivers[1].car.Body;
                    Check(Abs(b.position.y-Expressway.Height(b.position.z))<1 && b.position.z>8000,"distant road");
                }
                peak=Max(peak,view.Traffic.Count);
                if(!Host && view.Traffic.Count>0)received=Max(received,view.Traffic.Count);
                if(t>6 && !toggled){
                    if(host){weather=0;density=2;allowWarp=true;Settings();}
                    toggled=true;
                }
                if(weather==0 && Prefs.Weather==0 && view.Traffic.Level==2 && allowWarp)live=true;
                if(!host && t>8 && allowWarp && !moved){Teleport(0);moved=true;}
                if(host && t>11 && t<12 && weather==0){weather=2;density=3;Settings();}
                yield return null;
            }
            Debug.Log($"ROOM RESULT {role} speed={maxSpeed:F1} errorMax={maxError:F2} frames={lastFrame} ping={ping:F1} traffic={received} flow={view.Traffic.Snapshots} samples={samples} worst={worst*1000:F1} ms warp={drivers[local].warp}");
            if(RoomTest.Bench && host)Debug.Log($"ROOM BENCH {Screen.width}x{Screen.height} {view.VideoLabel(0)} {view.VideoLabel(2)} min1s={minRate:F1} slow={slow}/{samples}");
            if(split){
                Debug.Log($"ROOM DISTANCE peak={peak} final={view.Traffic.Count}");
                Check(peak>90 && view.Traffic.Count<peak,"traffic regions");
            }
            if(recovered){Check(lastFrame>lastBefore+60,"reconnection");Debug.Log("ROOM RESUMED");}
            Check(live && Prefs.Weather==2,"live rules");
            Check(maxSpeed>5,"movement");
            if(!host)Check(lastFrame>50 && received>0 && view.Traffic.Snapshots>30 && drivers[local].warp>=2 && allowWarp,"sync");
            if(host){Return();yield return new WaitForSecondsRealtime(.65f);Leave();}
            else{
                if(RoomTest.Menu)yield return Tap(Key.Escape,Key.DownArrow,Key.Enter);
                while(stage==Stage.Drive && Now<deadline)yield return null;
                Check(stage==Stage.Lobby && !view.Started && page==Page.Lobby && Time.timeScale==0,"return to lobby");
                while(Active && Now<deadline)yield return null;
            }
            Check(!Active && Time.timeScale==0 && car.Setup.SessionLimit==1500 && view.Map==savedMap,"close");
            Debug.Log("ROOM TEST OK "+role);
        }
        bool AllReady(){foreach(var d in drivers)if(d!=null && !d.ready)return false;return true;}
    }
}
