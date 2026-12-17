using System;
using System.Collections.Concurrent;
using System.IO;
using UnityEngine;

namespace Revora {
    public enum Cue {Forest,Asphalt,Gravel,Skid,Scrape,Switch,Lever,Clank,Crash,Move,Select,Back,Open,
        Rub,Slide,Lock,Drift,Hood,SteelA,SteelB,SteelC,WoodA,WoodB,Rail,Shift,Grind,Stones,Howl,Thud}

    // Wheel and collision state is sampled on the main thread. Only plain
    // buffers, interpolated controls and queued transients reach the DSP.
    [RequireComponent(typeof(AudioSource))]
    public sealed class DriveSound : MonoBehaviour {
        public RideMix Mix {get;private set;}
        public int Volume {get;private set;}
        public int Blocks {get;private set;}
        public void AdjustVolume(int direction){
            Volume=direction==0?(Volume+10)%110:Mathf.Clamp(Volume+10*direction,0,100);
            Mix.Volume=Volume*.01f;
            PlayerPrefs.SetInt("Volume",Volume);
            PlayerPrefs.Save();
        }
        AudioClip clock;
        bool hand,blink;
        int gear=1;
        float contact,nextHit,previousGas;
        void Awake(){
            var src=GetComponent<AudioSource>();
            src.playOnAwake=false;
            src.spatialBlend=0;
            src.priority=0;
            src.loop=true;
            int rate=AudioSettings.outputSampleRate;
            if(rate<=0)rate=48000;
            Mix=new RideMix(rate);
            Volume=Mathf.Clamp(PlayerPrefs.GetInt("Volume",80),0,100);
            Mix.Volume=Volume*.01f;
            clock=AudioClip.Create("REVORA DSP",rate,2,rate,false);
            src.clip=clock;
            src.Play();
        }
        void OnDestroy(){if(clock)Destroy(clock);}
        #if UNITY_EDITOR
        volatile bool offline;
        public void CaptureOffline(){
            offline=true;
            GetComponent<AudioSource>().Stop();
            Mix=new RideMix(48000);
            gear=1;hand=false;previousGas=0;
        }
        #endif
        void OnAudioFilterRead(float[] data,int channels){
            var mixer=Mix;
            #if UNITY_EDITOR
            if(offline){Array.Clear(data,0,data.Length);return;}
            #endif
            mixer?.Render(data,channels);
            Blocks++;
        }
        public void CueSound(Cue cue)=>Mix.Trigger(cue,cue==Cue.Move?.105f:.18f);
        float scrapeLevel,previousLoad,nextBump;
        void OnCollisionEnter(Collision hit)=>Contact(hit,true);
        void OnCollisionStay(Collision hit)=>Contact(hit,false);
        void Contact(Collision hit,bool fresh){
            if(hit.contactCount==0)return;
            var point=hit.GetContact(0);
            var p=transform.InverseTransformPoint(point.point);
            float strength=hit.impulse.magnitude/GetComponent<Rigidbody>().mass;
            bool wood=hit.collider is CapsuleCollider;
            float across=Vector3.ProjectOnPlane(hit.relativeVelocity,point.normal).magnitude;
            if(across>1 && strength>.014f){
                contact=Time.time+.085f;
                scrapeLevel=Mathf.Clamp01(across*.08f)*Mathf.Clamp01(strength*6);
                Mix.ScrapePan=Mathf.Clamp(p.x,-1,1);
                Mix.Wood=wood;
            }
            if(strength<(fresh?.22f:1.5f) || Time.time<nextHit && strength<3)return;
            nextHit=Time.time+.095f;
            Mix.Impact(strength,p.x,p.z,wood,across);
        }
        public void Track(M6Drive car,bool inside,bool paused){
            Mix.Paused=paused;
            Mix.Five=car.G90;
            Mix.Tc=car.G90 && car.Throttle>.2f?car.TractionCut:0;
            if(paused)return;
            bool flash=car.G90 && (car.lamps.leftIndicator || car.lamps.rightIndicator) &&
                Mathf.Repeat(Time.time*car.lamps.flashesPerSecond,1)<.5f;
            if(car.G90 && flash!=blink)Mix.Accessory(flash?26:27,.063f);
            blink=flash;
            Mix.Cabin=inside?1:0;
            Mix.Rpm=car.Rpm;
            Mix.Gas=car.Launch?.85f:car.Throttle;
            Mix.EngineOn=car.Running;
            Mix.Limiter=car.Limiter;
            Mix.Speed=car.Kmh;
            Mix.Brake=car.Brake;
            Mix.Scrape=Time.time<contact?scrapeLevel:0;
            float slip=0,rough=0,ground=0,weight=0;
            for(int i=0;i<4;i++){
                var c=car.contact[i];
                slip=Mathf.Max(slip,Mix.Tire(i,c));
                if(c.load<=0)continue;
                ground+=.25f;
                rough+=c.gravel*.25f;
                weight+=c.load;
            }
            if(weight>5.6f && weight-previousLoad>1.65f && Time.time>nextBump && car.Kmh>6){
                Mix.Trigger(Cue.Thud,Mathf.Min(.43f,(weight-4)*.068f),.85f);
                nextBump=Time.time+.18f;
            }
            previousLoad=weight;
            Mix.Ground=ground;
            Mix.Rough=rough;
            Mix.Skid=slip;
            if(hand!=car.Handbrake)Mix.Trigger(Cue.Lever,.24f,car.Handbrake?1:1.23f);
            if(gear!=car.Gear){
                if(gear>0 && car.Gear>0 && car.Kmh>5)Mix.Shift(car.Gear>gear);
            }
            if(previousGas>.3f && car.Throttle<.15f && car.Rpm>3200)Mix.Lift();
            gear=car.Gear;hand=car.Handbrake;previousGas=car.Throttle;
        }
    }

