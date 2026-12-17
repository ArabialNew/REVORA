using UnityEngine;
using UnityEngine.InputSystem;

namespace Revora {
    [RequireComponent(typeof(Rigidbody))]
    public sealed partial class M6Drive : MonoBehaviour {
        // Front left, front right, rear left, rear right.
        public WheelCollider[] wheels;
        public Transform[] rims,calipers;
        public Transform steering;
        public int Mode=1,Ambient;
        public bool RearDrive,Manual,Running=true,Launch;
        public Expressway City;
        public int Sensitivity=105,TurnSpeed=125,ReturnSpeed=140,Deadzone=4,Curve=30,Stability=100;
        public bool Relaxed=true;
        public readonly M5Setup Setup=new();
        public void Ignition(){
            Running=!Running;
            if(!Running)Electric=0;
            Launch=false;
        }
        public void Paddle(int direction){
            if(!Running || Gear<1)return;
            int next=Mathf.Clamp(Gear+direction,1,8);
            if(next==Gear || Mathf.Abs(Speed)*30/(Mathf.PI*wheels[2].radius)*FinalDrive*Ratios[next-1]>7200)return;
            Manual=true;Gear=next;cut=direction>0?.08f:.1f;shiftTime=.36f;
        }
        public float WheelAngle=>Mathf.Clamp(steer*15,-450,450);
        public float Rpm {get;private set;}=800;
        public int Gear {get;private set;}=1;
        public float Kmh=>Velocity.magnitude*3.6f;
        public int DisplayKmh=>Mathf.Clamp(Mathf.RoundToInt(Kmh),0,999);
        static readonly float[] Ratios={5,3.2f,2.14f,1.72f,1.31f,1,.82f,.64f};
        const float FinalDrive=3.308f;
        public struct Patch {
            public float load,travel,side,spin,road,heat,gravel,pressure,slip,water;
        }
        public readonly Patch[] contact=new Patch[4];
        public float Impact {get;private set;}
        public Vector3 Kick {get;private set;}
        public float Limiter {get;private set;}
        float boost,cut,traction=1,baseLength,track;
        public bool Assists {get;private set;}=true;
        public void ToggleAssists(){Assists=!Assists;Prefs.Put("Assists",Assists?1:0);}
        public VehicleLights lamps;
        public SeatedDriver driver;
        public float Throttle {get;private set;}
        public float Brake {get;private set;}
        public float Steer=>steer;
        Rigidbody body;
        float steer,steerRate,shiftTime;
        public float Speed=>Vector3.Dot(Velocity,transform.forward);
        public Vector3 Velocity=>Remote!=null && !Room.Host?Remote.pose.v:body.linearVelocity;
        public Vector3 Acceleration {get;private set;}
        Vector3 previousVelocity;
        public float YawRate=>body.angularVelocity.y;
        public bool Handbrake {get;private set;}
        internal RoadRoom Room;
        internal M6Drive Blueprint,Source;
        internal RoomDriver Remote;
        internal Rigidbody Body=>body;

        void Awake(){
            body=GetComponent<Rigidbody>();
            // Capture the serialized chassis before adding runtime-only audio,
            // cockpit cameras and the body bank. Remote cars share the bank.
            if(Source==null){
                var store=new GameObject("M5 • chassis template");
                store.SetActive(false);
                Blueprint=Instantiate(this,store.transform,false);
            }
            Assemble();
            Setup.Load();
            Mode=Prefs.Get("DriveMode",1,2);Ambient=Prefs.Get("Ambient",0,4);
            Sensitivity=Prefs.Get("Sensitivity",105,160);TurnSpeed=Prefs.Get("TurnSpeed",125,200);
            ReturnSpeed=Prefs.Get("ReturnSpeed",140,200);Deadzone=Prefs.Get("Deadzone",4,35);
            Curve=Prefs.Get("Curve",30,90);Stability=Prefs.Get("Stability",100,150);
            Relaxed=Prefs.Get("Relaxed",1)==1;
            RearDrive=Prefs.Get("RearDrive")==1;Manual=Prefs.Get("Manual")==1;Assists=Prefs.Get("Assists",1)==1;
            ConfigureChassis();
            for(int i=0;i<4;i++){
                var w=wheels[i];
                w.forceAppPointDistance=.12f;
                w.forwardFriction=new WheelFrictionCurve{extremumSlip=.265f,extremumValue=1,asymptoteSlip=.86f,asymptoteValue=.87f,stiffness=1};
                w.sidewaysFriction=new WheelFrictionCurve{extremumSlip=.18f,extremumValue=1,asymptoteSlip=.58f,asymptoteValue=.88f,stiffness=1};
            }
            wheels[0].ConfigureVehicleSubsteps(10,8,4);
        }

