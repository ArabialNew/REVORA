#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Revora;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[DefaultExecutionOrder(250)]
public sealed class M6RoadTest:MonoBehaviour {
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run(){
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-roadTest")>=0 && !UnityEditor.SessionState.GetBool("REVORA.TestRun",false)){
            UnityEditor.SessionState.SetBool("REVORA.TestRun",true);
            new GameObject("RoadTest").AddComponent<M6RoadTest>();
        }
    }
    M6View view;
    M6Drive car;
    Keyboard keys;
    bool failed;
    void Keypress(params Key[] buttons)=>InputSystem.QueueStateEvent(keys,new KeyboardState(buttons));
    IEnumerator Tap(Key k){Keypress(k);yield return null;Keypress();yield return null;}
    void Check(bool ok,string message){if(!ok){Debug.LogError("FAIL "+message);failed=true;}}
    int Grounded()=>Array.FindAll(car.wheels,w=>w.isGrounded).Length;
    IEnumerator GarageChecks(){
        var s=car.Setup;
        Check(s.Stage==0 && s.Hp==727 && s.Compound==0,"factory setup");
        for(int i=0;i<7;i++)yield return Tap(Key.DownArrow);
        yield return Tap(Key.Enter);
        for(int i=0;i<3;i++)yield return Tap(Key.RightArrow);
        Check(s.Stage==3 && s.Hp==1300,"engine stages");
        yield return Tap(Key.DownArrow);
        yield return Tap(Key.RightArrow);
        Check(s.Stage==4 && s.Hp==1310,"custom inherits stage");
        for(int i=0;i<20;i++)s.Change(1,1);
        for(int i=0;i<4;i++)yield return Tap(Key.DownArrow);
        for(int i=0;i<4;i++)yield return Tap(Key.RightArrow);
        Check(s.Hp==1500 && s.Compound==4,"custom limit and wet tyres");
        float rain=s.Grip(true,1,1,45);
        yield return Tap(Key.LeftArrow);
        Check(s.Compound==3 && s.Grip(true,1,1,45)<rain*.74f && s.Grip(true,0,0,45)>1.1f,"wet slick");
        yield return new WaitForSecondsRealtime(.32f);Shot("Tuning");yield return null;
        yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        yield return Tap(Key.RightArrow);yield return Tap(Key.DownArrow);yield return Tap(Key.RightArrow);
        yield return Tap(Key.DownArrow);yield return Tap(Key.LeftArrow);
        Check(s.BrakeForce==105 && s.BrakeEfficiency==105 && s.FrontBias==59,"brake tuning");
        yield return new WaitForSecondsRealtime(.32f);Shot("Brakes");yield return null;
        yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        Check(s.BrakeForce==100 && s.BrakeEfficiency==100 && s.FrontBias==60 && s.Hp==1500 && s.Compound==3,"brakes only reset");
        yield return Tap(Key.UpArrow);yield return Tap(Key.RightArrow);yield return Tap(Key.Escape);
        Check(view.Cluster.Selected==6 && s.FrontBias==61,"return from brakes");
        yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        Check(s.Stage==0 && s.Hp==727 && s.Compound==0 && s.FrontBias==60,"factory restore");
        yield return Tap(Key.Escape);yield return Tap(Key.Escape);
        for(int i=0;i<3;i++)yield return Tap(Key.DownArrow);
        yield return Tap(Key.Enter);yield return Tap(Key.Enter);
        yield return new WaitForSecondsRealtime(.22f);Shot("Graphics");yield return null;
        yield return Tap(Key.Escape);yield return Tap(Key.Escape);
    }
    IEnumerator BreakChecks(){
        view.Traffic.Set(0);
        var b=car.GetComponent<Rigidbody>();
        var debris=FindAnyObjectByType<BreakBurst>();
        var struck=new Vector3[2];
        foreach(bool bush in new[]{false,true}){
            var targets=FindObjectsByType<Breakable>();
            Breakable item=null;
            foreach(var t in targets){
                var p=t.transform.position;
                if(t.Bush==bush && !t.Broken && p.z>1 && p.z<44 && p.x<ForestPass.Center(p.z) &&
                   (item==null || Mathf.Abs(p.x-ForestPass.Center(p.z))<Mathf.Abs(item.transform.position.x-ForestPass.Center(item.transform.position.z))))item=t;
            }
            Check(item,"breakable nearby");if(!item)continue;
            var target=item.transform.position;
            struck[bush?1:0]=target;
            var start=target+Vector3.forward*3.3f;
            start.y=ForestPass.Surface(start.x,start.z)+.08f;
            b.position=start;b.rotation=Quaternion.Euler(0,180,0);
            b.linearVelocity=Vector3.back*14;b.angularVelocity=Vector3.zero;
            yield return new WaitForSeconds(.19f);
            Check(item.Broken && item.GetComponent<Rigidbody>() && Vector3.Distance(item.transform.position,target)>.15f && debris.Count>0,"impact with "+item.name);
            Debug.Log($"BREAK {item.name} offset {Vector3.Distance(item.transform.position,target):F2} particles {debris.Count}");
            Shot(bush?"Bush":"Post");yield return null;
        }
        // Move the vehicle with the streamer. Reloading scenery under a
        // moving bumper would immediately strike the replacement shrub.
        bool reloaded=false;
        foreach(int z in new[]{15,378,15}){
            view.Mist.Clear();
            car.Place(z);
            Check(Mathf.Abs(car.transform.position.z-z)<.01f && Mathf.Abs(b.position.z-z)<.01f,"reset pose at "+z);
            yield return null;
            yield return new WaitForSeconds(.09f);
            var targets=FindObjectsByType<Breakable>();
            Debug.Log($"BREAK at {car.transform.position.z:F1} m, active scenery {targets.Length}, reloaded {reloaded}");
            foreach(bool bush in new[]{false,true}){
                var origin=struck[bush?1:0];
                bool present=Array.Exists(targets,t=>t.Bush==bush && !t.Broken && Vector3.Distance(t.transform.position,origin)<.01f);
                Check(present==reloaded,(bush?"shrub":"marker")+" restoration at "+z);
            }
            if(z==378)reloaded=true;
        }
    }
    IEnumerator PullChecks(){
        yield return Tap(Key.Digit1);
        view.Traffic.Set(0);Prefs.Weather=0;view.Atmosphere();
        var body=car.GetComponent<Rigidbody>();
        float baseline=0;
        foreach(bool tuned in new[]{false,true}){
            car.Setup.Restore();
            if(tuned){
                car.Setup.Change(0,-1);
                Check(car.Setup.Hp==1500,"custom profile recovered");
                yield return Tap(Key.Digit2);
            }
            view.ResetCar(true);yield return new WaitForSeconds(.55f);
            // Compare full throttle in the same gear, away from the launch
            // traction limit and without shifting in either measurement.
            for(int i=1;i<5;i++)car.Paddle(1);
            var forward=body.rotation*Vector3.forward;
            body.linearVelocity=forward*47;
            foreach(var wheel in car.wheels)wheel.rotationSpeed=47/wheel.radius*Mathf.Rad2Deg;
            Keypress(Key.W);
            yield return new WaitForSeconds(1.15f);
            float speed=car.Kmh;
            Debug.Log($"PULL {car.Setup.Hp} PS: {speed:F1} km/h, gear {car.Gear}, {car.Rpm:F0} rpm");
            if(tuned)Check(speed>baseline+5,"measured power gain");else baseline=speed;
            if(tuned){Shot("DashFast");yield return null;yield return Tap(Key.Digit1);}
            Keypress();yield return null;
        }
        car.Setup.Restore();car.Manual=false;
        view.ResetCar(true);yield return new WaitForSeconds(.55f);
        car.RearDrive=true;car.ToggleAssists();car.Setup.Change(0,-1);car.Setup.Change(5,-1);
        Keypress(Key.W);yield return new WaitForSeconds(.94f);
        Check(view.Mist.Smoke>0 && view.Mist.Drops==0 && view.Mist.TrailPoints==0,"dry wheelspin smoke");
        Debug.Log($"SMOKE {view.Mist.Smoke} particles");
        Shot("Smoke");yield return null;
        Keypress();car.RearDrive=false;car.ToggleAssists();car.Setup.Restore();
        Prefs.Weather=2;view.Atmosphere();view.ResetCar(true);
        yield return new WaitForSeconds(.6f);
        Keypress(Key.W);yield return new WaitForSeconds(2.45f);
        Check(view.Mist.Drops>0 && view.Mist.TrailPoints>8,"wet tyre plume and wake");
        Debug.Log($"SPRAY {view.Mist.Drops} particles, {view.Mist.TrailPoints} track vertices");
        Shot("Water");yield return null;Keypress();
        yield return Tap(Key.Digit2);
        var mouse=InputSystem.AddDevice<Mouse>();
        InputSystem.QueueStateEvent(mouse,new MouseState{delta=new Vector2(0,-399)}.WithButton(MouseButton.Left));
        yield return null;Shot("Lap");yield return null;
        InputSystem.RemoveDevice(mouse);
    }
    IEnumerator BrakeRun(){
        // Same dry bridge, tyres, entry gear and wheel angular speed each run.
        // Release at the auto-reverse threshold and let the normal hold finish.
        view.Traffic.Set(0);Prefs.Weather=0;view.Atmosphere();
        var b=car.GetComponent<Rigidbody>();
        var s=car.Setup;
        var tick=new WaitForFixedUpdate();
        yield return Tap(Key.Digit2);
        yield return Tap(Key.H);
        view.ResetCar(true);yield return new WaitForSeconds(.65f);
        Shot("DashStop");yield return null;
        Keypress(Key.S);yield return new WaitForSeconds(.8f);
        Check(car.Gear==-1 && car.Kmh>4 && !view.Cluster.Visible,"reverse without HUD");
        Shot("DashReverse");yield return null;Keypress();yield return null;
        float scale=Time.timeScale;
        Time.timeScale=2;
        float[] lengths=new float[5];
        int n=0;
        foreach(var (force,efficiency) in new[]{(60,100),(100,70),(100,100),(100,130),(130,100)}){
            s.Restore();
            for(int i=0;i<Mathf.Abs(force-100);i+=5)s.ChangeBrake(0,force-100);
            for(int i=0;i<Mathf.Abs(efficiency-100);i+=5)s.ChangeBrake(1,efficiency-100);
            view.ResetCar(true);yield return new WaitForSeconds(.65f);
            Keypress(Key.S);yield return null;
            for(int i=1;i<4;i++)car.Paddle(1);
            var start=b.position;
            const float entry=100/3.6f;
            b.linearVelocity=b.rotation*Vector3.forward*entry;
            foreach(var wheel in car.wheels)wheel.rotationSpeed=entry/wheel.radius*Mathf.Rad2Deg;
            float begin=Time.fixedTime;
            bool captured=false;
            while(car.Speed>.55f && Time.fixedTime-begin<8){
                yield return tick;
                if(n==2 && !captured && car.Kmh<75){captured=true;Shot("DashBrake");}
            }
            car.enabled=false;
            while(car.Kmh>=.5f && Time.fixedTime-begin<8){
                car.Drive(0,0,false);yield return tick;
            }
            car.enabled=true;
            float distance=lengths[n++]=Vector3.Distance(start,b.position);
            Debug.Log($"BRAKE 100 km/h, pressure {force}%, efficiency {efficiency}%: {distance:F2} m in {Time.fixedTime-begin:F2}s, exit {car.Kmh:F1} km/h");
            Check(car.Kmh<.5f && Grounded()==4 && car.Impact<.01f,"controlled stop");
            Keypress();yield return null;
        }
        Check(lengths[0]>lengths[2]+3 && lengths[1]>lengths[2]+1,"brake pressure and pad response");
        Check(lengths[3]<lengths[2] && lengths[4]<lengths[2],"upgraded braking");
        Time.timeScale=scale;car.Manual=false;s.Restore();
        view.ResetCar(true);
        yield return Tap(Key.H);
    }
    IEnumerator FlowRun(){
        // Move the observation point along the median at 162 km/h. This lets
        // the live flow run uninterrupted, without a test driver choosing gaps
        // or holding up a lane. Actual BMW contacts are tested separately.
        view.ResetCar(true);
        var b=car.GetComponent<Rigidbody>();
        var vehicles=Array.ConvertAll(view.Traffic.GetComponentsInChildren<TrafficImpact>(),t=>t.GetComponent<Rigidbody>());
        var tick=new WaitForFixedUpdate();
        var timeScale=Time.timeScale;
        var interpolation=b.interpolation;
        car.enabled=false;b.interpolation=RigidbodyInterpolation.None;b.isKinematic=true;
        Time.timeScale=4;
        float start=b.position.z,step=45*Time.fixedDeltaTime;
        int samples=0,total=0,allLanes=0,open=0,hits=view.Traffic.Impacts;
        int[] blocked=new int[Expressway.Lanes];
        const int full=(1<<Expressway.Lanes)-1;
        int possible=full,changes=0;
        float wall=0,longest=0;
        for(float distance=0;distance<2400;distance+=step){
            float z=start+distance;
            b.position=Expressway.Point(z,0,3);
            yield return tick;
            if(distance<200)continue;
            int ahead=0,lanes=0,occupied=0;
            foreach(var vehicle in vehicles){
                var p=vehicle.position;
                float dz=p.z-z;
                if(dz<0 || dz>150)continue;
                float x=p.x-Expressway.Center(p.z);
                if(x>=0)continue;
                int lane=Expressway.NearestLane(x);
                ahead++;lanes|=1<<lane;
                if(Mathf.Abs(dz-60)<9){
                    for(int i=0;i<Expressway.Lanes;i++)
                        if(Mathf.Abs(x-Expressway.Lane(1,i))<2.25f)occupied|=1<<i;
                }
            }
            total+=ahead;samples++;
            if(lanes==full)allLanes++;
            for(int i=0;i<blocked.Length;i++)if((occupied & (1<<i))!=0)blocked[i]++;
            if(occupied!=full){
                // Lower bound on lane changes at fixed pace, ignoring full
                // closures and allowing a free choice of the starting lane.
                possible&=~occupied;
                if(possible==0){changes++;possible=full&~occupied;}
                open++;wall=0;
            }
            else{wall+=Time.fixedDeltaTime;longest=Mathf.Max(wall,longest);}
        }
        float avg=(float)total/samples;
        Debug.Log($"DENSITY 2400 m: ahead 150 m {avg:F2}, three lanes {(float)allLanes/samples:P1}, open window {(float)open/samples:P1}, longest wall {longest:F2}s, min changes {changes} over 2200 m, blocked {string.Join("/",blocked)} of {samples}, impacts {view.Traffic.Impacts-hits}");
        Check(avg>=7 && allLanes>samples*.8f && Array.TrueForAll(blocked,n=>n>samples*.18f),"sustained traffic in each lane");
        Check(open>samples*.88f && longest<1.6f && changes>=10,"passing windows");
        Check(view.Traffic.Impacts==hits,"traffic self-collisions");
        Time.timeScale=timeScale;b.isKinematic=false;b.interpolation=interpolation;car.enabled=true;
        view.ResetCar(true);yield return new WaitForSeconds(.45f);
    }
    void CheckRing(){
        // Drive the streamer faster than realtime while paused. Query the
        // actual cooked road, including recycled slots and reverse travel.
        var road=car.City;
        float z=car.transform.position.z;
        int checkedSectors=0;
        foreach(int dir in new[]{1,-1}){
            for(int i=0;i<72;i++){
                z+=dir*Expressway.Span;
                if(Mathf.Abs(z)>=Expressway.Period*.5f+256){
                    float shift=-Mathf.Sign(z)*Expressway.Period;
                    road.Shift(Vector3.forward*shift);z+=shift;
                }
                var p=Expressway.Point(z,Expressway.Lane(dir,i%Expressway.Lanes));
                road.Follow(p);
                for(int frame=0;frame<16 && road.Streaming;frame++)road.Follow(p);
                Physics.SyncTransforms();
                if(road.Streaming || !Physics.Raycast(p+Vector3.up,Vector3.down,out var hit,2,Expressway.RoadMask) ||
                    Mathf.Abs(hit.point.y-p.y)>.012f){
                    Check(false,$"ring collider at {z:F1}, direction {dir}, sector {i}");return;
                }
                checkedSectors++;
            }
        }
        Debug.Log($"RING verified {checkedSectors} sectors, {checkedSectors*Expressway.Span} m");
    }
    string pending;
    void Shot(string name)=>pending=name;
    void LateUpdate(){
        if(pending==null)return;
        var name=pending;pending=null;
        var camera=Camera.main;
        var old=RenderTexture.active;
        bool artwork=name=="DisplayCar",dash=name.StartsWith("Dash");
        bool hero=name.StartsWith("Cover") || artwork;
        int w=hero?2560:dash?1920:1280,h=w*9/16;
        var rt=RenderTexture.GetTemporary(w,h,24);
        camera.targetTexture=rt;
        var canvas=view.Cluster.Surface;
        var oldPos=camera.transform.position;var oldRot=camera.transform.rotation;var oldLens=camera.fieldOfView;
        var flags=camera.clearFlags;var color=camera.backgroundColor;int mask=camera.cullingMask;
        if(dash){
            var t=car.transform;
            var dashPanel=Array.Find(car.GetComponentsInChildren<MeshRenderer>(),r=>r.sharedMaterial &&
                r.sharedMaterial.name=="Screen" && r.sharedMaterial.mainTexture.name=="T45");
            Check(dashPanel && dashPanel.sharedMaterial.shader.isSupported,"G90 instrument material");
            if(dashPanel){
                var meters=dashPanel.sharedMaterial.GetVector("_Meters");
                Check(meters.x==Mathf.RoundToInt(car.Velocity.magnitude*3.6f) && meters.z==car.Gear && Mathf.Abs(meters.y-car.Rpm)<1,"cockpit telemetry "+name);
                Debug.Log($"DASH {name} panel {meters.x:F0}, physics {car.Kmh:F2}, gear {meters.z:F0}, rpm {meters.y:F0}, HUD {view.Cluster.Visible}");
            }
            if(name!="DashBrake"){
                camera.transform.LookAt(t.TransformPoint(-.392f,.949f,.624f),t.up);
                camera.fieldOfView=22;
            }
        }else if(artwork){
            canvas.enabled=false;
            var t=car.transform;
            var pos=t.TransformPoint(6.6f,2.13f,5.5f);
            camera.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(t.TransformPoint(0,.76f,0)-pos));
            camera.fieldOfView=24;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            camera.cullingMask=(1<<8)|(1<<9);
        }else if(hero){
            canvas.enabled=false;
            var t=car.transform;
            bool rear=name=="CoverB";
            var pos=t.TransformPoint(rear?-4.2f:4.7f,1.28f,rear?-6.65f:6.65f);
            camera.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(t.TransformPoint(0,1.29f,0)-pos)*Quaternion.Euler(-2,-11,0));
            camera.fieldOfView=35;
            car.City.Reflection.Refresh(camera,true);
        }
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=camera;canvas.planeDistance=.11f;
        Canvas.ForceUpdateCanvases();camera.Render();
        RenderTexture.active=rt;
        var image=new Texture2D(w,h,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,w,h),0,0);
        File.WriteAllBytes("Library/NightTest/"+name+".png",image.EncodeToPNG());
        Destroy(image);camera.targetTexture=null;
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.worldCamera=null;
        canvas.enabled=true;camera.transform.SetPositionAndRotation(oldPos,oldRot);camera.fieldOfView=oldLens;
        camera.clearFlags=flags;camera.backgroundColor=color;camera.cullingMask=mask;
        RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
        Debug.Log($"TEST {name} speed {car.Kmh:F1}, grounded {Grounded()}, position {car.transform.position:F2}, gear {car.Gear}, grip {car.driver.GripError:F4}, foot {car.driver.FootError:F4}");
    }
    IEnumerator Start(){
        Directory.CreateDirectory("Library/NightTest");
        InputSystem.settings=Instantiate(InputSystem.settings);
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        keys=InputSystem.AddDevice<Keyboard>();
        view=FindAnyObjectByType<M6View>();car=view.m6;
        view.SetPreset(2,false);
        yield return new WaitForSecondsRealtime(.55f);
        Shot("Home");Check(view.Cluster.Paused,"home");
        Check(car.driver.Holding==2 && car.driver.GripError<.01f,"seated before first drive");
        yield return null;
        var pad=InputSystem.AddDevice<Gamepad>();
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(GamepadButton.DpadDown));
        yield return null;
        Check(!Cursor.visible && Application.targetFrameRate==-1,"gamepad cursor and animated menu");
        yield return new WaitForSecondsRealtime(.64f);
        InputSystem.QueueStateEvent(pad,new GamepadState());yield return null;
        int selected=view.Cluster.Selected;
        Check(selected>1 && selected<6,"gamepad hold");
        yield return new WaitForSecondsRealtime(.23f);
        Check(selected==view.Cluster.Selected,"gamepad release");
        InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=Vector2.up});
        yield return new WaitForSecondsRealtime(.59f);
        InputSystem.QueueStateEvent(pad,new GamepadState());yield return null;
        Check((selected-view.Cluster.Selected+7)%7>=2,"stick repeat");
        selected=view.Cluster.Selected;
        var mouse=InputSystem.AddDevice<Mouse>();
        InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(1,1),delta=Vector2.right*6});
        yield return null;Check(Cursor.visible,"mouse cursor restored");
        InputSystem.RemoveDevice(mouse);
        InputSystem.RemoveDevice(pad);
        for(int i=0;i<selected;i++)yield return Tap(Key.UpArrow);
        yield return Tap(Key.DownArrow);yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        Check(view.Room.page==RoadRoom.Page.Home && Time.timeScale==0,"multiplayer entry");
        yield return Tap(Key.Enter);
        Check(view.Room.page==RoadRoom.Page.Create,"room setup");
        yield return Tap(Key.Escape);yield return Tap(Key.Escape);
        Check(view.Room.page==RoadRoom.Page.None && view.Cluster.Paused,"multiplayer back");
        yield return Tap(Key.UpArrow);yield return Tap(Key.UpArrow);
        yield return Tap(Key.DownArrow);yield return Tap(Key.Enter);
        yield return new WaitForSecondsRealtime(.25f);Shot("Route");yield return null;yield return Tap(Key.Escape);
        yield return Tap(Key.Enter);
        while(view.Loading)yield return null;
        yield return new WaitForSeconds(.7f);
        Check(Grounded()==4,"pass");
        yield return Tap(Key.I);
        Keypress(Key.W);yield return new WaitForSeconds(.45f);
        Check(!car.Running && car.Kmh<1 && car.Rpm<100,"ignition off");
        yield return Tap(Key.I);
        yield return Tap(Key.E);
        Check(car.Running && car.Manual && car.Gear==2,"manual upshift");
        yield return Tap(Key.Q);yield return Tap(Key.M);
        Check(car.Gear==1 && !car.Manual,"auto restore");
        Keypress(Key.W,Key.S);yield return new WaitForSeconds(.5f);
        Check(car.Launch && car.Rpm>3000,"launch");
        Check(car.driver.FootError<.012f && Quaternion.Angle(car.driver.brakePedal.localRotation,Quaternion.identity)>7,"brake pedal");
        Keypress(Key.W);yield return new WaitForSeconds(2.4f);
        Shot("Cedar");Check(car.Kmh>48,"drive");
        Check(car.driver.FootError<.012f && Quaternion.Angle(car.driver.gasPedal.localRotation,Quaternion.identity)>10,"accelerator");
        yield return Tap(Key.Digit2);yield return new WaitForSeconds(.3f);
        Check(view.CameraMode==2,"cockpit");
        Shot("Cabin");
        yield return Tap(Key.Escape);
        for(int i=0;i<5;i++)yield return Tap(Key.DownArrow);
        yield return Tap(Key.Enter);Shot("Garage");yield return null;
        yield return GarageChecks();
        view.Map=1;view.Traffic.Set(3);view.SetPreset(5,false);
        foreach(int i in new[]{0,1,2,3}){
            Prefs.Weather=i==2?2:1;Prefs.Sunset=i==3?1:0;view.Atmosphere();
            view.Spawn=i;view.Begin();
            while(view.Loading)yield return null;
            yield return Tap(Key.Digit1);yield return new WaitForSeconds(.8f);
            if(i==0)view.Cluster.ToggleHud();
            Shot("Bay"+i);yield return null;
            Debug.Log($"CITY {i}: active traffic {view.Traffic.Count}, graphics memory allocated {UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver()/1048576} MiB");
            Check(Grounded()>=3 && car.Kmh<5 && view.Traffic.Count==80,"Bayside spawn "+i);
            if(i==0){
                car.Repaint(1);Shot("CoverA");yield return null;Shot("CoverB");yield return null;
                Shot("DisplayCar");yield return null;
                view.Cluster.ToggleHud();
                Keypress(Key.A);yield return new WaitForSeconds(.72f);
                Debug.Log($"RACK angle {car.WheelAngle:F2}, front {car.wheels[0].steerAngle:F2}/{car.wheels[1].steerAngle:F2}");
                Check(Mathf.Abs(car.WheelAngle-car.Steer*15)<.1f && car.WheelAngle<-400,"steering sync");
                Check(car.wheels[0].steerAngle<car.wheels[1].steerAngle && car.wheels[1].steerAngle<-20,"front geometry");
                Keypress();yield return new WaitForSeconds(.68f);
                Check(Mathf.Abs(car.WheelAngle)<2,"steering return");
                int baseline=view.Traffic.Impacts;
                var flow=view.Traffic.GetComponentsInChildren<TrafficImpact>();
                int Changes(){
                    int crossed=0;
                    foreach(var v in flow){
                        var p=v.transform.position;
                        if(Mathf.Abs(p.z-car.transform.position.z)>275)continue;
                        float lane=(Mathf.Abs(p.x-Expressway.Center(p.z))-Expressway.Inside)/Expressway.Width;
                        if(Mathf.Abs(lane-Mathf.Round(lane))<.17f)crossed++;
                    }
                    return crossed;
                }
                float scale=Time.timeScale;Time.timeScale=2;
                int changing=0;
                for(int s=0;s<20;s++){
                    yield return new WaitForSeconds(.5f);
                    changing=Mathf.Max(changing,Changes());
                }
                Time.timeScale=scale;
                Debug.Log($"FLOW crossing {changing} impacts {view.Traffic.Impacts-baseline} player {car.Kmh:F2}");
                Check(changing>0 && car.Kmh<1 && view.Traffic.Impacts==baseline,"traffic yielding");
                Shot("FlowWait");yield return null;
                view.ResetCar(true);yield return new WaitForSeconds(.7f);
            }
            {
                Keypress(Key.W);yield return new WaitForSeconds(1.65f);
                Shot("Run"+i);
                yield return Tap(Key.Digit2);yield return new WaitForSeconds(.3f);
                Shot("Inside"+i);
                Check(car.Kmh>22 && Grounded()>=3,"Bayside start "+i);
                if(i==2){
                    yield return Tap(Key.Digit3);
                    Check(view.CameraMode==3,"bonnet");
                    yield return new WaitForSeconds(1.45f);
                    Check(Expressway.Tunnel(car.transform.position.z),"tunnel entry");
                    Shot("HoodTunnel");
                }
            }
            if(i==1){
                yield return Tap(Key.Digit1);
                var b=car.GetComponent<Rigidbody>();
                float high=4340;
                car.City.Follow(Expressway.Point(high,0));view.Traffic.ResetFlow(high);
                b.position=Expressway.Point(high,Expressway.Lane(1,1),.065f);b.rotation=Expressway.Facing(high);
                b.linearVelocity=b.rotation*Vector3.forward*76;
                Rigidbody leading=null;
                foreach(var effect in view.Traffic.GetComponentsInChildren<TrafficImpact>()){
                    var other=effect.GetComponent<Rigidbody>();
                    if(other.linearVelocity.z>10 && other.position.z>high && (!leading || other.position.z<leading.position.z))leading=other;
                }
                Check(leading,"forward traffic before rebase");
                float origin=leading?leading.position.z:0;
                float velocity=leading?leading.linearVelocity.z:0;
                float began=Time.fixedTime;
                int impacts=view.Traffic.Impacts;
                yield return new WaitForSeconds(.65f);
                Check(b.position.z<0 && Grounded()>=3 && car.Kmh>245 && impacts==view.Traffic.Impacts,"origin crossing");
                float expected=origin-Expressway.Period+velocity*(Time.fixedTime-began);
                Check(leading && Mathf.Abs(leading.position.z-expected)<3 && leading.linearVelocity.z>10,"traffic crossing");
                Check(Vector3.Distance(b.position,Camera.main.transform.position)>3,"exterior camera");
                Shot("Rebase");
            }
            if(i==0){
                var b=car.GetComponent<Rigidbody>();
                var traffic=view.Traffic.GetComponentsInChildren<TrafficImpact>();
                var victim=traffic[0].GetComponent<Rigidbody>();
                var dir=b.rotation*Vector3.forward;
                victim.position=b.position+dir*6;victim.rotation=b.rotation;
                victim.linearVelocity=dir*3;
                b.linearVelocity=dir*24;
                int hits=view.Traffic.Impacts;
                yield return new WaitForSeconds(.24f);
                Debug.Log($"IMPACT target {victim.linearVelocity.magnitude:F2} m/s, player {car.Speed:F2} m/s");
                Check(view.Traffic.Impacts>hits && victim.linearVelocity.magnitude>7 && car.Speed<23,"traffic impulse");
            }
            yield return Tap(Key.Escape);
        }
        CheckRing();
        yield return Tap(Key.Escape);
        yield return FlowRun();
        yield return BrakeRun();
        yield return PullChecks();
        yield return Tap(Key.Escape);
        Prefs.Weather=2;view.Atmosphere();
        view.Map=0;view.Begin();while(view.Loading)yield return null;
        yield return new WaitForSeconds(.65f);Shot("Sunset");
        Check(!car.City && Grounded()==4 && view.pass.Reflection.Camera,"return");
        yield return Tap(Key.Digit1);
        yield return BreakChecks();
        Debug.Log(failed?"TEST FAILED":"ROAD TEST OK");
        UnityEditor.EditorApplication.Exit(failed?1:0);
    }
}
#endif
