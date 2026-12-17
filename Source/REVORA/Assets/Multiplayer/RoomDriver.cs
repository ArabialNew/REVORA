using System;
using System.IO;
using Unity.Networking.Transport;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Revora {
    internal struct CarSpec {
        public int hp,low,response,top,tyre,force,efficiency,bias,paint,mode,ambient,stability,turn,release;
        public bool rear;
        public static CarSpec From(M6Drive c){
            var t=c.Setup;
            return new CarSpec{hp=t.Hp,low=t.Low,response=t.Response,top=t.Top,tyre=t.Compound,
                force=t.BrakeForce,efficiency=t.BrakeEfficiency,bias=t.FrontBias,paint=c.Paint,mode=c.Mode,
                ambient=c.Ambient,rear=c.RearDrive,stability=c.Stability,turn=c.TurnSpeed,release=c.ReturnSpeed};
        }
        public void Write(BinaryWriter w){
            w.Write((ushort)hp);w.Write((byte)low);w.Write((byte)response);w.Write((ushort)top);
            w.Write((byte)tyre);w.Write((byte)force);w.Write((byte)efficiency);w.Write((byte)bias);
            w.Write((byte)paint);w.Write((byte)mode);w.Write((byte)ambient);w.Write(rear);
            w.Write((byte)stability);w.Write((byte)turn);w.Write((byte)release);
        }
        public static CarSpec Read(BinaryReader r)=>new(){
            hp=Clamp((int)r.ReadUInt16(),727,1500),low=Clamp((int)r.ReadByte(),65,135),
            response=Clamp((int)r.ReadByte(),65,155),top=Clamp((int)r.ReadUInt16(),200,450),
            tyre=Packet.Index(r,6),force=Clamp((int)r.ReadByte(),60,140),efficiency=Clamp((int)r.ReadByte(),70,130),
            bias=Clamp((int)r.ReadByte(),52,72),paint=Packet.Index(r,3),mode=Packet.Index(r,3),
            ambient=Packet.Index(r,5),rear=r.ReadBoolean(),stability=Clamp((int)r.ReadByte(),0,150),
            turn=Clamp((int)r.ReadByte(),20,200),release=Clamp((int)r.ReadByte(),20,200)
        };
        public void Apply(M6Drive c,int cap){
            c.Setup.Apply(this);c.Setup.SessionLimit=cap;c.Repaint(paint);c.RearDrive=rear;c.Mode=mode;c.Ambient=ambient;
            c.Stability=stability;c.TurnSpeed=turn;c.ReturnSpeed=release;
        }
    }

    internal sealed class RoomDriver {
        public int id,ping,warp,lastInput,appliedInput;
        public string name;
        public NetworkConnection socket;
        public CarSpec spec;
        public bool ready,loaded,placed;
        public float received,chatAt,moveAt,joined;
        public M6Drive car;
        public Control control;
        public PoseFrame pose;
        public Vector3 world;
        public float lastPose;
        public Renderer[] renderers;
        public bool visible=true;
        public void Show(bool value){
            if(visible==value || renderers==null)return;
            visible=value;
            foreach(var r in renderers)r.forceRenderingOff=!value;
        }
        public void Remove(){
            if(car && car.Remote!=null){car.gameObject.SetActive(false);UnityEngine.Object.Destroy(car.gameObject);}
            car=null;renderers=null;visible=true;placed=loaded=false;warp=lastInput=appliedInput=0;lastPose=0;
            control=default;pose=default;
        }
    }

    internal struct Control {
        public float gas,turn;
        public int flags,gear;
        public bool hand,launch;
        public void Write(BinaryWriter w){
            w.Write((sbyte)RoundToInt(gas*127));w.Write((sbyte)RoundToInt(turn*127));
            w.Write((ushort)flags);w.Write((sbyte)gear);w.Write(hand);w.Write(launch);
        }
        public static Control Read(BinaryReader r)=>new(){
            gas=Clamp(r.ReadSByte()/127f,-1,1),turn=Clamp(r.ReadSByte()/127f,-1,1),
            flags=r.ReadUInt16(),gear=Clamp((int)r.ReadSByte(),-1,8),hand=r.ReadBoolean(),launch=r.ReadBoolean()
        };
    }

    internal struct PoseFrame {
        public Vector3 p,v,spin;
        public Quaternion q;
        public int rpm,gear,flags;
        public float throttle,brake,steer,charge;
        public Vector4 hub,rate,slip,wheel;
        public static void Put(BinaryWriter w,Vector3 x){w.Write(x.x);w.Write(x.y);w.Write(x.z);}
        public static Vector3 Get(BinaryReader r,float max)=>new(Packet.Number(r,max),Packet.Number(r,max),Packet.Number(r,max));
        public static void Put(BinaryWriter w,Quaternion q){
            w.Write((short)(q.x*32767));w.Write((short)(q.y*32767));w.Write((short)(q.z*32767));w.Write((short)(q.w*32767));
        }
        public static Quaternion Rotation(BinaryReader r)=>Quaternion.Normalize(new Quaternion(
            r.ReadInt16()/32767f,r.ReadInt16()/32767f,r.ReadInt16()/32767f,r.ReadInt16()/32767f));
        public static void Write(BinaryWriter w,M6Drive c,Vector3 world){
            Put(w,world);Put(w,c.Body.linearVelocity);Put(w,c.Body.rotation);Put(w,c.Body.angularVelocity);
            w.Write((ushort)c.Rpm);w.Write((sbyte)c.Gear);w.Write((ushort)(c.LampBits|(c.Impact>.04f?8192:0)));
            w.Write((byte)(255*c.Throttle));w.Write((byte)(255*c.Brake));w.Write((short)(c.Steer*100));w.Write((byte)(255*c.Charge));
            for(int j=0;j<4;j++){
                var a=c.wheels[j];a.GetWorldPose(out var p,out var q);
                w.Write((short)(Clamp(c.transform.InverseTransformPoint(p).y,-1,1)*10000));
                w.Write((short)Clamp(a.rpm,-15000,15000));
                var k=c.contact[j];w.Write((byte)(k.load<.01f?0:Min(255,1+Max(Abs(k.spin),Abs(k.side))*12)));
                var axis=Quaternion.Inverse(c.transform.rotation*Quaternion.Euler(0,a.steerAngle,0))*q*Vector3.up;
                w.Write((byte)(Repeat(Atan2(axis.z,axis.y)*Rad2Deg,360)*.70833f));
            }
        }
        public static PoseFrame Read(BinaryReader r){
            var f=new PoseFrame{p=Get(r,10000000),v=Get(r,500),q=Rotation(r),spin=Get(r,150),
                rpm=r.ReadUInt16(),gear=r.ReadSByte(),flags=r.ReadUInt16(),throttle=r.ReadByte()/255f,
                brake=r.ReadByte()/255f,steer=r.ReadInt16()*.01f,charge=r.ReadByte()/255f};
            for(int j=0;j<4;j++){
                f.hub[j]=r.ReadInt16()*.0001f;f.rate[j]=r.ReadInt16();f.slip[j]=r.ReadByte()/12f;f.wheel[j]=r.ReadByte()*360f/255;
            }
            return f;
        }
    }

    public sealed partial class M6Drive {
        internal bool SoundHorn;
        internal int LampBits=>(lamps.lowBeam?1:0)|(lamps.runningLights?2:0)|(lamps.brake?4:0)|(lamps.reverse?8:0)|
            (lamps.leftIndicator?16:0)|(lamps.rightIndicator?32:0)|(HighBeam?64:0)|(Wipers?128:0)|
            (Manual?256:0)|(Running?512:0)|(Assists?1024:0)|(SoundHorn?2048:0)|(lamps.Flash?4096:0);
        internal void Signals(int bits,bool replica){
            lamps.lowBeam=(bits&1)!=0;lamps.runningLights=(bits&2)!=0;
            if(replica){lamps.brake=(bits&4)!=0;lamps.reverse=(bits&8)!=0;lamps.blinkInPlay=false;}
            bool flash=!replica || (bits&4096)!=0;
            lamps.leftIndicator=flash && (bits&16)!=0;lamps.rightIndicator=flash && (bits&32)!=0;
            HighBeam=(bits&64)!=0;Wipers=(bits&128)!=0;Manual=(bits&256)!=0;
            Running=(bits&512)!=0;Assists=(bits&1024)!=0;SoundHorn=(bits&2048)!=0;
        }
        internal void Settle(Vector3 p,Quaternion q){
            var policy=body.interpolation;body.interpolation=RigidbodyInterpolation.None;
            if(!body.isKinematic){body.linearVelocity=body.angularVelocity=Vector3.zero;body.WakeUp();}
            body.position=p;body.rotation=q;transform.SetPositionAndRotation(p,q);body.interpolation=policy;
            Gear=1;Rpm=Running?900:0;steer=steerRate=boost=shiftTime=cut=Impact=0;
            Acceleration=previousVelocity=Kick=Vector3.zero;
            Launch=Handbrake=false;traction=1;
            for(int i=0;i<4;i++){
                contact[i]=new Patch{pressure=1};
                var a=wheels[i];if(!a.enabled)continue;
                a.motorTorque=a.rotationSpeed=a.steerAngle=0;a.brakeTorque=800;
            }
        }
        internal void Replica(bool kinematic){
            if(!kinematic)return;
            foreach(var w in wheels)w.enabled=false;
            foreach(var b in GetComponents<BoxCollider>())b.enabled=false;
            body.collisionDetectionMode=CollisionDetectionMode.Discrete;body.isKinematic=true;
        }
        internal void VisualPose(){
            var f=Remote.pose;if(!Remote.placed || !Remote.visible)return;
            float blend=1-Exp(-23*Time.deltaTime);
            Rpm=Lerp(Rpm,f.rpm,blend);Gear=f.gear;Brake=f.brake;Throttle=f.throttle;Charge=f.charge;
            steer=Lerp(steer,f.steer,blend);Signals(f.flags,true);
            for(int i=0;i<4;i++){
                var p=wheels[i].transform.localPosition;
                p.y=Lerp(rims[i].localPosition.y,f.hub[i],blend);
                var axis=Quaternion.Euler(0,i<2?steer:0,0);
                rims[i].localPosition=calipers[i].localPosition=p;
                calipers[i].localRotation=axis;
                float phase=f.wheel[i]+6*f.rate[i]*Min(.15f,Time.realtimeSinceStartup-Remote.lastPose);
                rims[i].localRotation=axis*Quaternion.AngleAxis(phase,Vector3.right);
            }
            steering.localRotation=Quaternion.AngleAxis(-WheelAngle,SeatedDriver.Column);
            UpdateDisplays();AccessoryMotion();driver.Animate(this);
        }
        internal void RestoreMotion(PoseFrame f){
            body.linearVelocity=previousVelocity=f.v;body.angularVelocity=f.spin;
            Gear=Clamp(f.gear,-1,8);Rpm=f.rpm;Charge=f.charge;
            for(int i=0;i<4;i++)wheels[i].rotationSpeed=f.rate[i]*6;
        }
        internal void SyncCharge(float value)=>Charge=value;
    }
}