        void ConfigureChassis(){
            baseLength=wheels[0].transform.localPosition.z-wheels[2].transform.localPosition.z;
            track=Mathf.Abs(wheels[0].transform.localPosition.x-wheels[1].transform.localPosition.x);
            body.centerOfMass=new Vector3(0,.55f,wheels[2].transform.localPosition.z+baseLength*.525f);
            body.inertiaTensorRotation=Quaternion.identity;
            body.inertiaTensor=new Vector3(5151,5456,1091);
            for(int i=0;i<4;i++)wheels[i].suspensionSpring=new JointSpring{
                spring=i<2?100125:110125,damper=i<2?5082:5480,targetPosition=.25f};
        }
        public void Place(float z){
            float x=ForestPass.Center(z)+1.72f;
            float slope=(ForestPass.Surface(ForestPass.Center(z+1),z+1)-ForestPass.Surface(ForestPass.Center(z-1),z-1))*.5f;
            body.linearVelocity=body.angularVelocity=Vector3.zero;
            previousVelocity=Acceleration=Vector3.zero;
            // A reset is a teleport, including while physics is paused. The
            // camera and streamer must see the new sector in this LateUpdate.
            var spawn=City?City.Safe:new Vector3(x,ForestPass.Surface(x,z)+.045f,z);
            var rotation=City?City.Heading:Quaternion.LookRotation(new Vector3(Mathf.Tan(ForestPass.Heading(z)),slope,1));
            var interpolation=body.interpolation;
            body.interpolation=RigidbodyInterpolation.None;
            transform.SetPositionAndRotation(spawn,rotation);
            Physics.SyncTransforms();
            body.interpolation=interpolation;
            steer=steerRate=shiftTime=0;
            Gear=1;Rpm=Running?900:0;Launch=false;
            Handbrake=lamps.brake=lamps.reverse=false;
            Electric=Throttle=Brake=0;
            traction=1;boost=cut=Impact=Limiter=0;Kick=Vector3.zero;
            for(int i=0;i<4;i++)contact[i]=new Patch{pressure=1};
            foreach(var w in wheels){
                w.rotationSpeed=w.steerAngle=w.motorTorque=0;
                w.brakeTorque=800;
            }
            body.WakeUp();
        }

