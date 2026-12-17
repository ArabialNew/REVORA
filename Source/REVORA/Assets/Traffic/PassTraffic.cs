using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Revora {
    public sealed partial class PassTraffic : MonoBehaviour {
        static readonly string[] Names={"audi_a4","cadillac_escalade","dodge_challenger_srt","alfa_159","toyota_camry","toyota_rav4","volvo_v70"};
        static readonly string[] Levels={"Выкл.","Редкий","Средний","Плотный"};
        // Curb mass plus a driver and typical fixed equipment. Occupants and
        // luggage vary per spawn, never during an impact.
        static readonly float[] Mass={1700,2800,2010,1680,1710,1810,1870};
        static readonly int[] Payload={185,300,150,180,185,225,230};
        // Half-track, front hub, rear hub and rolling radius from each source model.
        static readonly Vector4[] Axles={
            new(.765f,1.48f,-1.33f,.327f),new(.821f,1.57f,-1.38f,.41f),new(.802f,1.54f,-1.41f,.368f),
            new(.784f,1.31f,-1.37f,.342f),new(.782f,1.44f,-1.33f,.335f),new(.772f,1.34f,-1.16f,.357f),new(.772f,1.41f,-1.39f,.349f)};
        static readonly Vector3[] Head={new(.67f,.63f,2.13f),new(.73f,.95f,2.37f),new(.76f,.74f,2.25f),new(.64f,.60f,2.10f),new(.59f,.70f,2.1f),new(.58f,.82f,1.8f),new(.65f,.69f,2.1f)};
        static readonly Vector3[] Tail={new(.56f,.85f,-2.23f),new(.83f,1.07f,-2.4f),new(.76f,.88f,-2.2f),new(.53f,.88f,-2.19f),new(.62f,.83f,-2.29f),new(.72f,1.09f,-1.78f),new(.76f,.95f,-2.19f)};
        static readonly Color[] Paint={new(.76f,.81f,.86f),new(.12f,.18f,.24f),new(.72f,.08f,.035f),new(.26f,.39f,.53f),new(.87f,.82f,.7f),new(.31f,.35f,.38f),new(.93f,.94f,.95f)};
        class Model {
            public Vector3 size;
            public Mesh[] lod=new Mesh[3];
            public Material material;
            public Model(string key){
                var asset=Resources.Load<TextAsset>("Flow/"+key);
                using var r=new BinaryReader(new MemoryStream(asset.bytes));
                size=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                for(int l=0;l<3;l++){
                    int nv=r.ReadInt32(),ni=r.ReadInt32();
                    var m=lod[l]=new Mesh{name=key+l};
                    m.SetVertexBufferParams(nv,new VertexAttributeDescriptor(VertexAttribute.Position),
                        new VertexAttributeDescriptor(VertexAttribute.Normal),
                        new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2),
                        new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4));
                    var vertices=r.ReadBytes(nv*48);
                    m.SetVertexBufferData(vertices,0,0,vertices.Length);
                    m.SetIndexBufferParams(ni,IndexFormat.UInt16);
                    var indices=r.ReadBytes(ni*2);
                    m.SetIndexBufferData(indices,0,0,indices.Length);
                    m.subMeshCount=1;
                    m.SetSubMesh(0,new SubMeshDescriptor(0,ni));
                    m.bounds=new Bounds(Vector3.up*size.y*.5f,size+Vector3.one*.12f);
                    m.UploadMeshData(true);
                }
                material=new Material(Resources.Load<Shader>("Flow/Traffic"));
                var atlas=Resources.Load<Texture2D>("Flow/"+key);
                atlas.filterMode=FilterMode.Trilinear;atlas.anisoLevel=4;
                material.SetTexture("_MainTex",atlas);
                Resources.UnloadAsset(asset);
            }
        }
        sealed class Vehicle {
            public Rigidbody body;
            public MeshFilter filter;
            public MeshRenderer renderer;
            public TrafficImpact impact;
            public Model model;
            public MaterialPropertyBlock block=new();
            public Vector3 position,velocity;
            public int dir,index,lane,target,slot,serial,stamp,signal;
            public float seen;
            public Vector3 goalPosition,goalVelocity;
            public Quaternion goalRotation;
            public bool brake,blocked,emergency;
            public float speed,angle,pace,style,wait,change,goal,planAt,accel;
        }
        internal const int Capacity=80;
        readonly Vehicle[] pool=new Vehicle[Capacity*8];
        readonly Model[] models=new Model[Names.Length];
        System.Random random;
        const float BayEdge=433,BayRange=365;
        float Range(float min,float max)=>Lerp(min,max,(float)random.NextDouble());
        ContactShadows shadows;
        M6Drive player;
        int density;
        public int Count {get;private set;}
        public string Label=>Levels[density];
        public int Impacts {get;private set;}
        public void Setup(M6Drive drive,bool bayside){
            player=drive;
            random=Application.isBatchMode || M6View.Benchmark?new System.Random(8125):new System.Random();
            shadows=new ContactShadows(transform);
            Set(Prefs.Get("Traffic",bayside?3:1,3));
        }
        public void Change(int step){
            Set((density+(step<0?3:1))%4);Prefs.Put("Traffic",density);
        }
        public void Set(int level){
            density=Clamp(level,0,3);ResetFlow();
        }
        Vehicle Ensure(int i,bool replica){
                if(pool[i]==null){
                    int slot=slots[i],model=slot%Names.Length;
                    var go=new GameObject(Names[model]){layer=12};
                    go.transform.SetParent(transform,false);
                    var v=pool[i]=new Vehicle{index=model,slot=slot,body=go.AddComponent<Rigidbody>(),filter=go.AddComponent<MeshFilter>(),
                        renderer=go.AddComponent<MeshRenderer>(),impact=go.AddComponent<TrafficImpact>()};
                    v.model=models[model]??=new Model(Names[model]);
                    v.renderer.sharedMaterial=v.model.material;v.renderer.shadowCastingMode=ShadowCastingMode.Off;
                    var size=v.model.size;
                    var box=go.AddComponent<BoxCollider>();
                    box.center=Vector3.up*(size.y*.41f+.16f);box.size=new Vector3(Min(1.95f,size.x*.92f),size.y*.82f,size.z*.96f);
                    v.body.centerOfMass=Vector3.up*size.y*.33f;
                    v.body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                    v.body.interpolation=RigidbodyInterpolation.Interpolate;
                    v.block.SetColor("_Paint",Paint[(slot*3+slot/7)%Paint.Length].linear);
                }
            var result=pool[i];
            result.body.isKinematic=replica;
            result.body.detectCollisions=!replica;
            result.body.gameObject.SetActive(true);
            return result;
        }
        int Goal=>player.City?(density switch{1=>32,2=>56,3=>Capacity,_=>0}):(density switch{1=>6,2=>10,3=>16,_=>0});
        public void ResetFlow(float? resetZ=null){
            bool highway=player.City;
            Shader.SetGlobalFloat("_TrafficRange",highway?BayRange:104);
            if(Room!=null && !Room.Host){EndRoom();return;}
            int count=Goal;
            for(int i=count;i<Count;i++)pool[i].body.gameObject.SetActive(false);
            Count=count;
            var p=player.transform.position;
            float start=resetZ??p.z;
            float offset=highway?p.x-Expressway.Center(p.z):0;
            int direction=offset>0?-1:1;
            int reserved=Expressway.NearestLane(offset);
            float front=0,back=0,oppose=0;
            int forwardCount=Count*3/4;
            float spacing=2*(BayEdge-14)/Max(1,forwardCount);
            for(int i=0;i<Count;i++){
                var car=Ensure(i,false);
                car.body.gameObject.SetActive(true);
                car.dir=highway?(i%4==3?-direction:direction):(i%2==0?1:-1);
                int lane=0;
                float dz;
                if(highway){
                    // Stagger the whole carriageway, not each lane separately.
                    // Only reserve the BMW's own lane, with extra braking room behind.
                    if(car.dir!=direction){
                        dz=-415+(oppose++ + Range(.19f,.81f))*830/(Count-forwardCount);
                    }else{
                        bool ahead=front<=back;
                        float slot=ahead?front++:back++;
                        dz=direction*(ahead?1:-1)*spacing*(slot+Range(.66f,1.1f));
                    }
                    bool protect=car.dir==direction && dz*direction> -76 && dz*direction<46;
                    PickLane(car,start+dz,i,protect?reserved:-1,out lane);
                }else{
                    // The pass has one lane each way. Use the full approach
                    // and departure range; leave room for a stopped M5.
                    int slot=i/2,each=Count/2;
                    if(car.dir<0)dz=-122+(slot+Range(.19f,.81f))*244/each;
                    else{
                        bool ahead=slot%2==0;
                        int slots=ahead?(each+1)/2:each/2;
                        float t=(slot/2)/(float)Max(1,slots-1);
                        dz=(ahead?1:-1)*(Lerp(ahead?34:42,117,t)+Range(-3.5f,3.5f));
                    }
                }
                Spawn(car,start+dz,lane);
            }
        }
        float PickLane(Vehicle v,float z,int available,int reserved,out int best){
            float bestScore=float.NegativeInfinity;best=-1;
            for(int lane=0;lane<Expressway.Lanes;lane++){
                if(lane==reserved)continue;
                float same=68,beside=16;
                int occupied=0;
                for(int j=0;j<available;j++){
                    var other=pool[j];
                    if(other==v || other.dir!=v.dir)continue;
                    float gap=Abs(other.position.z-z);
                    if(gap>=68)continue;
                    if(other.lane==lane || other.target==lane)same=Min(same,gap);
                    else{
                        beside=Min(beside,gap);
                        if(gap<10)occupied|=1<<other.target;
                    }
                }
                // Reserve both lanes during a merge. Prefer a stagger over
                // filling the last opening beside an existing pair of cars.
                if(same<20 || (occupied & (occupied-1))!=0)continue;
                float score=Min(50,same)+beside*1.35f+Range(0,16)-Max(0,30-same)*2;
                if(score>bestScore){bestScore=score;best=lane;}
            }
            return bestScore;
        }
        bool RecycleBay(Vehicle v,float z,float side){
            // Search the hidden strip beyond the fade, rather than waiting
            // for a 77 m opening in a stream with ~42 m lane spacing.
            float best=float.NegativeInfinity,dest=0;
            int lane=-1;
            float start=BayRange+4+Range(0,6);
            for(float d=start;d<BayEdge-5;d+=8){
                float pos=z+side*d;
                float score=PickLane(v,pos,Count,-1,out int candidate);
                if(score>best){best=score;lane=candidate;dest=pos;}
            }
            if(lane<0)return false;
            Spawn(v,dest,lane);
            return true;
        }
        Vector3 Road(float z,int dir,float lane){
            if(player.City)return Expressway.Point(z,Expressway.Lane(dir,lane),.012f);
            float x=ForestPass.Center(z)+dir*1.72f;
            return new Vector3(x,ForestPass.Surface(x,z)+.012f,z);
        }
        void Spawn(Vehicle v,float z,int lane){
            v.serial++;
            v.style=Range(.06f,.94f);
            v.body.mass=Mass[v.index]+random.Next(Payload[v.index]+1);
            v.body.ResetInertiaTensor();
            v.lane=v.target=lane;v.change=0;v.wait=1+v.style*5;
            v.impact.Release=0;v.impact.Hit=v.blocked=v.emergency=false;v.accel=0;
            v.pace=player.City?17.4f+v.style*7.6f:13+v.style*4;
            v.goal=v.speed=v.pace+lane*2.35f;
            v.planAt=Time.time+.10f*v.style;
            var face=Quaternion.LookRotation(Road(z+v.dir,v.dir,lane)-Road(z-v.dir,v.dir,lane));
            v.body.interpolation=RigidbodyInterpolation.None;
            v.position=v.body.position=Road(z,v.dir,lane);v.body.rotation=face;
            v.velocity=v.body.linearVelocity=face*Vector3.forward*v.speed;v.body.angularVelocity=Vector3.zero;
            v.body.interpolation=RigidbodyInterpolation.Interpolate;
            Draw(v,Abs(z-player.transform.position.z),false,0);
        }
        public void Shift(Vector3 delta){
            for(int i=0;i<Count;i++){
                var b=pool[i].body;
                pool[i].goalPosition+=delta;pool[i].position+=delta;
                b.interpolation=RigidbodyInterpolation.None;b.position+=delta;b.interpolation=RigidbodyInterpolation.Interpolate;
            }
        }
        void Draw(Vehicle v,float distance,bool braking,int signal){
            v.signal=signal;
            var mesh=v.model.lod[distance<28?0:distance<56?1:2];
            if(v.filter.sharedMesh!=mesh)v.filter.sharedMesh=mesh;
            v.block.SetFloat("_Wheel",v.angle);
            var velocity=v.body.isKinematic?v.goalVelocity:v.body.linearVelocity;
            v.block.SetVector("_FlowVelocity",new Vector4(velocity.x,velocity.y,velocity.z,v.speed/Axles[v.index].w));
            v.brake=braking;
            v.block.SetFloat("_Braking",braking?1:0);
            v.block.SetFloat("_Signal",signal);
            v.renderer.SetPropertyBlock(v.block);
            v.renderer.enabled=distance<(player.City?BayRange+10:119);
        }
        bool Free(Vehicle car,int lane,float z,float rear,float front,bool predict=false){
            for(int j=-1-friends;j<Count;j++){
                var other=j<0?null:pool[j];
                if(other==car || other!=null && other.dir!=car.dir)continue;
                var p=j< -1?friendAt[-2-j]:other==null?player.transform.position:other.position;
                float gap=(p.z-z)*car.dir;
                float future=gap;
                if(predict){
                    float approach=(j< -1?friendSpeed[-2-j].z:other==null?player.Velocity.z:other.velocity.z)*car.dir-car.speed;
                    future+=approach*(other==null?3.9f:3.1f);
                }
                if(gap< -rear && future< -rear || gap>front && future>front)continue;
                if(other!=null && (lane==other.lane || lane==other.target))return false;
                float x=Road(p.z,car.dir,lane).x-p.x;
                if(Abs(x)<2.9f)return false;
                if(predict && other==null){
                    var motion=j< -1?friendSpeed[-2-j]:player.Velocity;
                    float relative=motion.x-motion.z*Slope(p.z);
                    if(Abs(x-Clamp(relative*.65f,-3.6f,3.6f))<2.6f)return false;
                }
            }
            return true;
        }
        float Slope(float z)=>player.City?(Expressway.Center(z+1)-Expressway.Center(z-1))*.5f:Tan(ForestPass.Heading(z));
        void Plan(Vehicle car,int index,Vector3 at,Vector3 playerPos,bool highway){
            float cruise=car.pace+car.target*2.35f+Sin(Time.time*.28f+index)*1.5f;
            car.goal=cruise;car.emergency=false;
            float headway=highway?Lerp(1.24f,.94f,car.style):Lerp(1.43f,1.03f,car.style);
            float space=6.8f+Max(0,car.speed)*(headway+Prefs.Weather*.075f);
            int alongside=0;
            float passingSpeed=0;
            for(int j=-1-friends;j<Count;j++){
                if(index==j)continue;
                var other=j<0?null:pool[j];
                if(highway && other!=null && other.dir!=car.dir)continue;
                var q=j< -1?friendAt[-2-j]:other==null?playerPos:other.position;
                float gap=(q.z-at.z)*car.dir;
                // The outside driver yields a few km/h if all lanes would
                // stay abreast. Never accelerate a car towards its leader.
                if(highway && car.lane==0 && car.target==0 && other!=null && other.lane!=0 &&
                   other.target==other.lane && Abs(gap)<15){
                    float speed=other.velocity.z*car.dir;
                    if(Abs(gap+(speed-car.speed)*1.6f)<11){
                        alongside|=1<<other.lane;
                        passingSpeed=Max(passingSpeed,speed);
                    }
                }
                if(gap<0 || gap>(highway?154:96))continue;
                float center=highway?Expressway.Center(q.z):ForestPass.Center(q.z);
                float laneX=highway?Expressway.Lane(car.dir,car.target):car.dir*1.72f;
                var velocity=j< -1?friendSpeed[-2-j]:other==null?player.Velocity:other.velocity;
                float x=q.x-center-laneX;
                bool entering=highway && other!=null && other.dir==car.dir && other.target==car.target && other.change>.34f;
                if(highway && other==null && Abs(x)<6.5f){
                    float drift=velocity.x-Slope(q.z)*velocity.z;
                    entering=Abs(x+Clamp(drift*.58f,-3.75f,3.75f))<2.24f;
                }
                if(!entering && Abs(x)>2.26f && (car.target==car.lane || car.change>2.27f ||
                    Abs(q.x-center-Expressway.Lane(car.dir,car.lane))>2.26f))continue;
                float ahead=Max(0,velocity.z*car.dir);
                float closing=Max(0,car.speed-ahead);
                float clearance=other==null?Lerp(11.9f,6.65f,InverseLerp(0,9,ahead)):6.45f;
                float room=Max(0,gap-clearance);
                float safe=Sqrt(ahead*ahead+Max(0,room-closing*.48f)*(8.4f+car.style-Prefs.Weather*.72f));
                float follow=Max(0,ahead+(gap-space)*.44f);
                car.goal=Min(car.goal,Min(safe,Min(follow,room*1.28f)));
                if(closing>1.5f && (closing*1.13f>room || closing*closing>room*12))car.emergency=true;
            }
            car.blocked=car.goal<cruise-2.6f;
            if(alongside==(1<<Expressway.Lanes)-2)car.goal=Min(car.goal,Max(14,passingSpeed-3.3f));
        }
        void FixedUpdate(){
            if(Room!=null){
                if(!Room.Driving)return;
                if(!Room.Host){ReplicaStep();return;}
                Balance();
            }
            var p=player.transform.position;
            float dt=Time.fixedDeltaTime;
            bool highway=player.City;
            float edge=highway?BayEdge:127;
            // Read each physics pose once per tick, including after a rebase.
            for(int i=0;i<Count;i++){
                var v=pool[i];v.position=v.body.position;v.velocity=v.body.linearVelocity;
            }
            for(int i=0;i<Count;i++){
                var v=pool[i];var b=v.body;var at=v.position;
                float dz=at.z-p.z,dist=Abs(dz);
                if(dist>edge && Room==null){
                    if(highway){
                        if(!RecycleBay(v,p.z,-Sign(dz)))v.renderer.enabled=false;
                    }else{
                        float dest=p.z-Sign(dz)*(edge-Range(4,10));
                        if(Free(v,0,dest,14,19))Spawn(v,dest,0);
                        else v.renderer.enabled=false;
                    }
                    continue;
                }
                var vel=v.velocity;
                v.speed=Vector3.Dot(vel,b.rotation*Vector3.forward);
                if(v.impact.Hit){Impacts++;v.impact.Hit=false;}
                float calm=v.impact.Release==0?1:Clamp01((Time.time-v.impact.Release)*.65f);
                // Thin out distant perception, keeping the same rigidbody and
                // continuous physical contact as the player comes into range.
                if((Room!=null?Nearest(at.z):dist)<85 || Time.time>=v.planAt){
                    Plan(v,i,at,p,highway);
                    v.planAt=Time.time+(dist>175?.14f:.08f);
                }
                v.wait-=dt;
                if(highway && v.lane==v.target && v.wait<=0 && calm>=1 && !v.emergency && (v.speed>4 || v.blocked)){
                    int next=v.lane+(v.blocked && v.lane<Expressway.Lanes-1?1:-1);
                    if(v.blocked && next>v.lane && v.lane>0 && !Free(v,next,at.z,17,25,true))next=v.lane-1;
                    if((v.blocked || v.lane>0 && v.style<.58f) && next>=0 && Free(v,next,at.z,17,25,true)){
                        v.target=next;v.change=0;
                    }
                    v.wait=v.blocked && v.target==v.lane?.65f:3+6*v.style;
                }
                int signal=v.target-v.lane;
                if(signal!=0){
                    v.change+=dt*calm;
                    if(v.change<1.15f && !Free(v,v.target,at.z,14,20,true)){v.target=v.lane;signal=0;}
                    if(v.change>=3.55f){v.lane=v.target;v.change=0;}
                }
                float laneNow=SmoothStep(v.lane,v.target,(v.change-.55f)/3);
                float look=Clamp(Abs(v.speed)*.34f,3,12);
                float laneNext=SmoothStep(v.lane,v.target,(v.change-.21f)/3);
                var point=Road(at.z,v.dir,laneNow);
                var aim=Road(at.z+look*v.dir,v.dir,laneNext);
                var forward=b.rotation*Vector3.forward;var side=b.rotation*Vector3.right;
                float heading=Vector3.SignedAngle(Vector3.ProjectOnPlane(forward,Vector3.up),Vector3.ProjectOnPlane(aim-at,Vector3.up),Vector3.up)*Deg2Rad;
                float steer=Clamp(heading*3.1f,-.79f,.79f);
                float demand=v.emergency?-10.7f:Clamp((v.goal-v.speed)*1.75f,-8.7f,1.8f+v.style*1.7f);
                v.accel=MoveTowards(v.accel,demand,dt*(v.emergency?88:demand<-5?43:13));
                // Suspension and tyre forces, never overwrite a collision's impulse with a path pose.
                float up=DotUp(b.rotation);
                bool onRoad=up>.52f && at.y<point.y+.31f;
                if(onRoad){
                    var axis=(aim-point).normalized;
                    var roadUp=Vector3.ProjectOnPlane(Vector3.up,axis).normalized;
                    float vertical=9.81f+(point.y-at.y)*188-Vector3.Dot(vel,roadUp)*23;
                    b.AddForce(Vector3.up*Clamp(vertical,0,50),ForceMode.Acceleration);
                    var spin=b.angularVelocity;
                    var tilt=Vector3.Cross(b.rotation*Vector3.up,roadUp);
                    b.AddTorque(tilt*97-Vector3.ProjectOnPlane(spin,Vector3.up)*14+Vector3.up*Clamp((steer*calm-spin.y)*(calm*7+1),-5,5),ForceMode.Acceleration);
                    var grip=Clamp(-Vector3.Dot(vel,side)*6,-8,8);
                    b.AddForce((side*grip+forward*(v.accel*calm-Clamp(v.speed,-3,3)*(1-calm)))*(1-.05f*Prefs.Weather),ForceMode.Acceleration);
                }
                v.angle=Repeat(v.angle+v.speed*dt/Axles[v.index].w,PI*2);
                Draw(v,dist,v.accel<-.75f || calm<1 || v.goal<.5f,signal);
            }
        }
        static float DotUp(Quaternion rotation)=>(rotation*Vector3.up).y;
        public void Effects(PassGlows lights,Camera eye,RideMix mix,WheelMist mist){
            float left=0,right=0;int slot=11;
            shadows.Begin(player);
            if(Room!=null)foreach(var d in Room.drivers)if(d?.car && d.car!=player && d.visible && d.placed){
                var c=d.car;var t=c.transform;var lamps=c.lamps;
                int front=lamps.lowBeam?c.HighBeam?2:1:0;
                int tail=lamps.brake?2:lamps.runningLights || lamps.lowBeam?1:0;
                shadows.Add(t,new Vector3(1.97f,1.51f,5.1f),new Vector4(.825f,1.613f,-1.393f,.38f),4+front*4+tail);
                var delta=eye.transform.position-t.position;
                if(delta.sqrMagnitude>10000)continue;
                float dot=Vector3.Dot(t.forward,delta.normalized);
                var color=dot>0?new Color(.72f,.89f,1)*front:new Color(1,.018f,.004f)*tail*.47f;
                color*=Abs(dot)*InverseLerp(100,50,delta.magnitude);
                for(int s=-1;s<=1;s+=2)lights.Set(slot++,t.TransformPoint(s*.675f,dot>0?.706f:.872f,dot>0?2.23f:-2.40f),color,dot>0?.7f:.49f);
            }
            for(int i=0;i<Count;i++){
                var v=pool[i];if(!v.renderer.enabled)continue;
                var t=v.body.transform;var pos=t.position;
                var local=player.transform.InverseTransformPoint(pos);
                shadows.Add(t,v.model.size,Axles[v.index],v.brake?2:1);
                if(local.sqrMagnitude<48*48)mist.Traffic(t,v.speed,Axles[v.index]);
                if(local.sqrMagnitude>10000)continue;
                var delta=eye.transform.position-pos;
                float dot=Vector3.Dot(t.forward,delta.normalized);
                bool front=dot>0;
                var lamp=front?Head[v.index]:Tail[v.index];
                var c=front?new Color(2.6f,3.15f,4.2f):new Color(v.brake?2.8f:1.2f,.017f,.004f);
                c*=SmoothStep(0,1,Abs(dot))*InverseLerp(2.6f,6,delta.magnitude)*InverseLerp(100,58,delta.magnitude);
                if(slot+2>PassGlows.Count)continue;
                lights.Set(slot++,t.TransformPoint(lamp),c,front?.80f:.55f);
                lamp.x*=-1;lights.Set(slot++,t.TransformPoint(lamp),c,front?.80f:.55f);
                float rush=Clamp01((v.speed+(player.Velocity-v.body.linearVelocity).magnitude)/54)*24/(24+local.sqrMagnitude);
                float pan=Clamp01(.5f+local.x*.16f);
                left+=rush*(1-pan);right+=rush*pan;
            }
            shadows.Upload();
            lights.ClearAfter(slot);mix.PassLeft=Min(1,left);mix.PassRight=Min(1,right);
        }
        void OnDestroy(){
            shadows?.Close();
            foreach(var m in models)if(m!=null){
                foreach(var mesh in m.lod)Destroy(mesh);
                Destroy(m.material);
            }
        }
    }
}
