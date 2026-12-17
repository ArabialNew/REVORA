using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Revora {
    internal sealed partial class RoadRoom {
        readonly RoomRoad road=new();
        int sequence,lastFrame,flowTick;
        float sendCars,sendTraffic;
        internal int Offset=>car.City?car.City.Offset:0;
        Vector3 Global(Vector3 p){p.z+=Offset;return p;}
        Vector3 Local(Vector3 p){p.z-=Offset;return p;}
        struct Adjustment {public Vector3 shift,velocity;public float yaw;}
        struct Prediction {
            public int number;
            public Vector3 p,v,forward,up;
            public Adjustment applied;
        }
        readonly Prediction[] history=new Prediction[128];
        Adjustment accumulated,pending;
        int lastAck;
        float correctionAt;
        internal int Frames=>lastFrame;
        internal float Error=>pending.shift.magnitude;
        void ResetPrediction(){
            accumulated=pending=default;lastAck=sequence;
            Array.Clear(history,0,history.Length);
        }

        void CreateCar(RoomDriver d){
            if(d.id==local){d.car=car;return;}
            var other=UnityEngine.Object.Instantiate(car.Blueprint,car.Blueprint.transform.parent,false);
            other.name="G90 • "+d.name;other.Source=car;other.Remote=d;other.Room=this;other.City=car.City;
            d.car=other;
            other.transform.SetParent(null,false);
            other.Replica(!Host);d.spec.Apply(other,cap);
            d.renderers=other.GetComponentsInChildren<Renderer>(true);
            if(Host && !hits){
                foreach(var member in drivers)if(member?.car && member!=d)
                    foreach(var a in member.car.GetComponentsInChildren<Collider>())
                        foreach(var b in other.GetComponentsInChildren<Collider>())Physics.IgnoreCollision(a,b);
            }
        }
        void SpawnDriver(RoomDriver d,RoomDriver near){
            if(!d.car)CreateCar(d);
            if(near==null){
                if(d.id==0){Place(d,Global(car.Body.position),car.Body.rotation);return;}
                // Reserve the starting grid before releasing the traffic.
                // Never remove a vehicle to satisfy a mid-drive warp.
                float z=car.Body.position.z+(map==1?-9*((d.id+1)/2):9*d.id);
                var p=map==1?Expressway.Point(z,Expressway.Lane(1,d.id%2==1?0:2),.065f):
                    new Vector3(ForestPass.Center(z)+1.72f,0,z);
                if(map==0)p.y=ForestPass.Surface(p.x,z)+.06f;
                view.Traffic.SafeAt(p,1,true);
                Place(d,Global(p),Direction(z,1));return;
            }
            if(!Move(d,near.id,true))Kick(d.id);
        }
        Quaternion Direction(float z,int dir)=>map==1?Expressway.Facing(z,dir):
            Quaternion.LookRotation(new Vector3(Tan(ForestPass.Heading(z)),(ForestPass.Rise(z+1)-ForestPass.Rise(z-1))*.5f,1)*dir);
        bool Move(RoomDriver d,int id,bool initial=false){
            var other=drivers[id];if(other==null || !other.placed || !other.car)return false;
            var p=other.car.Body.position;
            float x=p.x-(map==1?Expressway.Center(p.z):ForestPass.Center(p.z));
            int dir=map==1?(x>0?-1:1):(x<0?-1:1);
            if(id==d.id && map==0 && (p.z<0 || p.z>ForestPass.Length))p.z=15;
            for(int j=0;j<(map==1?306:90);j++){
                int row=map==1?j/3:j;
                float dz=(row%2==0?-1:1)*(row/2+1)*9;
                if(j==0 && id==d.id)dz=0;
                float z=p.z+dz*dir;
                if(map==0 && (z<6 || z>ForestPass.Length-6))continue;
                var point=map==1?Expressway.Point(z,Expressway.Lane(dir,(j+1)%3),.065f):
                    new Vector3(ForestPass.Center(z)+1.72f*dir,0,z);
                if(map==0)point.y=ForestPass.Surface(point.x,z)+.06f;
                if(!view.Traffic.SafeAt(point,dir))continue;
                bool free=true;
                foreach(var member in drivers)if(member!=null && member!=d && member.placed){
                    var a=member.car.Body.position-point;
                    if(a.sqrMagnitude<49 || (a+member.car.Body.linearVelocity*.45f).sqrMagnitude<49){free=false;break;}
                }
                if(!free)continue;
                Place(d,Global(point),Direction(z,dir));return true;
            }
            if(!initial)Notify("Рядом нет свободного места для перемещения.");
            return false;
        }
        void Place(RoomDriver d,Vector3 p,Quaternion q){
            d.warp++;d.moveAt=Now+1.5f;d.control=default;d.received=0;d.appliedInput=0;
            var w=Out.Begin(Message.Warp);w.Write(round);w.Write((byte)d.id);w.Write(d.warp);
            PoseFrame.Put(w,p);PoseFrame.Put(w,q);Broadcast();
            ApplyWarp(d,p,q);
        }
        void ReadWarp(BinaryReader r){
            var d=drivers[Packet.Index(r,8)];int serial=r.ReadInt32();
            if(d==null || serial<=d.warp)return;
            var p=PoseFrame.Get(r,10000000);var q=PoseFrame.Rotation(r);
            d.warp=serial;
            if(!d.car)CreateCar(d);
            ApplyWarp(d,p,q);
        }
        void ApplyWarp(RoomDriver d,Vector3 world,Quaternion q){
            var p=Local(world);
            if(d.id==local){
                if(car.City){
                    if(Abs(car.Body.position.z-p.z)>300){
                        int before=Offset;p=world;car.City.Relocate(ref p);
                        var delta=Vector3.forward*(before-Offset);
                        view.Traffic.Shift(delta);Shift(delta);
                    }
                    car.City.Safe=p;car.City.Heading=q;
                }else view.pass.Follow(p.z);
                view.SnapRoom(q);ResetPrediction();
            }
            d.car.Settle(p,q);d.world=world;d.placed=true;d.lastPose=0;
            if(Host)road.Update(drivers,car);
            Physics.SyncTransforms();
        }
        internal void Shift(Vector3 delta){
            foreach(var d in drivers)if(d?.car && d.id!=local){
                var b=d.car.Body;var mode=b.interpolation;b.interpolation=RigidbodyInterpolation.None;
                b.position+=delta;b.interpolation=mode;
            }
            road.Clear();
        }
        internal void Recover(M6Drive sender){
            if(!Driving)return;
            if(Host){
                var d=sender.Remote??drivers[0];
                if(d.moveAt<=Now)Move(d,d.id);
            }else if(sender==car && drivers[local].moveAt<=Now){
                drivers[local].moveAt=Now+1;Out.Begin(Message.Reset);link.Send(link.Server);
            }
        }
        internal void Teleport(int to){
            if(!Driving || to==local || drivers[to]==null)return;
            if(!Host && !allowWarp){Notify("Хост не разрешил телепортацию.");return;}
            if(drivers[local].moveAt>Now){Notify("Подождите перед следующим перемещением.");return;}
            if(Host){if(!Move(drivers[0],to))return;}
            else{Out.Begin(Message.Teleport).Write((byte)to);link.Send(link.Server);}
            Open(Page.None);
        }
        internal void DriveRemote(RoomDriver d){
            var c=d.car;var u=d.control;
            if(!d.placed || Now-d.received>.45f || d.received==0){c.SoundHorn=c.Launch=false;c.Drive(0,0,true);return;}
            c.Signals(u.flags,false);
            if(c.Manual && u.gear>0 && c.Gear>0 && c.Gear!=u.gear)c.Paddle(Math.Sign(u.gear-c.Gear));
            c.Launch=u.launch && c.Running && !c.RearDrive && c.Gear==1 && Abs(c.Speed)<1;
            c.Drive(c.Launch?0:u.gas,u.turn,u.hand);
            d.appliedInput=d.lastInput;
        }
        // Acknowledge a simulated step, not the last packet that happened to
        // arrive before Update. Only compare matching, post-physics poses.
        void AcceptPose(RoomDriver d,int ack,PoseFrame f){
            if(!d.placed || ack<=lastAck || ack>sequence)return;
            var sent=history[ack%history.Length];
            if(sent.number!=ack)return;
            lastAck=ack;
            var delta=f.p-sent.p;
            var forward=f.q*Vector3.forward;forward.y=0;
            // Delayed snapshots include the error that earlier packets already
            // corrected. Remove that contribution before feeding it back.
            delta.y=0;
            pending.shift=delta-(accumulated.shift-sent.applied.shift);
            pending.velocity=f.v-sent.v-(accumulated.velocity-sent.applied.velocity);
            pending.velocity.y=0;
            pending.yaw=DeltaAngle(accumulated.yaw-sent.applied.yaw,
                Vector3.SignedAngle(sent.forward,forward,Vector3.up));
            car.SyncCharge(f.charge);
            correctionAt=Now;
            bool impact=(f.flags&8192)!=0 && pending.velocity.sqrMagnitude>36;
            if(impact || pending.shift.sqrMagnitude>144 || Abs(pending.yaw)>90 ||
               Abs(f.p.y-sent.p.y)>2.5f || Vector3.Dot(sent.up,f.q*Vector3.up)<0){
                // Large discontinuity (crash, connection loss): rebase once,
                // invalidate every pre-reset sample and match the wheel speeds.
                var p=f.p;
                if(impact && car.City && Abs(p.y-Expressway.Height(Local(p).z))<.2f){
                    // Traffic contacts are resolved only on the host. Advance
                    // along the post-impact path, never the pre-impact velocity.
                    float lead=Min(.16f,(sequence-ack)*Time.fixedDeltaTime);
                    var target=p+new Vector3(f.v.x,0,f.v.z)*lead;
                    float z=Local(target).z;
                    float side=Sign(p.x-Expressway.Center(Local(p).z));
                    target.x=Expressway.Center(z)+side*Clamp((target.x-Expressway.Center(z))*side,1.8f,14.4f);
                    target.y+=Expressway.Height(z)-Expressway.Height(Local(p).z);
                    p=target;
                }
                ApplyWarp(d,p,f.q);car.RestoreMotion(f);
                if(RoomTest.Enabled)Debug.Log($"ROOM REBASE impact={impact} speed={car.Kmh:F1}");
            }
        }
        void Reconcile(float dt){
            if(lastAck==0 || Now-correctionAt>.2f)return;
            var b=car.Body;
            // Suspension owns vertical motion, pitch, roll and angular rates.
            // Translate along the road without injecting spring compression.
            float blend=1-Exp(-dt*5);
            var shift=Vector3.ClampMagnitude(pending.shift*blend,dt*4);
            var dv=Vector3.ClampMagnitude(pending.velocity*blend,dt*9);
            float yaw=Clamp(pending.yaw*blend,-dt*14,dt*14);
            if(shift.sqrMagnitude>.00000025f){
                var p=b.position;
                var next=p+shift;
                float rise=car.City?Expressway.Height(next.z)-Expressway.Height(p.z):
                    ForestPass.Surface(next.x,next.z)-ForestPass.Surface(p.x,p.z);
                next.y+=Clamp(rise,-.012f,.012f);
                b.position=next;
                accumulated.shift+=shift;pending.shift-=shift;
            }
            if(Abs(yaw)>.002f){
                b.rotation=Quaternion.AngleAxis(yaw,Vector3.up)*b.rotation;
                accumulated.yaw+=yaw;pending.yaw-=yaw;
            }
            if(dv.sqrMagnitude>.000001f){
                b.linearVelocity+=dv;
                accumulated.velocity+=dv;pending.velocity-=dv;
            }
        }
        internal void Controls(ref float pedal,ref float turn,ref bool hand){
            car.SoundHorn=view.Sound.Mix.Horn;
            if(RoomTest.Enabled)TestInput(ref pedal,ref turn,ref hand);
            if(Host)return;
            Reconcile(Time.fixedDeltaTime);
            var w=Out.Begin(Message.Input);w.Write(round);w.Write(drivers[local].warp);w.Write(++sequence);
            new Control{gas=pedal,turn=turn,hand=hand,launch=car.Launch,flags=car.LampBits,gear=car.Gear}.Write(w);
            link.Send(link.Server,false);
        }
        void SendCars(){
            var w=Out.Begin(Message.Cars);w.Write(round);w.Write(++sequence);
            foreach(var d in drivers)if(d!=null && d.placed){
                w.Write((byte)d.id);w.Write(d.warp);w.Write(d.appliedInput);
                PoseFrame.Write(w,d.car,d.world);
            }
            w.Write((byte)255);Broadcast(false);
        }
        void ReadCars(BinaryReader r){
            int frame=r.ReadInt32();if(frame<=lastFrame)return;
            lastFrame=frame;
            for(int k=0;k<8;k++){
                int id=r.ReadByte();if(id>=8)return;
                int warp=r.ReadInt32(),ack=r.ReadInt32();
                var f=PoseFrame.Read(r);var d=drivers[id];
                if(d==null || warp<d.warp)continue;
                if(id==local){
                    if(d.warp==warp)AcceptPose(d,ack,f);
                    continue;
                }
                if(!d.car)CreateCar(d);
                if(!d.placed || d.lastPose==0 || warp>d.warp){
                    d.warp=warp;d.placed=true;d.car.Settle(Local(f.p),f.q);d.pose=f;
                }
                d.pose=f;d.world=f.p;d.lastPose=Now;
            }
        }
        internal void RecordStep(){
            if(!Driving || Host || sequence==0)return;
            ref var sent=ref history[sequence%history.Length];
            if(sent.number==sequence)return;
            var b=car.Body;var forward=b.rotation*Vector3.forward;forward.y=0;
            sent=new Prediction{number=sequence,p=Global(b.position),v=b.linearVelocity,forward=forward,up=b.rotation*Vector3.up,applied=accumulated};
        }
        void WorldTick(){
            foreach(var d in drivers)if(d?.car && d.placed){
                if(Host || d.id==local)d.world=Global(d.car.Body.position);
                else if(d.lastPose>0){
                    var b=d.car.Body;
                    float age=Min(.16f,Now-d.lastPose+ping*.0005f);
                    float t=1-Exp(-23*Time.unscaledDeltaTime);
                    var target=Local(d.pose.p)+d.pose.v*age;
                    b.position=Vector3.Lerp(b.position+d.pose.v*(age<.16f?Min(.06f,Time.unscaledDeltaTime):0),target,t);
                    b.rotation=Quaternion.Slerp(b.rotation,d.pose.q,t);
                }
                if(d.id!=local)d.Show(Abs(d.world.z-Global(car.Body.position).z)<(map==1?480:115));
            }
            if(!Host)return;
            road.Update(drivers,car);
            if(Now>=sendCars){sendCars=Max(sendCars+1f/30,Now);SendCars();}
            if(Now>=sendTraffic){
                sendTraffic=Max(sendTraffic+.05f,Now);flowTick++;
                foreach(var d in drivers)if(d?.car && d.id!=0 && d.placed)
                    view.Traffic.SendFlow(link,d,round,flowTick,Offset);
            }
        }
        internal void Effects(Camera eye){
            if(!Racing)return;
            foreach(var d in drivers)if(d!=null && d.id!=local){
                if(!d.car || !d.placed || !d.visible){view.Sound.Mix.Remote(d.id,0,0,0,0,false,0);continue;}
                var c=d.car;var p=eye.transform.InverseTransformPoint(c.transform.position);
                float dist=p.magnitude;
                float gain=Clamp01((115-dist)/45)*12/(12+dist);
                float slip=0;
                for(int i=0;i<4;i++){
                    var patch=c.contact[i];
                    float speed=Host?(patch.load>0?Max(Abs(patch.spin),Abs(patch.side)):0):d.pose.slip[i];
                    slip=Max(slip,speed);
                    if(dist<60)view.Mist.Remote(c,i,speed,Host?c.Velocity:d.pose.v);
                }
                view.Sound.Mix.Remote(d.id,c.Running?c.Rpm:0,c.Throttle,gain,Clamp(p.x/Max(1,dist),-1,1),c.SoundHorn,InverseLerp(2,12,slip));
            }
        }
    }

    // Physics-only continuation for remote wheels outside the local streamer.
    // Keys are shared when friends converge. Rendering stays local to the camera.
    internal sealed class RoomRoad {
        readonly Dictionary<int,MeshCollider> chunks=new();
        readonly HashSet<int> wanted=new();
        readonly List<int> remove=new();
        public void Update(RoomDriver[] drivers,M6Drive local){
            wanted.Clear();bool city=local.City;
            int step=city?128:44;
            int home=FloorToInt(local.Body.position.z/step);
            foreach(var d in drivers)if(d?.car && d.placed && d.id!=0){
                int center=FloorToInt(d.car.Body.position.z/step);
                for(int j=center-2;j<=center+2;j++){
                    if(city?Abs(j-home)<=7:j>=home-1 && j<=home+2)continue;
                    wanted.Add(j);
                    if(!chunks.ContainsKey(j))chunks[j]=Build(j*step,step,city);
                }
            }
            remove.Clear();
            foreach(var item in chunks)if(!wanted.Contains(item.Key))remove.Add(item.Key);
            foreach(int k in remove){Release(chunks[k]);chunks.Remove(k);}
        }
        static MeshCollider Build(int start,int length,bool city){
            var points=new List<Vector3>();var indices=new List<int>();
            Vector3 P(float x,float y,float z){
                if(city)return Expressway.Point(z,x,y);
                x+=ForestPass.Center(z);return new Vector3(x,ForestPass.Surface(x,z)+y,z);
            }
            void Strip(float a,float b,float y,float top){
                int first=points.Count;
                for(int z=start;z<=start+length;z+=city?4:2){
                    int i=points.Count;points.Add(P(a,y,z));points.Add(P(b,top,z));
                    if(i==first)continue;
                    indices.Add(i-2);indices.Add(i);indices.Add(i-1);indices.Add(i-1);indices.Add(i);indices.Add(i+1);
                }
            }
            if(city){
                Strip(-15.85f,15.85f,0,0);
                foreach(float x in new[]{-15.45f,-.58f,.58f,15.45f}){
                    Strip(x,x,-.2f,1.5f);Strip(x,x,1.5f,-.2f);
                }
            }else{
                for(int x=-12;x<12;x+=2)Strip(x,x+2,0,0);
            }
            var mesh=new Mesh();mesh.SetVertices(points);mesh.SetTriangles(indices,0);
            var collider=new GameObject("Room • road "+start){layer=10}.AddComponent<MeshCollider>();
            collider.sharedMesh=mesh;return collider;
        }
        static void Release(MeshCollider c){
            if(!c)return;
            c.enabled=false;UnityEngine.Object.Destroy(c.sharedMesh);UnityEngine.Object.Destroy(c.gameObject);
        }
        public void Clear(){foreach(var c in chunks.Values)Release(c);chunks.Clear();}
    }
}