        void FixedUpdate(){
            if(Remote!=null && !Room.Host)return;
            if(Room!=null && Room.Racing && !Room.Driving){
                if(!body.isKinematic){body.linearVelocity=body.angularVelocity=Vector3.zero;Drive(0,0,true);}
                return;
            }
            // Sample on the physics clock. A fast render loop can otherwise
            // see many zero deltas followed by one oversized head movement.
            Acceleration=transform.InverseTransformDirection(body.linearVelocity-previousVelocity)/Time.fixedDeltaTime;
            previousVelocity=body.linearVelocity;
            if(M6View.Benchmark){
                float z=body.position.z+(City?18:11);
                var ahead=City?Expressway.Point(z,Expressway.Lane(1,1)):new Vector3(ForestPass.Center(z)+1.72f,body.position.y,z);
                float aim=transform.InverseTransformPoint(ahead).x;
                Drive(Mathf.Clamp01(((City?24:17)-Speed)*.16f),Mathf.Clamp(aim*(City?.21f:.36f),-.65f,.65f),false);
                return;
            }
            if(City?body.position.y<(Room?.Racing==true?Expressway.Height(body.position.z):City.Safe.y)-12:body.position.y < -15 || body.position.z < -30 || body.position.z > ForestPass.Length+30){
                if(Room?.Racing==true)Room.Recover(this);
                else Place(15);
                return;
            }
            if(Remote!=null){Room.DriveRemote(Remote);return;}
            // More than one fixed step may run between rendered frames.
            if(Room?.Driving==true)Room.RecordStep();
            var k=Keyboard.current;
            bool Held(Key a,Key b)=>k!=null && (k[a].isPressed || k[b].isPressed);
            float pedal=(Held(Key.W,Key.UpArrow)?1:0)-(Held(Key.S,Key.DownArrow)?1:0);
            float turn=(Held(Key.D,Key.RightArrow)?1:0)-(Held(Key.A,Key.LeftArrow)?1:0);
            var pad=Gamepad.current;
            if(pad!=null){
                float Trigger(float v)=>Mathf.InverseLerp(.045f,1,v);
                if(pedal==0)pedal=Trigger(pad.rightTrigger.ReadValue())-Trigger(pad.leftTrigger.ReadValue());
                float raw=pad.leftStick.ReadUnprocessedValue().x;
                float x=Mathf.Sign(raw)*Mathf.InverseLerp(Deadzone*.01f,1,Mathf.Abs(raw));
                if(turn==0)turn=Mathf.Clamp(Mathf.Lerp(x,x*x*x,Curve*.01f)*Sensitivity*.01f,-1,1);
            }
            Launch=Running && !RearDrive && Gear==1 && Mathf.Abs(Speed)<1 &&
                ((Held(Key.W,Key.UpArrow)&&Held(Key.S,Key.DownArrow)) || (pad!=null && pad.rightTrigger.ReadValue()>.85f && pad.leftTrigger.ReadValue()>.85f));
            bool hand=(k!=null && k.spaceKey.isPressed) || pad?.buttonSouth.isPressed==true;
            if(Room?.Driving==true){
                if(Room.Blocked){pedal=turn=0;hand=true;Launch=false;}
                Room.Controls(ref pedal,ref turn,ref hand);
            }
            Drive(Launch?0:pedal,turn,hand);
        }

