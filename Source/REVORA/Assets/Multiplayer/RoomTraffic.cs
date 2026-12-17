using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Revora {
    public sealed partial class PassTraffic {
        internal RoadRoom Room;
        internal int Level=>density;
        internal int Snapshots {get;private set;}
        static int[] Sequence(){
            var a=new int[Capacity*8];for(int i=0;i<a.Length;i++)a[i]=i;return a;
        }
        readonly int[] slots=Sequence(),indices=Sequence();
        readonly int[] latest=new int[Capacity*8];
        readonly Vector3[] friendAt=new Vector3[7],friendSpeed=new Vector3[7];
        readonly float[] centers=new float[8];
        int friends,step,seed;
        bool parked;
        float home;
        void Swap(int a,int b){
            (pool[a],pool[b])=(pool[b],pool[a]);(slots[a],slots[b])=(slots[b],slots[a]);
            indices[slots[a]]=a;indices[slots[b]]=b;
        }
        void Retire(int i){
            pool[i].body.gameObject.SetActive(false);Swap(i,--Count);
        }
        internal void EndRoom(){
            Hold(false);
            for(int i=0;i<Count;i++)pool[i].body.gameObject.SetActive(false);
            for(int i=0;i<slots.Length;i++)if(slots[i]!=i)Swap(i,indices[i]);
            Count=friends=step=Snapshots=0;System.Array.Clear(latest,0,latest.Length);
        }
        internal void Hold(bool value){
            if(parked==value)return;
            parked=value;
            for(int i=0;i<Count;i++){
                var v=pool[i];
                v.body.isKinematic=value;
                if(!value)v.body.linearVelocity=v.velocity;
            }
        }
        internal void ChangeRoomDensity(int value){
            if(value==density)return;
            density=value;
            if(value==0)EndRoom();
            step=0;
        }
        internal bool SafeAt(Vector3 p,int dir,bool reserve=false){
            for(int i=Count-1;i>=0;i--){
                var v=pool[i];var delta=v.body.position-p;
                if(Abs(delta.z)>65)continue;
                float x=player.City?Expressway.Center(v.body.position.z)-Expressway.Center(p.z):
                    ForestPass.Center(v.body.position.z)-ForestPass.Center(p.z);
                bool approaching=Abs(delta.x-x)<2.9f && delta.z*dir<10 && delta.z*dir> -Max(14,Abs(v.speed)*1.35f);
                if(delta.sqrMagnitude>=65 && !approaching)continue;
                if(!reserve)return false;
                Retire(i);
            }
            return true;
        }
        float Nearest(float z){
            float d=Abs(z-home);
            for(int k=0;k<friends;k++)d=Min(d,Abs(z-friendAt[k].z));
            return d;
        }
        // The size of the simulated region is the union, not the sum, of the
        // player windows. Only cars outside everyone's view are recycled.
        void Balance(){
            friends=0;home=centers[0]=player.transform.position.z;
            foreach(var d in Room.drivers)if(d?.car && d.id>0 && d.placed){
                friendAt[friends]=d.car.Body.position;friendSpeed[friends]=d.car.Velocity;
                centers[friends+1]=friendAt[friends].z;friends++;
            }
            if(step++%4!=0 || Goal==0)return;
            bool bay=player.City;
            float edge=bay?BayEdge:127,range=bay?BayRange:108;
            System.Array.Sort(centers,0,friends+1);
            float length=edge*2;
            for(int i=1;i<=friends;i++)length+=Min(2*edge,centers[i]-centers[i-1]);
            int goal=Min(pool.Length,RoundToInt(Goal*length/(edge*2)));
            int far=-1;float farthest=0;
            for(int i=Count-1;i>=0;i--){
                float dist=Nearest(pool[i].body.position.z);
                if(dist>edge){Retire(i);continue;}
            }
            if(Count>goal){
                for(int i=0;i<Count;i++){
                    float d=Nearest(pool[i].body.position.z);
                    if(d>farthest){farthest=d;far=i;}
                }
                if(far>=0 && farthest>range)Retire(far);
            }
            // A new, non-overlapping window after a long warp starts empty.
            // Seed its interior before switching to edge-only replenishment.
            int empty=-1;
            for(int j=0;j<=friends && Count<goal;j++){
                int occupied=0;
                for(int i=0;i<Count;i++)if(Abs(pool[i].position.z-centers[j])<range)occupied++;
                if(occupied<Goal/3){empty=j;break;}
            }
            for(int n=0;n<6 && Count<goal;n++){
                int slot=slots[Count];
                int dir=bay?(slot%4==3?-1:1):(slot%2==0?1:-1);
                int selected=-1;float dest=0,best=-1e6f;
                for(int k=0;k<32;k++){
                    int pick=(seed++/2)%(friends+1);
                    bool fill=empty>=0 && k<24;
                    if(fill)pick=empty;
                    float side=(seed&1)==0?-1:1;
                    float z=centers[pick]+side*(fill?Range(48,range):Range(range+2,edge-2));
                    if(Nearest(z)<(fill?48:range+1))continue;
                    int lane=0;float score=1;
                    if(bay){
                        // PickLane checks all current lane reservations.
                        var candidate=pool[Count]??=Ensure(Count,false);
                        candidate.dir=dir;
                        score=PickLane(candidate,z,Count,-1,out lane);
                    }else{
                        for(int j=0;j<Count;j++)if(pool[j].dir==dir && Abs(pool[j].position.z-z)<18){lane=-1;break;}
                    }
                    if(lane<0)continue;
                    int around=0;
                    for(int j=0;j<Count;j++)if(Abs(pool[j].position.z-centers[pick])<edge)around++;
                    score-=around*6;
                    if(side*dir<0)score+=16;
                    if(fill)score+=100;
                    if(score>best){best=score;dest=z;selected=lane;}
                }
                if(selected<0){if(pool[Count]!=null)pool[Count].body.gameObject.SetActive(false);break;}
                var v=Ensure(Count++,false);v.dir=dir;Spawn(v,dest,selected);
            }
        }
        internal void SendFlow(RoomLink link,RoomDriver recipient,int round,int stamp,int offset){
            if(Count==0)return;
            float z=recipient.car.Body.position.z;
            int n=0;
            var packet=link.Out;
            for(int i=0;i<Count;i++){
                var v=pool[i];var b=v.body;var p=b.position;
                float distance=Abs(p.z-z);
                if(distance>(player.City?410:126) || distance>135 && ((v.slot+stamp)&3)!=0)continue;
                if(n==0){
                    var header=packet.Begin(Message.Flow);
                    header.Write(round);header.Write(stamp);header.Write((byte)density);
                }
                var w=packet.W;
                w.Write((ushort)v.slot);w.Write((ushort)v.serial);p.z+=offset;PoseFrame.Put(w,p);
                PoseFrame.Put(w,b.rotation);var velocity=b.linearVelocity;
                w.Write((short)Clamp(velocity.x*100,-32000,32000));w.Write((short)Clamp(velocity.y*100,-32000,32000));
                w.Write((short)Clamp(velocity.z*100,-32000,32000));
                w.Write((byte)((v.brake?1:0)+((v.signal+3)<<1)));w.Write((byte)(v.angle*40));
                if(++n==34){link.Send(recipient.socket,false);n=0;}
            }
            if(n!=0)link.Send(recipient.socket,false);
        }
        internal void ReadFlow(BinaryReader r,int offset){
            int stamp=r.ReadInt32();
            if(r.ReadByte()!=density || density==0)return;
            Snapshots++;
            while(r.BaseStream.Position<r.BaseStream.Length){
                int slot=r.ReadUInt16(),serial=r.ReadUInt16();
                if(slot>=pool.Length)throw new InvalidDataException();
                var p=PoseFrame.Get(r,10000000);p.z-=offset;
                var q=PoseFrame.Rotation(r);
                var velocity=new Vector3(r.ReadInt16(),r.ReadInt16(),r.ReadInt16())*.01f;
                int bits=r.ReadByte();float angle=r.ReadByte()*.025f;
                if(stamp<=latest[slot])continue;
                latest[slot]=stamp;
                int i=indices[slot];bool fresh=i>=Count;
                if(fresh){Swap(i,Count);i=Count++;Ensure(i,true);}
                var v=pool[i];
                if(fresh || v.serial!=serial){
                    v.body.interpolation=RigidbodyInterpolation.None;
                    v.body.position=p;v.body.rotation=q;v.body.interpolation=RigidbodyInterpolation.Interpolate;
                }
                v.goalPosition=p;v.goalRotation=q;v.goalVelocity=velocity;
                v.serial=serial;v.stamp=stamp;v.seen=Time.realtimeSinceStartup;
                v.speed=Vector3.Dot(velocity,q*Vector3.forward);
                v.brake=(bits&1)!=0;v.signal=(bits>>1)-3;v.angle=angle;
                Draw(v,Abs(p.z-player.transform.position.z),v.brake,v.signal);
            }
        }
        void ReplicaStep(){
            float dt=Time.fixedDeltaTime;
            for(int i=Count-1;i>=0;i--){
                var v=pool[i];var b=v.body;float age=Time.realtimeSinceStartup-v.seen;
                if(age>1.3f){Retire(i);continue;}
                float fade=1-Exp(-19*dt);
                var aim=v.goalPosition+v.goalVelocity*Min(.25f,age);
                var p=Vector3.Lerp(b.position+(age<.25f?dt:0)*v.goalVelocity,aim,fade);
                b.MovePosition(p);b.MoveRotation(Quaternion.Slerp(b.rotation,v.goalRotation,fade));
                v.angle=Repeat(v.angle+v.speed*dt/Axles[v.index].w,PI*2);
                Draw(v,Abs(p.z-player.transform.position.z),v.brake,v.signal);
            }
        }
    }
}
