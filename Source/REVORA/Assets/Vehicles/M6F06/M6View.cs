using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Revora {
    [DefaultExecutionOrder(100)]
    public sealed partial class M6View : MonoBehaviour {
        public M6Drive m6;
        public CedarWalk pass;
        public NightCluster Cluster {get;private set;}
        public DriveSound Sound {get;private set;}
        public int FrameLimit {get;private set;}=30;
        Camera eye;
        Vector3 target;
        float yaw,pitch,distance,chaseHeading,activeUntil;
        public int CameraMode {get;private set;}
        float thrust,lateral,bank,gradeAngle,speedBlend,heave,drift,lookYaw,lookPitch;
        float pushRate,swingRate,lensSpeed,shiftPulse,lead,leadRate;
        int lastGear;
        Vector3 impactOffset,impactRate;
        Vector3 neck,neckVelocity;
        float gaze,gazeRate,headRoll,rollRate;
        bool rearLook;
        int sceneMask;
        bool photo;
        public static readonly bool Benchmark=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-bayBench")>=0;
        public PassTraffic Traffic {get;private set;}
        internal RoadRoom Room;
        public GpuBudget Budget {get;private set;}
        Gamepad drivingPad;
        #if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        WindowsPad windows;
        #endif
        float vibrationUntil;
        bool inside,firstPerson;
        public int Neck,Map,Spawn;
        public bool Started,Loading;
        public float Progress;
        float chaseLift,clearance=7;
        bool snap=true;
        float smoothLens;
        public int ChaseStyle=1;
        public static readonly string[] Effects={"LOW","MEDIUM","HIGH","EXTREME"};
        public static readonly string[] Colors={"M Sport","Лёд","Янтарь","Лаванда","Красный"};
        static readonly Color[] Hues={Color.white,new(.12f,.64f,1),new(1,.31f,.04f),new(.58f,.19f,1),new(1,.04f,.012f)};
        Rainfall rain;
        public WheelMist Mist {get;private set;}
        public void Atmosphere(){
            if(!rain)rain=gameObject.AddComponent<Rainfall>();
            rain.Set(Prefs.Weather==2);
            Shader.SetGlobalFloat("_Wet",Prefs.Weather==0?0:1);
            Shader.SetGlobalFloat("_Rain",Prefs.Weather==2?1:0);
            Shader.SetGlobalFloat("_Sunset",Prefs.Sunset);
            Shader.SetGlobalColor("_Accent",Hues[m6.Ambient]);
            Shader.SetGlobalFloat("_CustomAccent",m6.Ambient==0?0:1);
            RenderSettings.sun.color=Prefs.Sunset==1?new Color(1,.55f,.29f):new Color(.54f,.72f,1);
            RenderSettings.sun.intensity=Prefs.Sunset==1?1.08f:.33f;
        }
        ColorAdjustments grade;
        Light street,dash;
        PassGlows glows;
        CabinDisplay display;
        DrivingLens lens;
        readonly Vector4[] pools=new Vector4[7];
        int firstLamp=int.MinValue;
        UniversalRenderPipelineAsset pipeline;
        float oldScale;
        Bloom bloom;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LimitStartup(){
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=-1;
            Application.runInBackground=false;
            if(!Application.isEditor && !Application.isBatchMode && !Benchmark &&
               (Screen.fullScreen || Screen.width>1280 || Screen.height>720))
                Screen.SetResolution(1280,720,FullScreenMode.Windowed);
        }
        void OnApplicationFocus(bool focused){
            if(!focused){StopRumble();Cursor.visible=true;}
            Application.targetFrameRate=focused?FrameLimit:5;
        }
        void StopRumble(){
            if(drivingPad!=null && drivingPad.added)Motors(drivingPad,0,0);
            drivingPad=null;
        }
        void Motors(Gamepad pad,float left,float right){
            #if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if(windows && windows.Vibrate(pad,left,right))return;
            #endif
            pad.SetMotorSpeeds(left,right);
        }
        void OnDisable(){StopRumble();Cursor.visible=true;}
        Vector2 lastLeft,lastRight,lastTriggers;
        void Pointer(Gamepad pad,Mouse mouse){
            bool click=mouse!=null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame ||
                mouse.middleButton.wasPressedThisFrame || mouse.forwardButton.wasPressedThisFrame || mouse.backButton.wasPressedThisFrame);
            bool pointer=click || mouse!=null && (mouse.delta.ReadValue()!=Vector2.zero || mouse.scroll.ReadValue()!=Vector2.zero);
            if(pad==null || !Application.isFocused && !Application.isBatchMode){Cursor.visible=true;return;}
            var l=pad.leftStick.ReadValue();var r=pad.rightStick.ReadValue();
            var triggers=new Vector2(pad.leftTrigger.ReadValue(),pad.rightTrigger.ReadValue());
            // Only a new deflection takes focus back from a moving mouse. Ignore
            // the rest noise of the sticks and a held throttle during free look.
            bool Moved(Vector2 value,ref Vector2 previous){
                if((value-previous).sqrMagnitude<.0016f)return false;
                previous=value;return value.sqrMagnitude>.0064f;
            }
            bool input=Moved(l,ref lastLeft)|Moved(r,ref lastRight)|Moved(triggers,ref lastTriggers);
            input|=pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame ||
                pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame ||
                pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                pad.buttonNorth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame ||
                pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
                pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame ||
                pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame;
            if(pointer || input)Cursor.visible=pointer;
        }
        void Rumble(Gamepad pad){
            if(!Vibration){if(drivingPad!=null)StopRumble();return;}
            if(pad!=drivingPad)StopRumble();
            if(pad==null || !Application.isFocused || Application.isBatchMode || Time.unscaledTime<vibrationUntil)return;
            vibrationUntil=Time.unscaledTime+.065f;
            drivingPad=pad;
            float pulse=Mathf.InverseLerp(.36f,1,m6.Impact);
            Motors(pad,.42f*pulse,.23f*pulse);
        }
        void Start(){
            #if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            windows=gameObject.AddComponent<WindowsPad>();
            #endif
            FrameLimit=PlayerPrefs.GetInt("FrameLimit",PlayerPrefs.GetInt("QuietMode",0)==1?20:60);
            Application.targetFrameRate=FrameLimit;
            eye=Camera.main;
            sceneMask=eye.cullingMask;
            eye.allowHDR=true;
            m6.Repaint(Mathf.Clamp(PlayerPrefs.GetInt("G90Paint",0),0,2));
            Map=Prefs.Get("Map",Application.isBatchMode?0:1);Spawn=Prefs.Get("BayStart",0,3);Neck=Prefs.Get("Neck",0,3);
            ChaseStyle=Prefs.Get("ChaseStyle",1,2);
            Prefs.Weather=Prefs.Get("Weather",1,2);Prefs.Sunset=Prefs.Get("Sunset");
            Atmosphere();
            Mist=gameObject.AddComponent<WheelMist>();
            m6.Place(15);
            Traffic=gameObject.AddComponent<PassTraffic>();
            Traffic.Setup(m6,Map==1);
            Budget=new GpuBudget();
            pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            oldScale=pipeline.renderScale;
            Lighting();
            display=m6.gameObject.AddComponent<CabinDisplay>();
            lens=new DrivingLens(eye);
            Sound=m6.gameObject.AddComponent<DriveSound>();
            LoadVideo();
            Cluster=gameObject.AddComponent<NightCluster>();
            Cluster.Setup(this);
            View(Prefs.Get("DrivingView",1,3));
            Cluster.TogglePause();
            Room=new RoadRoom(this);
            if(RoomTest.Enabled)StartCoroutine(RoomTest.Run(this));
            Position();
            if(Benchmark)StartCoroutine(Measure());
        }
        public void PaintCar(int dir){
            m6.Repaint(m6.Paint+dir);
            Save("G90Paint",m6.Paint);
        }
        public void Begin(){
            if(!Loading)StartCoroutine(LoadRoute());
        }
        System.Collections.IEnumerator LoadRoute(){
            bool online=Room?.Racing==true;
            Loading=true;Progress=.05f;yield return null;yield return null;
            pass.Show(Map==0);
            if(Map==1)pass.Reflection.Refresh(eye,false);
            if(Map==1){
                if(!m6.City){
                    m6.City=new GameObject("Bayside Expressway").AddComponent<Expressway>();
                    m6.City.Open();
                }
                m6.City.StartIndex=Spawn;
            }else if(m6.City){
                var previous=m6.City;m6.City=null;
                previous.gameObject.SetActive(false);Destroy(previous.gameObject);
            }
            Progress=.53f;yield return null;
            Shader.SetGlobalFloat("_Highway",Map);
            ApplyRange();
            Started=true;ResetCar(true);
            Progress=1;yield return null;
            Loading=false;
            if(online && !Room.Racing){Started=false;Cluster.Home();yield break;}
            if(Cluster.Paused)Cluster.TogglePause();
            if(online)Room.Loaded();
        }
        public void PauseCamera(bool paused){
            paused|=rearLook;
            m6.driver.FirstPerson(!paused && firstPerson);
            Shader.SetGlobalFloat("_RevoraInterior",!paused && inside?1:0);
            eye.nearClipPlane=!paused && inside?.025f:.08f;
        }
        public void ResetCar(bool restart){
            if(Room?.Racing==true && !Loading){Room.Recover(m6);return;}
            Mist.Clear();
            if(m6.City && restart)m6.City.Restart();
            if(!m6.City)pass.Follow(restart?15:m6.transform.position.z);
            float z=restart?15:Mathf.Clamp(m6.transform.position.z,15,ForestPass.Length);
            m6.Place(z);
            chaseHeading=m6.City?m6.City.Heading.eulerAngles.y:ForestPass.Heading(z)*Mathf.Rad2Deg;
            firstLamp=int.MinValue;
            thrust=lateral=bank=gradeAngle=speedBlend=heave=drift=0;
            pushRate=swingRate=lensSpeed=shiftPulse=lead=leadRate=0;
            impactOffset=impactRate=Vector3.zero;lastGear=1;
            neck=neckVelocity=Vector3.zero;gaze=gazeRate=headRoll=rollRate=0;
            Traffic.ResetFlow(m6.City?m6.City.Safe.z:z);
            View(CameraMode);
        }
        internal void SnapRoom(Quaternion rotation){
            Mist.Clear();snap=true;chaseHeading=rotation.eulerAngles.y;
            impactOffset=impactRate=neck=neckVelocity=Vector3.zero;firstLamp=int.MinValue;
        }
        Light Fill(string name,Color color,float radius){
            var light=new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(transform,false);
            light.type=LightType.Point;
            light.color=color;
            light.range=radius;
            light.cullingMask=1<<8;
            light.shadows=LightShadows.None;
            return light;
        }
        void Lighting(){
            var volume=gameObject.AddComponent<Volume>();
            volume.priority=10;
            volume.isGlobal=true;
            var profile=volume.profile;
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            grade=profile.Add<ColorAdjustments>();
            grade.contrast.Override(6);
            grade.saturation.Override(2);
            bloom=profile.Add<Bloom>();
            bloom.threshold.Override(.92f);
            bloom.intensity.Override(.33f);
            bloom.scatter.Override(.59f);
            bloom.highQualityFiltering.Override(false);
            bloom.maxIterations.Override(4);
            street=Fill("Pass • sodium",new Color(1,.79f,.62f),18);
            dash=Fill("Instruments",new Color(.53f,.74f,1),.87f);
            glows=gameObject.AddComponent<PassGlows>();
            Shader.SetGlobalTexture("_RevoraForest",RenderSettings.customReflectionTexture);
        }
        void OnDestroy(){
            Room?.Close();
            lens?.Close();
            Budget?.Close();
            Shader.SetGlobalFloat("_NightDetail",0);
            Time.timeScale=1;
            if(pipeline){pipeline.renderScale=oldScale;pipeline.shadowDistance=oldDistance;pipeline.mainLightShadowmapResolution=oldShadow;}
            Shader.SetGlobalVector("_VehicleCenter",Vector4.zero);
            Shader.SetGlobalFloat("_RevoraBeams",0);
            Shader.SetGlobalFloat("_RevoraInterior",0);
            Shader.SetGlobalTexture("_RevoraForest",null);
        }
        void View(int n){
            CameraMode=Mathf.Clamp(n,1,3);snap=true;
            Save("DrivingView",CameraMode);
            LoadSeat();
            lookYaw=lookPitch=0;
            inside=firstPerson=n==2;
            PauseCamera(false);
            grade.postExposure.Override(inside?.43f:.28f);
            target=new Vector3(0,.82f,0);
            yaw=0;
            distance=7.1f;
            pitch=n==1?12:n==2?10:5;
        }
        void Update(){
            if(Benchmark){Application.targetFrameRate=-1;return;}
            var k=Keyboard.current;
            var m=Mouse.current;
            var pad=Gamepad.current;
            Pointer(pad,m);
            Room.Tick();
            if(Room.Handle(k,m,pad)){
                StopRumble();Sound.Mix.Horn=false;
                Application.targetFrameRate=Room.Racing?60:Cluster.Animating?-1:60;
                return;
            }
            bool Hit(Key key)=>k!=null && k[key].wasPressedThisFrame;
            if(Cluster.Handle(k,m)){
                StopRumble();
                int cap=!Application.isFocused && !Application.isBatchMode?5:Cluster.Paused?(Cluster.Animating?-1:60):FrameLimit;
                if(Application.targetFrameRate!=cap)Application.targetFrameRate=cap;
                return;
            }
            Rumble(pad);
            var stick=pad?.rightStick.ReadValue()??Vector2.zero;
            bool rear=pad?.rightShoulder.isPressed==true;
            if(rear!=rearLook){
                rearLook=rear;
                PauseCamera(rear);
            }
            float response=1-Mathf.Exp(-(stick.sqrMagnitude>.001f?13:8)*Time.deltaTime);
            lookYaw=Mathf.Lerp(lookYaw,stick.x*(inside?92:150),response);
            lookPitch=Mathf.Lerp(lookPitch,-stick.y*(inside?43:26),response);
            if(pad!=null){
                if(pad.leftShoulder.wasPressedThisFrame){
                    View(CameraMode%3+1);
                    Sound.CueSound(Cue.Move);
                }
                if(pad.buttonEast.wasPressedThisFrame){ResetCar(false);Sound.CueSound(Cue.Select);}
                if(pad.buttonWest.wasPressedThisFrame){m6.lamps.lowBeam=!m6.lamps.lowBeam;Sound.CueSound(Cue.Switch);}
                if(pad.dpad.up.wasPressedThisFrame)Cluster.ToggleHud();
                if(stick.sqrMagnitude>.001f || pad.leftStick.IsActuated() || pad.rightTrigger.IsActuated(.05f) || pad.leftTrigger.IsActuated(.05f) || rear)
                    activeUntil=Time.unscaledTime+3;
            }
            if(Hit(Key.F8))ToggleLimit();
            if(Hit(Key.T) || pad?.buttonNorth.wasPressedThisFrame==true){
                m6.ToggleAssists();Sound.CueSound(Cue.Switch);
            }
            if(Mathf.Abs(m6.Speed)>.2f || (k!=null && k.anyKey.isPressed) ||
               m6.Throttle>.01f || m6.Launch || (m!=null && (m.leftButton.isPressed || m.rightButton.isPressed || m.scroll.ReadValue().y!=0)))
                activeUntil=Time.unscaledTime+3;
            int limit=!Application.isFocused && !Application.isBatchMode?5:Time.unscaledTime<activeUntil?Budget.Apply(FrameLimit):15;
            if(Room.Racing && (!Application.isFocused && !Application.isBatchMode || Time.unscaledTime>=activeUntil))
                limit=FrameLimit>0?Mathf.Min(60,FrameLimit):60;
            if(RoomTest.Headless)limit=60;
            else if(RoomTest.Enabled && RoomTest.Bench)limit=-1;
            if(Application.targetFrameRate!=limit)Application.targetFrameRate=limit;
            if(Hit(Key.H))Cluster.ToggleHud();
            if(Hit(Key.Digit1))View(1);
            if(Hit(Key.Digit2))View(2);
            if(Hit(Key.Digit3))View(3);
            if(Hit(Key.L))m6.lamps.lowBeam=!m6.lamps.lowBeam;
            if(Hit(Key.G))m6.lamps.runningLights=!m6.lamps.runningLights;
            if(m6.G90){
                if(Hit(Key.I)){m6.Ignition();Sound.CueSound(Cue.Switch);}
                if(Hit(Room.Racing?Key.N:Key.M)){m6.Manual=!m6.Manual;Save("Manual",m6.Manual?1:0);}
                if(Hit(Key.E) || pad?.dpad.right.wasPressedThisFrame==true){m6.Paddle(1);Save("Manual",m6.Manual?1:0);}
                if(Hit(Key.Q) || pad?.dpad.left.wasPressedThisFrame==true){m6.Paddle(-1);Save("Manual",m6.Manual?1:0);}
                if(Hit(Key.V) || pad?.dpad.down.wasPressedThisFrame==true)m6.Wipers=!m6.Wipers;
                Sound.Mix.Horn=k?.jKey.isPressed==true || pad?.leftStickButton.isPressed==true;
                if(Hit(Key.F) || pad?.rightStickButton.wasPressedThisFrame==true){
                    m6.HighBeam=!m6.HighBeam;
                    m6.lamps.lowBeam=true;
                    Sound.CueSound(Cue.Switch);
                }
                if(!m6.lamps.lowBeam)m6.HighBeam=false;
                if(Hit(Key.Z)){m6.lamps.leftIndicator=!m6.lamps.leftIndicator;m6.lamps.rightIndicator=false;}
                if(Hit(Key.X)){m6.lamps.rightIndicator=!m6.lamps.rightIndicator;m6.lamps.leftIndicator=false;}
                if(Hit(Key.C))m6.lamps.leftIndicator=m6.lamps.rightIndicator=!(m6.lamps.leftIndicator && m6.lamps.rightIndicator);
                if(Hit(Key.Z)||Hit(Key.X)||Hit(Key.C)||Hit(Key.V))Sound.CueSound(Cue.Switch);
            }
            if(Hit(Key.G)||Hit(Key.L))Sound.CueSound(Cue.Switch);
            if(Hit(Key.F8)||Hit(Key.H)||Hit(Key.R))Sound.CueSound(Cue.Select);
            if(Hit(Key.Digit1)||Hit(Key.Digit2)||Hit(Key.Digit3))Sound.CueSound(Cue.Move);
            if(Hit(Key.R))ResetCar(false);
            if(m==null)return;
            Vector2 delta=m.delta.ReadValue();
            if(m.leftButton.isPressed){
                yaw+=delta.x*.24f;
                pitch=Mathf.Clamp(pitch-delta.y*.19f,inside?-85:-12,85);
            }else if(CameraMode==1 && Mathf.Abs(m6.Speed)>2){
                float centre=1-Mathf.Exp(-5*Time.deltaTime);
                yaw=Mathf.LerpAngle(yaw,0,centre);
                pitch=Mathf.Lerp(pitch,12,centre);
            }
            if(CameraMode==1){
                if(m.rightButton.isPressed){
                    target-=(eye.transform.right*delta.x+eye.transform.up*delta.y)*(.00083f*distance);
                    target=new Vector3(Mathf.Clamp(target.x,-1,1),Mathf.Clamp(target.y,.12f,1.6f),Mathf.Clamp(target.z,-2.5f,2.3f));
                }
                float scroll=m.scroll.ReadValue().y;
                if(scroll!=0)distance=Mathf.Clamp(distance*Mathf.Exp(-.12f*Mathf.Sign(scroll)),4.9f,12);
            }
        }
        void FixedUpdate(){
            if(!m6.City || Loading)return;
            var body=m6.GetComponent<Rigidbody>();
            if(Mathf.Abs(body.position.z)<Expressway.Period*.5f+256)return;
            var delta=Vector3.back*(Mathf.Sign(body.position.z)*Expressway.Period);
            m6.City.Shift(delta);Traffic.Shift(delta);rain.Shift(delta);Mist.Shift(delta);
            if(Room.Racing)Room.Shift(delta);
            body.interpolation=RigidbodyInterpolation.None;
            body.position+=delta;
            body.interpolation=RigidbodyInterpolation.Interpolate;
            Physics.SyncTransforms();
        }
        void Position(){
            var car=m6.transform;
            var p=car.position;
            if(m6.City){
                if(!Loading){m6.City.Follow(p);m6.City.Remember(m6);}
                int lamp=Mathf.FloorToInt(p.z/32);
                float side=Mathf.Sign(p.x-Expressway.Center(p.z));
                for(int i=0;i<7;i++)pools[i]=Expressway.Lamp(lamp-3+i,side);
                Shader.SetGlobalFloat("_Covered",Expressway.Tunnel(p.z)?1:0);
                Shader.SetGlobalVectorArray("_PassLamps",pools);
            }else pass.Follow(p.z);
            int cell=Mathf.FloorToInt((p.z+2)/44);
            if(!m6.City && firstLamp!=cell-3){
                firstLamp=cell-3;
                for(int i=0;i<7;i++)pools[i]=ForestPass.Lamp(firstLamp+i);
                Shader.SetGlobalVectorArray("_PassLamps",pools);
                Shader.SetGlobalFloat("_FirstLamp",firstLamp);
            }
            street.transform.position=pools[3];
            bool cabin=inside && !rearLook && (!Cluster.Paused || Cluster.Preview);
            street.intensity=cabin?23:48;
            dash.transform.position=car.TransformPoint(-.38f,.94f,.53f);
            dash.intensity=m6.lamps.runningLights?.036f:.011f;
            var sun=car.InverseTransformPoint(pools[3])-Vector3.up*.92f;
            float energy=.94f*Mathf.Pow(Mathf.Clamp01(1-sun.sqrMagnitude/330),2);
            sun.Normalize();
            Shader.SetGlobalVector("_CabinSun",new Vector4(sun.x,sun.y,sun.z,energy));
            Shader.SetGlobalFloat("_CabinPower",m6.lamps.runningLights?1:0);
            Shader.SetGlobalVector("_NearestLamp",pools[3]);
            Shader.SetGlobalFloat("_CarSlope",car.forward.y);
            Shader.SetGlobalFloat("_Tail",m6.lamps.brake?4.8f:m6.lamps.runningLights||m6.lamps.lowBeam?1.35f:0);
            Shader.SetGlobalFloat("_RevoraBeams",m6.lamps.lowBeam?(m6.HighBeam?1.8f:1):0);
            Shader.SetGlobalVector("_VehicleCenter",new Vector4(p.x,p.y+.74f,p.z,1));
            var f=new Vector2(car.forward.x,car.forward.z).normalized;
            Shader.SetGlobalVector("_CarAxis",new Vector4(f.x,f.y,.7774f,1.5396f));
            if(Cluster.Paused && !Cluster.Preview){
                eye.fieldOfView=33;
                var offset=Quaternion.Euler(9,136,0);
                var position=p+car.rotation*(Vector3.up*.71f-offset*Vector3.forward*7.7f);
                eye.transform.SetPositionAndRotation(position,car.rotation*offset*Quaternion.Euler(0,-12,0));
                return;
            }
            FollowMotion(car,p);
        }
        void FollowMotion(Transform car,Vector3 p){
            float dt=Mathf.Clamp(Time.deltaTime,.001f,.1f);
            float Damp(float rate)=>1-Mathf.Exp(-rate*dt);
            float speed=m6.Speed;
            var local=car.InverseTransformDirection(m6.Velocity);
            var acceleration=m6.Acceleration;
            thrust=Mathf.SmoothDamp(thrust,Mathf.Clamp(acceleration.z/6.6f,-1.1f,1),ref pushRate,.18f);
            lateral=Mathf.SmoothDamp(lateral,Mathf.Clamp(acceleration.x/7.5f,-1,1),ref swingRate,.21f);
            float pace=Mathf.InverseLerp(6,260,m6.Kmh);
            speedBlend=Mathf.SmoothDamp(speedBlend,.55f*pace+.45f*Mathf.SmoothStep(0,1,pace),ref lensSpeed,.32f);
            float push=(rush switch {0=>0,1=>.55f,2=>1,_=>1.7f})*
                Mathf.Clamp01(speedBlend+Mathf.Max(0,thrust)*.16f*Mathf.InverseLerp(0,9,speed));
            if(lastGear>0 && m6.Gear!=lastGear && speed>5)shiftPulse=m6.Gear>lastGear?1:-.6f;
            lastGear=m6.Gear;
            shiftPulse*=Mathf.Exp(-dt*8);
            impactOffset=Vector3.SmoothDamp(impactOffset,-m6.Kick,ref impactRate,.075f);
            heave=Mathf.Lerp(heave,Mathf.Clamp(local.y,-.8f,.8f),Damp(9));
            float slip=Mathf.Atan2(local.x,Mathf.Max(5,Mathf.Abs(local.z)))*Mathf.Rad2Deg;
            drift=Mathf.Lerp(drift,Mathf.Clamp(slip,-42,42)*Mathf.InverseLerp(2,9,speed),Damp(8));
            float turn=Mathf.Clamp(m6.YawRate*.78f+m6.Steer*.023f,-1,1)*Mathf.InverseLerp(1,8,speed);
            lead=Mathf.SmoothDamp(lead,turn,ref leadRate,.19f);
            bank=Mathf.Lerp(bank,lateral*3.65f+lead*1.6f,Damp(5.6f));
            gradeAngle=Mathf.Lerp(gradeAngle,Mathf.Clamp(Mathf.DeltaAngle(0,car.eulerAngles.x),-12,12),Damp(4));
            float heading=car.eulerAngles.y;
            chaseHeading=Mathf.LerpAngle(chaseHeading,heading+drift*.83f,Damp(4.1f+speedBlend*1.6f));
            float lag=Mathf.Clamp(Mathf.DeltaAngle(heading,chaseHeading),-49,49);
            float motion=seat[5]*.01f;
            if(inside)motion*=Neck switch{0=>.55f,1=>.88f,2=>1.23f,_=>1.65f};
            Vector3 adjustment=new Vector3(seat[2],seat[0],seat[1])*.01f;
            // Look ahead with the steering input, then follow the path of travel
            // as rear slip grows. Countersteer must not pull the gaze away from it.
            float anticipation=Mathf.Clamp(m6.Steer*.095f,-1,1)*Mathf.InverseLerp(2,15,speed);
            float focus=Mathf.Lerp(anticipation*5.2f+lead*8.6f,drift*.83f,Mathf.InverseLerp(3,18,Mathf.Abs(drift)));
            if(!Cluster.Paused){
                gaze=Mathf.SmoothDampAngle(gaze,focus,ref gazeRate,.16f,115,dt);
                headRoll=Mathf.SmoothDamp(headRoll,bank*.84f+anticipation*1.25f,ref rollRate,.17f);
                var displacement=new Vector3(-lateral*.054f+gaze*.0015f,-heave*.029f-.009f*Mathf.Abs(lateral),-thrust*.05f+shiftPulse*.019f);
                neck=Vector3.SmoothDamp(neck,displacement,ref neckVelocity,.105f);
            }
            if(CameraMode==3 && !rearLook){
                var mount=(m6.G90?new Vector3(0,1.125f,.99f):new Vector3(0,1.045f,.98f))+adjustment;
                eye.fieldOfView=67+seat[4]+motion*push*6;
                eye.transform.SetPositionAndRotation(car.TransformPoint(mount+motion*(impactOffset*.016f+neck*.09f)),
                    car.rotation*Quaternion.Euler(pitch+seat[3]+lookPitch-motion*thrust*.55f,
                    yaw+lookYaw+motion*lead*1.6f,motion*bank*.19f));
                return;
            }
            if(inside && !rearLook){
                var eyes=m6.G90?new Vector3(-.395f,1.163f,-.007f):new Vector3(-.397f,1.098f,-.011f);
                var anchor=Vector3.Lerp(eyes,car.InverseTransformPoint(m6.driver.EyePoint),Mathf.Min(.58f,motion*.45f));
                var offset=anchor+adjustment+(neck+impactOffset*.035f)*motion;
                // Follow the eye line. When looking down, pivot forward around
                // the base of the skull, keeping the near plane ahead of the neck.
                float down=Mathf.SmoothStep(0,1,Mathf.InverseLerp(25,84,pitch+seat[3]+lookPitch));
                offset.z=Mathf.Max(offset.z+.012f+down*.066f,anchor.z-.078f+.158f*down);
                offset.y=Mathf.Clamp(offset.y,1.077f,1.245f);
                var horizon=Quaternion.Euler(gradeAngle,heading,0);
                var basis=Quaternion.Slerp(car.rotation,horizon,Mathf.Clamp01(.85f-motion*.18f));
                eye.fieldOfView=(firstPerson?82:65)+seat[4]+3.1f*push*seat[5]*.01f;
                float autoLook=firstPerson?gaze*motion*(1-Mathf.Clamp01(Mathf.Abs(lookYaw)/65)):0;
                eye.transform.SetPositionAndRotation(car.TransformPoint(offset),basis*Quaternion.Euler(
                    Mathf.Clamp(pitch+seat[3]+lookPitch+motion*(-thrust*2.7f+shiftPulse*.68f+impactOffset.z*4),-85,81),
                    yaw+lookYaw+autoLook,(headRoll+impactOffset.x*4)*motion));
                return;
            }
            // Interpolated chassis translation is the reference. Only smooth the
            // offset, never chase a world position extrapolated from physics FPS.
            float blend=motion*(ChaseStyle==0?0:ChaseStyle==1?.66f:1.16f);
            float fov=rearLook?43:38+seat[4]+push*motion*8;
            smoothLens=snap?fov:Mathf.Lerp(smoothLens,fov,Damp(6));
            eye.fieldOfView=Mathf.Clamp(smoothLens,29,79);
            float azimuth=heading+Mathf.Clamp(lag*blend,-19,19)+(rearLook?180:yaw+lookYaw);
            var frame=Quaternion.Euler(0,azimuth,0);
            float floor=m6.City?Expressway.Height(p.z):ForestPass.Surface(p.x,p.z);
            float lift=Mathf.Clamp(p.y-floor,0,1.2f);
            chaseLift=snap?lift:Mathf.Lerp(chaseLift,lift,Damp(7));
            var pivot=new Vector3(p.x,floor+chaseLift+1.04f,p.z);
            float depth=Mathf.Clamp(distance-adjustment.z+blend*push*.72f,4.7f,12);
            float elev=rearLook?12:Mathf.Clamp(pitch+seat[3]+lookPitch+gradeAngle*.75f,3,69);
            var boom=frame*Quaternion.Euler(elev,0,0)*Vector3.back;
            int mask=m6.City?Expressway.WallMask|Expressway.RoadMask:1|Expressway.RoadMask;
            float free=depth;
            if(Physics.SphereCast(pivot,.22f,boom,out var wall,depth,mask,QueryTriggerInteraction.Ignore))
                free=Mathf.Max(.05f,wall.distance-.16f);
            clearance=snap?free:Mathf.Min(free,Mathf.Lerp(clearance,free,Damp(5)));
            // Keep the lens above the roof even when a barrier is touching the bumper.
            float rise=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.8f,5.1f,clearance));
            var end=pivot+boom*clearance+Vector3.up*(rise*2.45f+adjustment.y);
            var aim=pivot+frame*(target-new Vector3(0,.82f,0)+new Vector3(adjustment.x,-.012f+speedBlend*.13f,blend*speedBlend*.95f));
            if(m6.City){
                if(Expressway.Tunnel(p.z) || Expressway.Tunnel(end.z))
                    end.y=Mathf.Min(end.y,Expressway.Height(end.z)+5.9f);
            }else end.y=Mathf.Max(end.y,ForestPass.Surface(end.x,end.z)+.44f);
            eye.transform.SetPositionAndRotation(end,Quaternion.LookRotation(aim-end));
            snap=false;
        }
        void LateUpdate(){
            if(RoomTest.Headless){
                if(!Loading){
                    if(m6.City){m6.City.Follow(m6.transform.position);m6.City.Remember(m6);}
                    else pass.Follow(m6.transform.position.z);
                }
                return;
            }
            if(photo!=Cluster.Photo){
                photo=Cluster.Photo;
                eye.cullingMask=photo?1<<5:sceneMask;
                eye.clearFlags=photo?CameraClearFlags.SolidColor:CameraClearFlags.Skybox;
                eye.GetUniversalAdditionalCameraData().renderPostProcessing=!photo;
            }
            Sound.Track(m6,inside,Cluster.Paused);
            rain.Track(m6);
            Position();
            Mist.Track(m6,particles);
            Room.Effects(eye);
            Traffic.Effects(glows,eye,Sound.Mix,Mist);
            glows.UpdateLights(pools,m6,eye);
            display.Refresh(inside && !rearLook && !Cluster.Paused && mirrors>0,m6.City,mirrors);
            var road=m6.City?m6.City.Reflection:pass.Reflection;
            road.Refresh(eye,!photo && !Loading && reflect==2 && Prefs.Weather!=0);
            Cluster.Draw();
            Room.Labels(eye);
            bool driving=!Cluster.Paused && !Loading;
            lens.Set(m6,driving?blur:0,driving && Cluster.Visible && DialBlur,Traffic.Count>0);
        }
    }
}
