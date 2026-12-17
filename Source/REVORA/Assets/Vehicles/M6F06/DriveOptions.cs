using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Revora {
    public sealed partial class M6View {
        static readonly int[] Caps={20,30,45,60,75,90,120,144,-1};
        static readonly int[] Scales={65,75,85,100,115,125,150,175};
        static readonly string[] Presets={"Эко","Баланс","Высокое","Ультра","Свои","Ультра+"};
        static readonly string[] Shadows={"Выкл.","1024","2048","4096"};
        static readonly string[] AA={"Выкл.","FXAA","SMAA"};
        static readonly string[] Mirrors={"Выкл.","256 / 512","512 / 1024"};
        static readonly string[] Modes={"1280 × 720","1600 × 900","1920 × 1080","Во весь экран"};
        int preset,scale,shadow,aa,mirrors,mode,windowedMode,oldShadow,drawDistance=2,reflect=2;
        static readonly float[] Ranges={390,550,720,940};
        static readonly string[] Reflections={"Выкл.","Умеренные","Высокие"};
        static readonly string[] ChaseNames={"Строгая","Плавная","Динамичная"};
        static readonly string[] Strength={"Выкл.","Слабо","Умеренно","Сильно"};
        int rush,blur,particles;
        public bool DialBlur {get;private set;}
        public void ToggleDialBlur(){
            DialBlur=!DialBlur;Save("DialBlur",DialBlur?1:0);
        }
        void ApplyRange(){
            eye.farClipPlane=m6.City?Ranges[drawDistance]+8:110;
            Shader.SetGlobalFloat("_RoadRange",Ranges[drawDistance]);
            Shader.SetGlobalFloat("_Reflections",reflect*.5f);
        }
        float oldDistance;
        public bool Vibration {get;private set;}
        public string CapLabel=>FrameLimit<0?"Без лимита":FrameLimit.ToString();
        static int Cycle(int x,int step,int length)=>(x+(step==0?1:step)+length)%length;
        static void Save(string key,int value){
            if(!Application.isBatchMode && !Benchmark && !RoomTest.Enabled)PlayerPrefs.SetInt(key,value);
        }
        public void ToggleLimit(int dir=1){
            FrameLimit=Caps[Cycle(System.Array.IndexOf(Caps,FrameLimit),dir,Caps.Length)];
            Save("FrameLimit",FrameLimit);
        }
        public void ToggleVibration(){
            Vibration=!Vibration;
            StopRumble();
            Save("ImpactVibration",Vibration?1:0);
        }
        void LoadVideo(){
            rush=Prefs.Get("SpeedFov",2,3);
            blur=Prefs.Get("RoadBlur",2,3);
            particles=Prefs.Get("RoadSpray",2,2);
            DialBlur=Prefs.Get("DialBlur",1)==1;
            oldDistance=pipeline.shadowDistance;oldShadow=pipeline.mainLightShadowmapResolution;
            Vibration=PlayerPrefs.GetInt("ImpactVibration",0)==1;
            mode=Prefs.Get("WindowMode",0,3);
            windowedMode=mode==3?Mathf.Clamp(PlayerPrefs.GetInt("WindowedMode",0),0,2):mode;
            if(mode!=0)ApplyWindow();
            int p=Mathf.Clamp(PlayerPrefs.GetInt("VideoPreset",PlayerPrefs.GetInt("Sharp",1)),0,5);
            SetPreset(p==4?3:p,false);
            if(p==4){
                preset=4;
                scale=Mathf.Clamp(PlayerPrefs.GetInt("ScaleIndex",3),0,7);
                aa=Mathf.Clamp(PlayerPrefs.GetInt("AntiAlias",0),0,2);
                shadow=Mathf.Clamp(PlayerPrefs.GetInt("ShadowLevel",1),0,3);
                mirrors=Mathf.Clamp(PlayerPrefs.GetInt("Mirrors",1),0,2);
                bloom.active=PlayerPrefs.GetInt("Bloom",1)==1;
                drawDistance=Prefs.Get("DrawDistance",2,3);
                reflect=Prefs.Get("ReflectionLevel",2,2);
                ApplyVideo(false);
            }
        }
        public void ToggleFullscreen()=>SetWindow(mode==3?windowedMode:3);
        void SetWindow(int next){
            mode=next;
            if(mode!=3)windowedMode=mode;
            Save("WindowedMode",windowedMode);
            Save("WindowMode",mode);
            ApplyWindow();
        }
        void ApplyWindow(){
            if(Application.isEditor || Application.isBatchMode || Benchmark || RoomTest.Enabled)return;
            int w=mode==3?Display.main.systemWidth:1280+mode*320;
            int h=mode==3?Display.main.systemHeight:w*9/16;
            Screen.SetResolution(w,h,mode==3?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed);
        }
        public void SetPreset(int p,bool save=true){
            preset=p;
            scale=p==0?2:3;
            aa=p==0?0:p==1?1:2;
            shadow=Mathf.Clamp(p,1,3);
            mirrors=Mathf.Min(p,2);
            reflect=p==0?1:2;
            drawDistance=p==5?3:Mathf.Min(p,2);
            bloom.active=p>0;
            ApplyVideo(save);
        }
        void ApplyVideo(bool save){
            ApplyRange();
            pipeline.renderScale=Scales[scale]*.01f;
            pipeline.mainLightShadowmapResolution=shadow<2?1024:shadow==2?2048:4096;
            pipeline.shadowDistance=shadow switch {0=>0,1=>24,2=>52,_=>85};
            var data=eye.GetUniversalAdditionalCameraData();
            data.antialiasing=aa==2?AntialiasingMode.SubpixelMorphologicalAntiAliasing:aa==1?AntialiasingMode.FastApproximateAntialiasing:AntialiasingMode.None;
            bool plus=preset==5 || scale==7;
            Shader.SetGlobalFloat("_NightDetail",plus?1:0);
            data.antialiasingQuality=scale>=5 && !plus?AntialiasingQuality.Medium:AntialiasingQuality.High;
            bloom.highQualityFiltering.Override(plus || scale>=4);
            bloom.downscale.Override(scale>=5 && !plus?BloomDownscaleMode.Quarter:BloomDownscaleMode.Half);
            bloom.maxIterations.Override(plus?6:scale>=4?5:4);
            if(!save)return;
            Save("VideoPreset",preset);Save("ScaleIndex",scale);Save("AntiAlias",aa);
            Save("ShadowLevel",shadow);Save("Mirrors",mirrors);Save("Bloom",bloom.active?1:0);
            Save("DrawDistance",drawDistance);Save("ReflectionLevel",reflect);
        }
        public string VideoLabel(int row)=>row switch {
            0=>Presets[preset],1=>Modes[mode],2=>Scales[scale]+" %",3=>AA[aa],
            4=>Shadows[shadow],5=>bloom.active?"Вкл.":"Выкл.",6=>Mirrors[mirrors],7=>Budget.Label,
            8=>Ranges[drawDistance]+" м",9=>Reflections[reflect],10=>Strength[blur],
            11=>particles==0?"Выкл.":particles==1?"Средне":"Высоко",_=>""};
        public void VideoChange(int row,int dir){
            if(row==0){
                int next=Cycle(preset==5?4:preset,dir,5);
                SetPreset(next==4?5:next);return;
            }
            if(row==7){Budget.Change(dir);return;}
            if(row==1){SetWindow(Cycle(mode,dir,4));return;}
            if(row==10){blur=Cycle(blur,dir,4);Save("RoadBlur",blur);return;}
            if(row==11){particles=Cycle(particles,dir,3);Save("RoadSpray",particles);return;}
            preset=4;
            switch(row){
                case 2:scale=Cycle(scale,dir,Scales.Length);break;
                case 3:aa=Cycle(aa,dir,3);break;
                case 4:shadow=Cycle(shadow,dir,4);break;
                case 5:bloom.active=!bloom.active;break;
                case 6:mirrors=Cycle(mirrors,dir,3);break;
                case 8:drawDistance=Cycle(drawDistance,dir,4);break;
                case 9:reflect=Cycle(reflect,dir,3);break;
            }
            ApplyVideo(true);
        }
        public string HandlingLabel(int i)=>i switch {
            0=>m6.Sensitivity+" %",1=>m6.TurnSpeed+" %",2=>m6.ReturnSpeed+" %",3=>m6.Deadzone+" %",
            4=>m6.Curve+" %",5=>m6.Stability+" %",6=>m6.Relaxed?"Да":"Нет",7=>ChaseNames[ChaseStyle],8=>Strength[rush],_=>""};
        public void HandlingChange(int row,int dir){
            int step=dir<0?-1:1;
            int Set(string key,int value,int min,int max,int unit=5){
                int result=Mathf.Clamp(value+unit*step,min,max);Save(key,result);return result;
            }
            switch(row){
                case 0:m6.Sensitivity=Set("Sensitivity",m6.Sensitivity,50,160);break;
                case 1:m6.TurnSpeed=Set("TurnSpeed",m6.TurnSpeed,50,200);break;
                case 2:m6.ReturnSpeed=Set("ReturnSpeed",m6.ReturnSpeed,50,200);break;
                case 3:m6.Deadzone=Set("Deadzone",m6.Deadzone,0,35,1);break;
                case 4:m6.Curve=Set("Curve",m6.Curve,0,90);break;
                case 5:m6.Stability=Set("Stability",m6.Stability,30,150);break;
                case 6:m6.Relaxed=!m6.Relaxed;Save("Relaxed",m6.Relaxed?1:0);break;
                case 7:ChaseStyle=Cycle(ChaseStyle,step,3);Save("ChaseStyle",ChaseStyle);break;
                case 8:rush=Cycle(rush,step,4);Save("SpeedFov",rush);break;
            }
            if(row is 1 or 2 or 5)Room?.HandlingChanged();
        }
        // Per-view offsets in centimetres, degrees, and percent.
        readonly int[] seat=new int[6];
        string SeatKey(int i)=>m6.G90?$"G90.{CameraMode}.{i}":CameraMode==3?$"Hood.{i}":$"View{(CameraMode==2?4:1)}.{i}";
        void LoadSeat(){
            for(int i=0;i<6;i++)seat[i]=PlayerPrefs.GetInt(SeatKey(i),i==5?100:0);
        }
        public string SeatLabel(int i)=>i>=6?"":seat[i]+(i<3?" см":i<5?"°":" %");
        public void SeatChange(int row,int dir){
            int bound=row switch {0=>inside?6:65,1=>inside?10:200,2=>inside?7:75,3=>16,4=>15,_=>150};
            if(CameraMode==3 && row<3)bound=row==0?10:row==1?20:55;
            if(row==6){
                for(int i=0;i<6;i++)seat[i]=i==5?100:0;
                yaw=0;
                pitch=CameraMode switch {1=>12,2=>10,_=>5};
                distance=7.1f;
                target=new Vector3(0,.82f,0);
            }else{
                int step=row==5?10:row<3 && !inside?5:1;
                seat[row]=Mathf.Clamp(seat[row]+step*(dir<0?-1:1),row==5?0:-bound,bound);
            }
            for(int i=0;i<6;i++)Save(SeatKey(i),seat[i]);
        }
    }
}