        void Sense(int i){
            var w=wheels[i];
            ref var c=ref contact[i];
            c.heat=Mathf.MoveTowards(c.heat,0,Time.fixedDeltaTime*.016f);
            if(!w.GetGroundHit(out var hit)){
                c.load=c.side=c.spin=c.slip=c.travel=c.road=c.water=0;
                return;
            }
            var velocity=body.GetPointVelocity(hit.point);
            c.road=Vector3.Dot(velocity,hit.forwardDir);
            c.side=Vector3.Dot(velocity,hit.sidewaysDir);
            c.spin=w.rpm*w.radius*Mathf.PI/30-c.road;
            c.slip=c.spin/Mathf.Max(4,Mathf.Abs(c.road));
            c.load=Mathf.Clamp(hit.force/(G90?6340:4600),0,2.7f);
            c.travel=w.suspensionDistance+w.radius+w.transform.InverseTransformPoint(hit.point).y;
            c.gravel=City?0:Mathf.InverseLerp(3.72f,4.02f,Mathf.Abs(hit.point.x-ForestPass.Center(hit.point.z)));
            float work=Mathf.Max(0,Mathf.Sqrt(c.spin*c.spin+c.side*c.side)-.9f);
            c.heat=Mathf.Clamp01(c.heat+work*c.load*Time.fixedDeltaTime*.009f);
            float mu=(1.32f-.075f*(c.load-1)-.09f*c.heat*c.heat)*(1-.47f*c.gravel);
            bool covered=City && Expressway.Tunnel(hit.point.z);
            c.water=Prefs.Weather==0 || covered?0:WetRoad.Water(hit.point)*(1-c.gravel);
            mu*=Setup.Grip(i>=2,Prefs.Weather*(covered?.09f:.5f),c.water,Mathf.Abs(c.road));
            float angle=Mathf.Abs(c.side)/Mathf.Max(3,Mathf.Abs(c.road));
            var lat=w.sidewaysFriction;
            var lon=w.forwardFriction;
            Setup.Shape(ref lat,ref lon);
            // A saturated longitudinal contact cannot provide full cornering force.
            lat.stiffness=mu*(i>=2?1.075f:1)/Mathf.Sqrt(1+Mathf.Min(6,(Handbrake?9:3.1f)*c.slip*c.slip));
            lon.stiffness=mu/Mathf.Sqrt(1+Mathf.Min(4,13*angle*angle));
            w.sidewaysFriction=lat;w.forwardFriction=lon;
        }
        void RollBar(int i,float rate){
            if(contact[i].load<=0 || contact[i+1].load<=0)return;
            var force=transform.up*Mathf.Clamp((contact[i].travel-contact[i+1].travel)*rate,-2200,2200);
            body.AddForceAtPosition(force,wheels[i].transform.position);
            body.AddForceAtPosition(-force,wheels[i+1].transform.position);
        }
        void OnCollisionEnter(Collision hit){
            float delta=hit.impulse.magnitude/body.mass;
            if(delta<.4f || hit.contactCount==0)return;
            Impact=Mathf.Max(Impact,Mathf.Clamp01(delta/9));
            Kick=transform.InverseTransformDirection(hit.impulse.normalized)*Impact;
        }
        public void Drive(float pedal,float turn,bool handbrake){
            float speed=Speed, v=Mathf.Abs(speed);
            float dt=Time.fixedDeltaTime;
            Impact*=Mathf.Exp(-dt*6);Kick*=Mathf.Exp(-dt*9);
            for(int i=0;i<4;i++)Sense(i);
            RollBar(0,48000);RollBar(2,19000);
            Handbrake=handbrake;
            bool braking=pedal!=0 && Mathf.Sign(pedal)*speed<-.55f;
            bool hold=pedal==0 && v<.55f;
            float lockAngle=2.65f+27.35f/(1+.009f*v*v*Stability*.01f);
            float response=(Mathf.Abs(turn)<.015f?ReturnSpeed:TurnSpeed)*.01f;
            float rate=Mathf.Lerp(58,84,Mathf.Clamp01(v/14))*response;
            steer=Mathf.SmoothDamp(steer,turn*lockAngle,ref steerRate,.066f/response,rate,dt);
            float responseGain=Setup.Response*.01f;
            Throttle=braking || handbrake || !Running?0:Mathf.Pow(Mathf.Abs(pedal),(Mode==0?1.5f:Mode==1?1:.72f)/responseGain);
            Brake=Launch?1:braking?Mathf.Abs(pedal):0;
            lamps.brake=Launch || braking || handbrake;
            lamps.reverse=pedal<0 && !braking && !handbrake || Gear<0 && pedal==0 && speed<-.55f;
            shiftTime-=dt;cut=Mathf.Max(0,cut-dt);
            float axle=Mathf.Abs((wheels[2].rpm+wheels[3].rpm)*.5f);
            float rolling=v*30/(Mathf.PI*wheels[2].radius);
            if(lamps.reverse)Gear=-1;
            else if(Gear<1)Gear=1;
            else if(shiftTime<=0 && !Manual && Running){
                float revs=rolling*FinalDrive*Ratios[Gear-1];
                int next=Gear;
                if(!braking && !handbrake && Gear<Ratios.Length && revs>Mathf.Lerp(2050+Mode*950,6000+Mode*455,Throttle))next++;
                else if(Gear>1 && revs<Mathf.Lerp(1400,2860,Throttle) && rolling*FinalDrive*Ratios[Gear-2]<6650)next--;
                if(next!=Gear){cut=next>Gear?.08f:.1f;Gear=next;shiftTime=.45f;}
            }
            float ratio=FinalDrive*(Gear<0?3.968f:Ratios[Gear-1]);
            float coupled=(handbrake?0:Mathf.Lerp(rolling,axle,braking?.32f:Assists?.52f:.9f))*ratio;
            float idle=900;
            float launch=idle+Throttle*(715+Mathf.Min(v,6)*120);
            Rpm=Mathf.Lerp(Rpm,!Running?0:Launch?3400:Mathf.Clamp(Mathf.Max(launch,coupled),idle,7200),1-Mathf.Exp(-dt*(cut>0?16:10)));
            Limiter=Mathf.SmoothStep(0,1,Mathf.InverseLerp(G90?6940:7110,G90?7190:7430,Rpm))*Throttle;
            boost=Mathf.Lerp(boost,Launch?1:Throttle,1-Mathf.Exp(-dt*(boost<Throttle?(3+Mode*2)*responseGain:10)));
            float engine=Running?Setup.Torque(HybridTorque(rolling,dt),Rpm,boost):0;
            float spin=Mathf.Max(Mathf.Abs(contact[2].slip),Mathf.Abs(contact[3].slip));
            float demanded=Assists?Mathf.Lerp(1,.12f,Mathf.InverseLerp(.13f,.52f,spin)):1;
            traction=Mathf.MoveTowards(traction,demanded,dt*(demanded<traction?13:2.8f));
            float torque=engine*Throttle*ratio*.45f*traction;
            if(Assists){
                float rearLoad=(contact[2].load+contact[3].load)*.5f;
                float cornering=Mathf.Clamp01(Mathf.Abs(YawRate*speed)/11);
                torque=Mathf.Min(torque,Mathf.Clamp(rearLoad,.64f,1.52f)*(RearDrive?2680:4820)*(1-.34f*cornering));
            }
            torque*=(1-.93f*Limiter)*Mathf.Clamp01(((Gear<0?12:Setup.Top/3.6f)-v)/3);
            if(cut>0)torque*=1-.68f*Mathf.Sin(Mathf.PI*cut/.115f);
            if(Gear<0)torque*=-.39f;
            // Clutch pack opposes differential wheel speed without adding net torque.
            float lockTorque=Mathf.Clamp((wheels[2].rpm-wheels[3].rpm)*3.4f,-480,480)*(.22f+.78f*Throttle);
            float drag=handbrake || !Running?0:ratio*.5f*((1-Throttle)*Rpm/70*Mathf.InverseLerp(1,5,v)+Mathf.Max(0,-Electric));
            float front=RearDrive?0:Mathf.Lerp(.29f,.48f,Mathf.InverseLerp(.05f,.24f,spin));
            float service=Launch?5125:Setup.BrakeTorque(Brake,v);
            float bias=Launch?.6f:Setup.FrontBias*.01f;
            for(int i=0;i<4;i++){
                bool rear=i>=2;
                var w=wheels[i];
                float tangent=Mathf.Tan(steer*Mathf.Deg2Rad);
                float ack=Mathf.Atan2(baseLength*tangent,baseLength+(i==0?1:-1)*track*.5f*tangent)*Mathf.Rad2Deg;
                w.steerAngle=rear?0:ack;
                w.motorTorque=rear?torque*(1-front)+(i==2?-lockTorque:lockTorque):torque*front;
                ref var c=ref contact[i];
                bool locking=Assists && braking && v>3 && c.slip*Mathf.Sign(speed)<-.19f;
                c.pressure=Mathf.MoveTowards(c.pressure,locking?.24f:1,dt*(locking?18:10));
                float resistance=(19+64*c.gravel)*Mathf.Clamp01(c.load);
                float friction=service*(rear?1-bias:bias)*c.pressure;
                w.brakeTorque=handbrake && rear?2000:hold?800:Throttle>0?0:friction+resistance+(rear?drag:0);
            }
            body.AddForce(-body.linearVelocity*body.linearVelocity.magnitude*.46f);
            if(Throttle>0 && v>.3f){
                float rollingLoss=0;
                foreach(var patch in contact)rollingLoss+=(19+64*patch.gravel)*patch.load;
                body.AddForce(-transform.forward*(Mathf.Sign(speed)*rollingLoss/wheels[0].radius));
            }
        }

        void LateUpdate(){
            if(Remote!=null && !Room.Host){VisualPose();return;}
            UpdateDisplays();
            if(Time.timeScale==0){driver.Animate(this);return;}
            for(int i=0;i<4;i++){
                wheels[i].GetWorldPose(out var pos,out var rotation);
                rims[i].SetPositionAndRotation(pos,rotation);
                var hub=transform.rotation*Quaternion.Euler(0,wheels[i].steerAngle,0);
                calipers[i].SetPositionAndRotation(pos,hub);
            }
            var turn=Quaternion.AngleAxis(-WheelAngle,SeatedDriver.Column);
            steering.localRotation=turn;
            AccessoryMotion();
            driver.Animate(this);
        }
    }
}
