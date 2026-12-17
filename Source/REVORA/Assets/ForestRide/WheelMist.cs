using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Revora {
    // Three shared, bounded world-space emitters. Integrate particles per
    // second, not per rendered frame, and keep the trail in world coordinates.
    public sealed class WheelMist:MonoBehaviour {
        ParticleSystem spray,mist,smoke;
        Material vapor,drop,wake;
        readonly TrailRenderer[] tracks=new TrailRenderer[4];
        readonly float[] sprayDebt=new float[4],mistDebt=new float[4],smokeDebt=new float[4];
        readonly System.Random random=new System.Random(2719);
        float Range(float a,float b)=>Lerp(a,b,(float)random.NextDouble());
        int quality;
        bool highway;
        public int Drops=>spray.particleCount+mist.particleCount;
        public int Smoke=>smoke.particleCount;
        #if UNITY_EDITOR
        public int TrailPoints=>tracks[0].positionCount+tracks[1].positionCount+tracks[2].positionCount+tracks[3].positionCount;
        #endif
        ParticleSystem Create(string label,int cap,float gravity,float size,bool streaks=false){
            var ps=new GameObject(label){layer=13}.AddComponent<ParticleSystem>();
            ps.transform.SetParent(transform,false);
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.maxParticles=cap;main.gravityModifier=gravity;main.startSpeed=0;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var emission=ps.emission;emission.enabled=false;
            var shape=ps.shape;shape.enabled=false;
            var fade=ps.colorOverLifetime;fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(.54f,0),new GradientAlphaKey(1,.13f),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            var grow=ps.sizeOverLifetime;grow.enabled=true;
            grow.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,size));
            var r=ps.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.sharedMaterial=streaks?drop:vapor;
            if(streaks){r.renderMode=ParticleSystemRenderMode.Stretch;r.lengthScale=1.5f;r.velocityScale=.004f;}
            ps.Play();
            return ps;
        }
        void Awake(){
            vapor=new Material(Resources.Load<Shader>("Ridge/Mist"));
            drop=new Material(vapor);drop.SetFloat("_Spray",1);
            spray=Create("Splash",2100,1.42f,.45f,true);
            mist=Create("Water plume",1240,.17f,3.8f);
            smoke=Create("Tyre smoke",640,-.048f,4.7f);
            wake=new Material(Resources.Load<Shader>("Ridge/Wake"));
            for(int i=0;i<tracks.Length;i++){
                var trail=tracks[i]=new GameObject("Displaced water"){layer=13}.AddComponent<TrailRenderer>();
                trail.transform.SetParent(transform,false);
                trail.sharedMaterial=wake;trail.emitting=false;
                trail.alignment=LineAlignment.TransformZ;
                trail.shadowCastingMode=ShadowCastingMode.Off;trail.receiveShadows=false;
                trail.time=1.45f;trail.minVertexDistance=.34f;
                trail.startWidth=i<2?.31f:.34f;trail.endWidth=.44f;
                trail.startColor=Color.white;trail.endColor=Color.clear;
            }
        }
        public void Clear(){
            spray.Clear();mist.Clear();smoke.Clear();
            foreach(var trail in tracks){trail.emitting=false;trail.Clear();}
            System.Array.Clear(sprayDebt,0,4);System.Array.Clear(mistDebt,0,4);System.Array.Clear(smokeDebt,0,4);
        }
        void Displace(int wheel,Transform car,Vector3 p,bool wet){
            var trail=tracks[wheel];
            if(!wet){trail.emitting=false;return;}
            // Conform to the surface, not the suspension travel of the rim.
            p.y=(highway?Expressway.Height(p.z):ForestPass.Surface(p.x,p.z))+.012f;
            trail.transform.SetPositionAndRotation(p,Quaternion.LookRotation(car.up,car.forward));
            if(!trail.emitting){
                trail.Clear();
                trail.emitting=true;
            }
        }
        void Emit(ParticleSystem ps,Vector3 position,Vector3 velocity,float size,float life,Color color){
            ps.Emit(new ParticleSystem.EmitParams{position=position,velocity=velocity,startColor=color,
                startSize=size,startLifetime=life,rotation=Range(0,360)},1);
        }
        public void Track(M6Drive car,int level){
            if(level==0 && quality!=0)Clear();
            quality=level;highway=car.City;
            if(level==0 || Time.deltaTime<=0)return;
            var t=car.transform;
            var velocity=car.Velocity;
            float dt=Min(.05f,Time.deltaTime),rate=dt*(level==1?.46f:1);
            for(int i=0;i<4;i++){
                var c=car.contact[i];
                if(c.load<=.01f){tracks[i].emitting=false;continue;}
                var p=car.rims[i].position-t.up*(car.wheels[i].radius-.038f);
                var side=t.right*(i%2==0?-1:1);
                float speed=Abs(c.road);
                float wet=Prefs.Weather==0 || highway && Expressway.Tunnel(p.z)?0:1-c.gravel;
                Displace(i,t,p,wet>.6f && speed>1.5f);
                float flow=wet*InverseLerp(2,27,speed)*(.18f+.13f*(Prefs.Weather-1)+.72f*c.water);
                float skid=InverseLerp(2.2f,11,Max(Abs(c.spin),Abs(c.side)*1.45f))*
                    Min(1,c.load*1.6f)*(1-.83f*wet)*(1-c.gravel);
                sprayDebt[i]+=flow*rate*475;
                mistDebt[i]+=flow*rate*109;
                smokeDebt[i]+=skid*rate*88;
                while(sprayDebt[i]>=1){
                    sprayDebt[i]--;
                    var v=velocity*Range(.18f,.61f)+side*Range(.42f,2.4f+flow*2)+Vector3.up*Range(.47f,1.85f+flow*2.35f);
                    Emit(spray,p-velocity*Range(0,dt)+side*Range(-.09f,.14f),v,Range(.01f,.041f),Range(.1f,.32f),new Color(.72f,.81f,.94f,.66f));
                }
                while(mistDebt[i]>=1){
                    mistDebt[i]--;
                    var v=velocity*Range(.03f,.25f)+side*Range(.12f,1.8f)+Vector3.up*Range(.42f,1.45f);
                    Emit(mist,p-velocity*Range(0,dt)+Vector3.up*.085f,v,Range(.31f,.68f),Range(.31f,.79f),new Color(.62f,.72f,.86f,.18f));
                }
                while(smokeDebt[i]>=1){
                    smokeDebt[i]--;
                    var v=velocity*.13f+side*Range(-.3f,1.1f)+Vector3.up*Range(.45f,1.21f);
                    Emit(smoke,p-velocity*Range(0,dt)+Vector3.up*.1f,v,Range(.26f,.58f),Range(.74f,1.7f),new Color(.56f,.58f,.61f,.22f));
                }
            }
        }
        internal void Remote(M6Drive c,int wheel,float slip,Vector3 velocity){
            if(quality==0 || Time.deltaTime<=0)return;
            var t=c.transform;var p=c.rims[wheel].position-t.up*.33f;
            bool wet=Prefs.Weather!=0 && !(highway && Expressway.Tunnel(p.z));
            float scale=Min(Time.deltaTime,.06f)*(quality==1?.5f:1);
            if(wet && wheel==2)Traffic(t,velocity.magnitude,new Vector4(.82f,1.61f,-1.39f,0));
            float water=wet?scale*InverseLerp(2,30,velocity.magnitude)*(.28f+.72f*WetRoad.Water(p))*120:0;
            for(float i=Range(0,1);i<water;i++)
                Emit(spray,p-velocity*Range(0,scale),velocity*.36f+Vector3.up*Range(.6f,2.4f),.032f,.25f,new Color(.72f,.81f,.94f,.6f));
            float skid=InverseLerp(2,11,slip)*scale*(wet?10:64);
            for(float i=Range(0,1);i<skid;i++)
                Emit(smoke,p-velocity*Range(0,scale),velocity*.13f+Vector3.up*.83f,.46f,1.2f,new Color(.56f,.58f,.61f,.22f));
        }
        public void Traffic(Transform t,float speed,Vector4 axles){
            if(quality==0 || Time.deltaTime<=0 || Prefs.Weather==0 || speed<4 || highway && Expressway.Tunnel(t.position.z))return;
            float flow=InverseLerp(3,25,speed)*(.23f+WetRoad.Water(t.position)*.77f);
            float amount=flow*Min(Time.deltaTime,.06f)*(quality==1?28:70);
            for(float i=Range(0,1);i<amount;i++){
                float sign=random.Next(2)==0?-1:1;
                var p=t.TransformPoint(sign*axles.x,.12f,axles.z);
                var v=t.forward*speed*.16f+t.right*sign*Range(0,1.1f)+Vector3.up*Range(.4f,1.1f);
                Emit(mist,p,v,Range(.3f,.6f),Range(.36f,.61f),new Color(.62f,.72f,.84f,.154f));
            }
        }
        public void Shift(Vector3 delta){
            Rainfall.Translate(spray,delta);Rainfall.Translate(mist,delta);Rainfall.Translate(smoke,delta);
            foreach(var trail in tracks){
                trail.transform.position+=delta;
                for(int j=0;j<trail.positionCount;j++)trail.SetPosition(j,trail.GetPosition(j)+delta);
            }
        }
        void OnDestroy(){Destroy(vapor);Destroy(drop);Destroy(wake);}
    }
}