    public sealed class RideMix {
        public volatile float Rpm=790,Gas,Speed,Cabin,Skid,Rough,Ground=1,Brake,Scrape;
        public volatile float PassLeft,PassRight;
        float passingL,passingR;
        public volatile bool Paused;
        public volatile bool Five;
        public volatile bool Horn;
        public volatile float Tc;
        float hornGain,tcGain;
        double hornTime;
        readonly float[][] g90=new float[28][];
        // Share the original exterior V8 and tyre banks across remote drivers.
        sealed class Motor {
            public volatile float rpm,gas,volume,pan,slip;
            public volatile bool horn;
            public float level,rev;
            public double angle,time;
        }
        readonly Motor[] motors={new(),new(),new(),new(),new(),new(),new(),new()};
        volatile int activeMotors;
        internal void Remote(int id,float rpm,float gas,float volume,float pan,bool horn,float slip){
            var m=motors[id];
            m.rpm=rpm;m.gas=gas;m.pan=pan;m.horn=horn;m.slip=slip;m.volume=volume;
            if(volume>0)activeMotors|=1<<id;else activeMotors&=~(1<<id);
        }
        void MixRemote(ref float mid,ref float stereo){
            int mask=activeMotors;
            for(int i=0;mask!=0;i++,mask>>=1){
                if((mask&1)==0)continue;
                var m=motors[i];
                m.rev+=(m.rpm-m.rev)*smooth;m.level+=(m.volume-m.level)*smooth;
                m.angle+=m.rev*(2048.0/2880000)*step;m.time+=step;
                int j=0;while(j<3 && m.rev>external[j+1])j++;
                float t=Ease((m.rev-external[j])/(external[j+1]-external[j]));
                float sample=(Sample(g90[j],m.angle)*(1-t)+Sample(g90[j+1],m.angle)*t)*(.11f+m.gas*.25f)*Sat(m.rev/800);
                if(m.horn)sample+=Sample(g90[20],m.time)*.3f;
                if(m.slip>.01f)sample+=Sample(g90[21],m.time)*m.slip*.14f;
                sample*=m.level*(1-.5f*cabin);
                mid+=sample;stereo+=sample*m.pan*.83f;
            }
        }
        public void Accessory(int index,float gain)=>events.Enqueue((-3,gain,index,0,0));
        static readonly float[] external={790,2340,3975,5085,6870},internalRpm={790,2085,2805,3200,6780};
        static readonly float[] outsideCoast={2010,5430,6780},insideCoast={2550,4260,6480};
        float Layer(int first,float[] points){
            int i=0;
            while(i<points.Length-2 && rpm>points[i+1])i++;
            float t=Ease((rpm-points[i])/(points[i+1]-points[i]));
            return Sample(g90[first+i],crank)*(1-t)+Sample(g90[first+i+1],crank)*t;
        }
        float V8(bool inside,float opened){
            float on=inside?Layer(5,internalRpm):Layer(0,external);
            float off=inside?Layer(13,insideCoast):Layer(10,outsideCoast);
            return on+(off-on)*overrun*(1-opened);
        }
        void Transient(int index,float gain,float delay=0){
            voices[voice]=new Voice{clip=g90[index],gain=gain,pitch=1,delay=delay};
            voice=(voice+1)%voices.Length;
        }
        public volatile float Volume=1;
        readonly float[][] road=new float[29][];
        readonly float[] wind,hiss,air;
        public volatile bool EngineOn=true;
        public volatile float Limiter;
        float limiting,overrun,exhaust,blip;
        double limiterPhase;
        readonly float step,smooth;
        readonly ConcurrentQueue<(int cue,float gain,float pitch,float pan,float delay)> events=new();
        struct Voice {public float[] clip;public float position,gain,pitch,pan,delay;public bool ui;}
        readonly Voice[] voices=new Voice[22];
        int voice;
        float rpm=790,load,speed,cabin,gravel,ground=1,brake,scrape,world=1;
        float running,cutTime=50000,release,low,body,airflow,master;
        double crank,clock,tyres;
        public volatile float ScrapePan;
        public volatile bool Wood;
        sealed class ContactVoice {
            public volatile float demand,lockup,dirt,tone,scuff;
            public float intensity,pitch,braking,loose,rustle;
            public double phase;
        }
        readonly ContactVoice[] corners={new(),new(),new(),new()};
        public float Tire(int i,M6Drive.Patch c){
            var corner=corners[i];
            float side=Math.Abs(c.side),spin=Math.Abs(c.spin);
            float slide=(float)Math.Sqrt(side*side+spin*spin*.68f);
            float travel=Math.Abs(c.road);
            float lateral=side/Math.Max(4,travel);
            float excess=Math.Max(Sat((lateral-.075f)*4),Sat((Math.Abs(c.slip)-.14f)*2.3f));
            float contact=Sat(c.load*1.8f);
            corner.scuff=contact*Sat((slide-.38f)/3)*(.3f+.7f*excess);
            corner.demand=contact*excess*Sat((slide-1.15f)/5.7f)*Math.Min(1.25f,.56f+.44f*c.load);
            corner.lockup=spin/(.1f+spin+side);
            corner.dirt=c.gravel;
            corner.tone=.67f+.026f*i+.2f*Sat(travel/38)+.22f*Sat(slide/13)-.09f*c.heat-.047f*c.load;
            return Sat(corner.demand);
        }
        int strike;
        public void Impact(float delta,float x,float z,bool wood,float tangent){
            float pan=Math.Clamp(x*.76f,-.8f,.8f);
            float energy=Sat((float)Math.Sqrt(delta/12)),hard=Sat((delta-2)/9);
            int take=(strike++%3);
            float pitch=1.18f-.38f*energy+take*.046f;
            Trigger(Cue.Thud,energy*.71f,pitch*.82f,pan*.6f);
            Trigger(Math.Abs(z)>1.75f?Cue.Hood:(Cue)((int)Cue.SteelA+take),energy*.68f,pitch,pan,.008f);
            if(wood)Trigger(take==1?Cue.WoodA:Cue.WoodB,energy*.81f,pitch,pan,.021f);
            else Trigger(Cue.Rail,energy*(.16f+.4f*Sat(tangent/9)),pitch,pan,.035f+.013f*take);
            if(hard>.02f)Trigger((Cue)((int)Cue.SteelA+(take+1)%3),hard*.65f,pitch*.76f,pan,.062f);
            if(delta>8)Trigger(Cue.Crash,Sat((delta-8)/9)*.65f,pitch,pan,.04f);
        }
        readonly float[] reflections=new float[8192];
        int tap,left,right;
        float rumble,tail,boost;
        public RideMix(int rate){
            step=48000f/rate;
            left=(int)(rate*.0143f);right=(int)(rate*.0227f);
            smooth=1.0f/(rate*.032f);
            using var b=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Air").bytes));
            wind=Read(b);hiss=Read(b);air=Read(b);
            using var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Road").bytes));
            for(int i=0;i<road.Length;i++)road[i]=Read(r);
            using var five=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("G90/V8").bytes));
            for(int i=0;i<g90.Length;i++)g90[i]=Read(five);
        }
        static float[] Read(BinaryReader reader){
            int n=reader.ReadInt32();
            var pcm=new short[n];Buffer.BlockCopy(reader.ReadBytes(n*2),0,pcm,0,n*2);
            return Array.ConvertAll(pcm,x=>x/32768f);
        }
        public void Trigger(Cue cue,float gain,float pitch=1,float pan=0,float delay=0)=>events.Enqueue(((int)cue,gain,pitch,pan,delay));
        public void Shift(bool up){
            events.Enqueue((-1,up?1:0,1,0,0));
        }
        public void Lift()=>events.Enqueue((-2,1,1,0,0));
        static float Sample(float[] x,double time){
            long index=(long)time;
            int a=(int)(index%x.Length);
            return x[a]+(x[a+1==x.Length?0:a+1]-x[a])*(float)(time-index);
        }
        static float Sat(float v)=>v<0?0:v>1?1:v;
        static float Limit(float v)=>Math.Max(-.98f,Math.Min(.98f,v/(1+.43f*Math.Abs(v))));
        bool upshift;
        static float Ease(float x){x=Sat(x);return x*x*(3-2*x);}
        public void Render(float[] data,int channels){
            while(events.TryDequeue(out var e)){
                if(e.cue==-3){Transient((int)e.pitch,e.gain);continue;}
                if(e.cue==-2){
                    if(Five){Transient(cabin>.5f?24:16,.135f,3600);Transient(19,.055f);}
                    else release=1;
                    continue;
                }
                if(e.cue==-1){
                    cutTime=0;upshift=e.gain>0;
                    if(Five && upshift && load>.45f)Transient(cabin>.5f?18:17,.14f*load);
                    continue;
                }
                voices[voice]=new Voice{clip=road[e.cue],pitch=e.pitch,gain=e.gain,pan=e.pan,delay=e.delay*48000,ui=e.cue>=(int)Cue.Move && e.cue<=(int)Cue.Open};
                voice=(voice+1)%voices.Length;
            }
            float desired=Paused?0:1;
            for(int k=0;k<data.Length;k+=channels){
                float ui=0,fx=0,stereo=0;
                for(int i=0;i<voices.Length;i++){
                    ref var v=ref voices[i];
                    if(v.clip==null)continue;
                    if(v.delay>0){v.delay-=step;continue;}
                    float y=Sample(v.clip,v.position)*v.gain;
                    stereo+=v.pan*y;
                    if(v.ui)ui+=y;else fx+=y;
                    v.position+=step*v.pitch;
                    if(v.position>=v.clip.Length)v.clip=null;
                }
                world+=(desired-world)*smooth;
                master+=(Volume-master)*smooth*3;
                if(world<.0001f && desired==0){
                    for(int j=0;j<channels;j++)data[k+j]=ui*master;
                    continue;
                }
                rpm+=(Rpm-rpm)*smooth*1.55f;
                load+=(Gas-load)*smooth*.42f;
                speed+=(Speed-speed)*smooth;
                cabin+=(Cabin-cabin)*smooth*.3f;
                gravel+=(Rough-gravel)*smooth;
                ground+=(Ground-ground)*smooth;
                brake+=(Brake-brake)*smooth;
                scrape+=(Scrape-scrape)*smooth;
                float power=Sat((rpm-790)/6200);
                crank+=rpm*(2048.0/2880000)*step;
                running+=((EngineOn?1:0)-running)*smooth*.45f;
                // Continuous crank, no gearbox click or re-triggered recording.
                // The DCT unloads for 115 ms; downshifts briefly reopen the throttle.
                float transfer=Ease(cutTime/1056)*(1-Ease((cutTime-1940)/3580));
                cutTime=Math.Min(10000,cutTime+step);
                blip+=((upshift?0:transfer*.52f)-blip)*smooth*1.6f;
                limiting+=(Limiter-limiting)*smooth;
                limiterPhase+=step*(8.1+1.4*limiting)/48000;
                if(limiterPhase>=1)limiterPhase-=1;
                float pulse=limiting*(.24f+.57f*Ease((float)limiterPhase*4)*(1-Ease(((float)limiterPhase-.41f)*2.1f)));
                boost+=(load-boost)*smooth*.16f;
                float opened=Sat((.73f*load+.27f*boost)*(1-(upshift?.86f:0)*transfer)+blip)*(1-pulse);
                overrun+=((1-load)*Sat((rpm-1050)/1150)-overrun)*smooth*.45f;
                float motor=cabin<.001f?V8(false,opened):cabin>.999f?V8(true,opened):
                    V8(false,opened)*(1-cabin)+V8(true,opened)*cabin;
                motor*=1.24f;
                body+=(motor-body)*Math.Min(.95f,step*(.065f+.24f*opened+.06f*power));
                rumble+=(body-rumble)*Math.Min(.8f,step*.024f);
                float induction=(motor-body)*opened*(.08f+.16f*power);
                motor=(body*.69f+motor*.16f+rumble*.46f+induction)*(.28f+.055f*power+opened*(.21f+.25f*power));
                motor+=rumble*(boost-load)*power*.23f;
                exhaust+=(motor-exhaust)*Math.Min(.86f,step*.038f);
                motor=(motor*(1-.46f*pulse)+exhaust*(.14f+transfer*.19f))*running;
                low+=(motor-low)*Math.Min(.93f,.057f*step);
                motor+=(low*.83f-motor)*cabin*(Five?.37f:.82f);
                tail+=(motor-tail)*Math.Min(.93f,.16f*step);
                reflections[tap]=tail;
                float echoL=reflections[(tap-left)&8191],echoR=reflections[(tap-right)&8191];
                tap=(tap+1)&8191;
                clock+=step;
                tyres+=step*(.58+.007*speed);
                float vroad=Sat(speed/125),rolling=Sat(speed/24)*ground;
                float roadNoise=Sample(road[1],tyres)*(.06f+.17f*vroad)*(1-gravel*.77f);
                if(gravel>.001f)roadNoise+=Sample(road[2],tyres)*gravel*.35f;
                for(int i=0;i<4;i++){
                    var c=corners[i];
                    c.intensity+=(c.demand-c.intensity)*smooth*(c.demand>c.intensity?.72f:.25f);
                    c.rustle+=(c.scuff-c.rustle)*smooth*.6f;
                    c.pitch+=(c.tone-c.pitch)*smooth*.44f;
                    c.braking+=(c.lockup-c.braking)*smooth;
                    c.loose+=(c.dirt-c.loose)*smooth;
                    c.phase+=step*(.05f+c.pitch);
                    if(c.intensity<.001f && c.rustle<.001f)continue;
                    double u=c.phase+12961*i;
                    float dry=1-c.loose;
                    float s=(Sample(air,u)*.071f+Sample(road[13],u*.68)*.025f)*c.rustle*dry;
                    if(c.loose>.002f)s+=Sample(road[26],u)*c.loose*(c.rustle*.13f+c.intensity*.12f);
                    if(c.intensity>.001f && dry>.001f){
                        float slide=Sample(Five?g90[21]:road[i<2?14:16],u);
                        float lockSound=Sample(road[i<2?3:15],u*1.04);
                        s+=(slide+(lockSound-slide)*c.braking)*c.intensity*.153f*dry;
                        s+=Sample(road[27],u*.91)*c.intensity*c.intensity*.043f*dry;
                    }
                    s*=1-.48f*cabin;
                    fx+=s;stereo+=s*((i&1)==0?-.54f:.54f);
                }
                if(scrape>.001f){
                    float grinding=(Wood?Sample(road[26],tyres):Sample(road[4],tyres)+Sample(road[25],tyres*.76f))*.22f*scrape;
                    fx+=grinding;stereo+=grinding*ScrapePan*.64f;
                }
                release*=1-step*.000118f;
                airflow+=(power*opened-airflow)*smooth*.2f;
                float turbo=Sample(Five?g90[23]:hiss,clock)*(.013f*airflow+.032f*release)+Sample(air,clock)*(.047f*release+.012f*brake*rolling);
                float mid=motor+fx+rolling*roadNoise*(1-.36f*cabin)+turbo*(1-.52f*cabin);
                if(activeMotors!=0)MixRemote(ref mid,ref stereo);
                hornGain+=((Five && Horn?1:0)-hornGain)*smooth;
                if(hornGain>.001f){
                    mid+=Sample(g90[20],hornTime)*hornGain*.24f;
                    hornTime+=step;
                    if(hornTime>=g90[20].Length*.77)hornTime=g90[20].Length*.32;
                }else hornTime=0;
                tcGain+=(Tc-tcGain)*smooth;
                if(tcGain>.001f)mid+=Sample(g90[25],clock)*tcGain*.042f;
                float breeze=.009f+.084f*vroad*vroad;
                float night=.023f*(1-.88f*Sat(speed/42));
                passingL+=(PassLeft-passingL)*smooth*.45f;
                passingR+=(PassRight-passingR)*smooth*.45f;
                for(int j=0;j<channels;j++){
                    double offset=clock+j*18971;
                    float sides=Sample(road[0],offset)*night+Sample(Five?g90[22]:wind,offset)*breeze+Sample(hiss,offset+9000)*breeze*.37f;
                    float traffic=j==0?passingL:passingR;
                    if(traffic>.001f)sides+=traffic*(Sample(air,offset*.78)*.24f+Sample(wind,offset*1.52)*.19f);
                    float early=(j==0?echoL:echoR)*(.16f-.075f*cabin);
                    data[k+j]=master*Limit(ui+world*(mid+early+sides*(1-.65f*cabin)+(j==0?-stereo:stereo)));
                }
            }
        }
    }
}
