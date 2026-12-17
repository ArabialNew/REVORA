using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Revora {
        // Points on the original G90 rim and pedal faces, in car space.
    public sealed class SeatedDriver : MonoBehaviour {
        public static readonly Vector3 Column=new Vector3(0,-.37f,.929f).normalized;
        public Transform gasPedal,brakePedal;
        public Transform footRest;
        public float FootError {get;private set;}
        readonly float[] footLength=new float[2];
        float cruise,relax;
        public SkinnedMeshRenderer[] face;
        public SkinnedMeshRenderer neckline;
        [SerializeField] Transform[] bones;
        [SerializeField] Quaternion[] rest;
        [SerializeField] Quaternion gasRest,brakeRest;
        Transform spine,chest,neck,head,leftEye,rightEye;
        Limb[] arms,legs;
        float throttle,braking,look,lean,nod,previousAngle,motion,footShift;
        float direction;
        public float HandSpacing=>Vector3.Distance(arms[0].end.position,arms[1].end.position);
        public int Holding {get;private set;}
        readonly int[,] fingerBones=new int[2,15];
        // Distances from the centre of the leather section, in mm (radial, axial,
        // along rim). The thumb opposes the other fingers on the driver side.
        readonly Vector3[] wrap={
            new(-9,33,24), new(-28,14,24), new(-27,-10,24),
            new(-12,33,2), new(-30,8,2), new(-26,-16,2),
            new(-4,34,-18), new(-27,14,-18), new(-28,-9,-18),
            new(10,30,-38),new(-11,28,-38),new(-25,12,-38),
            new(6,-33,34), new(-18,-26,41),new(-31,-7,43)
        };
        const float Rim=.174f;
        static Vector3 WristOffset(Vector3 radial,Vector3 up,Vector3 axis,float slip)=>
            radial*(.04f+.014f*slip)-axis*(.063f+.040f*slip)-up*.022f;
        static Quaternion Palm(Vector3 radial,Vector3 up,Vector3 axis,float slip)=>
            Quaternion.LookRotation(axis-radial*(.13f-.12f*slip)+up*.20f,up);
        public float GripError {get;private set;}
        public Vector3 EyePoint=>(leftEye.position+rightEye.position)*.5f;
        public void FirstPerson(bool active){
            neckline.enabled=active;
            foreach(var r in face)r.shadowCastingMode=active?ShadowCastingMode.ShadowsOnly:ShadowCastingMode.On;
        }

        sealed class Limb {
            public Transform upper,joint,end;
            public float reach;
            public Quaternion alignment;
            public Limb(Transform a,Transform b,Transform c,Vector3 forward,Vector3 up){
                upper=a;joint=b;end=c;
                reach=Vector3.Distance(a.position,b.position)+Vector3.Distance(b.position,c.position);
                alignment=Quaternion.Inverse(Quaternion.LookRotation(forward,up))*end.rotation;
            }
            public void Solve(Vector3 target,Vector3 pole,Quaternion rotation,float forearmRoll=0){
                var axis=target-upper.position;
                float a=Vector3.Distance(upper.position,joint.position);
                float b=Vector3.Distance(joint.position,end.position);
                float d=Mathf.Clamp(axis.magnitude,Mathf.Abs(a-b)+.0001f,a+b-.0001f);
                float x=(a*a-b*b+d*d)/(2*d);
                var bend=Vector3.ProjectOnPlane(pole,axis).normalized;
                var dir=axis.normalized*x+bend*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
                upper.rotation=Quaternion.FromToRotation(joint.position-upper.position,dir)*upper.rotation;
                joint.rotation=Quaternion.FromToRotation(end.position-joint.position,target-joint.position)*joint.rotation;
                // Distribute pronation along the forearm instead of twisting the wrist alone.
                if(forearmRoll!=0)joint.rotation=Quaternion.AngleAxis(forearmRoll,end.position-joint.position)*joint.rotation;
                end.rotation=rotation*alignment;
            }
        }
        public void Bind(){
            bones=GetComponentsInChildren<Transform>().Where(t=>t!=transform).ToArray();
            rest=bones.Select(t=>t.localRotation).ToArray();
            gasRest=gasPedal.localRotation;brakeRest=brakePedal.localRotation;
            Initialize();
        }
        void Start(){
            Initialize();
            Animate(GetComponentInParent<M6Drive>());
        }
        void Restore(){
            for(int i=0;i<bones.Length;i++)bones[i].localRotation=rest[i];
        }
        void Initialize(){
            Restore();
            var map=bones.ToDictionary(t=>t.name);
            spine=map["Spine"];chest=map["Spine2"];neck=map["Neck"];head=map["Head"];
            leftEye=map["LeftEye"];rightEye=map["RightEye"];
            arms=new Limb[2];legs=new Limb[2];
            for(int i=0;i<2;i++){
                string s=i==0?"Left":"Right";
                Transform Part(string key)=>map[s+key];
                var wrist=Part("Hand");
                var knuckle=Part("HandMiddle1");
                var across=Part("HandIndex1").position-Part("HandPinky1").position;
                arms[i]=new Limb(Part("Arm"),Part("ForeArm"),wrist,knuckle.position-wrist.position,across);
                var ankle=Part("Foot");
                footLength[i]=(Part("ToeBase").position-ankle.position).magnitude;
                legs[i]=new Limb(Part("UpLeg"),Part("Leg"),ankle,Part("ToeBase").position-ankle.position,transform.parent.up);
                // Fit once in bind space. Each joint keeps its length and twist.
                Vector3 radial=Vector3.right*(i==0?-1:1);
                var basis=wrist.rotation*Quaternion.Inverse(arms[i].alignment)*
                    Quaternion.Inverse(Palm(radial,Vector3.up,Vector3.forward,0));
                var center=wrist.position-basis*WristOffset(radial,Vector3.up,Vector3.forward,0);
                int k=0;
                foreach(string digit in new[]{"Index","Middle","Ring","Pinky","Thumb"}){
                    for(int j=1;j<=3;j++){
                        var finger=Part("Hand"+digit+j);
                        var next=Part("Hand"+digit+(j+1));
                        var p=wrap[k]*.001f;
                        float radius=Rim+p.x;
                        float x=Mathf.Sqrt(radius*radius-p.z*p.z)-Rim;
                        var target=center+basis*(radial*x+Vector3.forward*p.y+Vector3.up*p.z);
                        fingerBones[i,k++]=System.Array.IndexOf(bones,finger);
                        finger.rotation=Quaternion.FromToRotation(next.position-finger.position,target-finger.position)*finger.rotation;
                    }
                }
            }
            grip=bones.Select(t=>t.localRotation).ToArray();
            resetBones=new[]{spine,chest,neck,head,leftEye,rightEye,arms[0].upper.parent,arms[1].upper.parent}
                .Concat(arms.Concat(legs).SelectMany(l=>new[]{l.upper,l.joint}))
                .Select(t=>System.Array.IndexOf(bones,t)).ToArray();
        }
        int[] resetBones;
        Quaternion[] grip;
        // Change the grip point on the moving rim. At both ends the palm has
        // the same angular speed as the wheel. The other hand carries the load.
        float HandAngle(float wheel,float side,out float fingers,out float lift){
            float t=Mathf.Abs(wheel),sign=Mathf.Sign(wheel);
            bool lower=side*sign>0;
            // Stagger the strokes so both hands can close before the load moves.
            // At full lock the lower hand stops well short of the other wrist.
            float start=lower?(t<186?46:186):(t<290?82:290);
            float end=lower?(t<186?78:286):(t<290?182:360);
            if(lower && t>360){start=370;end=427;}
            float u=Mathf.InverseLerp(start,end,t);
            float ramp=Mathf.Min(u,1-u);
            float travel=u*u*(3-2*u);
            // Lead the catch slightly on the unwind, without moving the support hand.
            travel+=direction*sign*.045f*16*u*u*(1-u)*(1-u);
            // Offsets accumulate independently on each side, in wheel degrees.
            float offset=lower
                ? (t<186?104*travel:Mathf.Lerp(104,312,travel))
                : (t<290?208*travel:Mathf.Lerp(208,360,travel));
            if(lower && t>360)offset=Mathf.Lerp(312,465,travel);
            // Unhook before moving the palm, settle thumb before curling the fingers.
            float phase=u+direction*sign*.055f*4*u*(1-u);
            fingers=motion*Mathf.SmoothStep(0,1,Mathf.Min(phase,1-phase)*4.6f);
            lift=motion*Mathf.SmoothStep(0,1,ramp*2.6f);
            if(fingers<.05f && lift<.05f && (side<0 || relax<.04f))Holding++;
            return sign*(t-offset);
        }
        public void Animate(M6Drive car){
            // Only reset animated ancestors. IK writes the wrists and finger poses below.
            for(int i=0;i<resetBones.Length;i++){
                int b=resetBones[i];bones[b].localRotation=grip[b];
            }
            var frame=car.transform;
            float dt=Application.isPlaying?Time.deltaTime:0;
            float speed=Application.isPlaying?car.Speed:0;
            float acceleration=Mathf.Clamp(car.Acceleration.z,-10,7);
            float smooth=1-Mathf.Exp(-7*dt);
            float breath=Application.isPlaying?Mathf.Sin(Time.time*1.65f):0;
            footShift=Mathf.MoveTowards(footShift,car.Brake>.02f || car.Launch?1:0,dt*7.8f);
            throttle=Mathf.MoveTowards(throttle,car.Throttle*(1-footShift),dt*10);
            braking=Mathf.MoveTowards(braking,(car.Launch?1:car.Brake)*footShift,dt*10);
            gasPedal.localRotation=gasRest*Quaternion.Euler(12*throttle,0,0);
            brakePedal.localRotation=brakeRest*Quaternion.Euler(-9*braking,0,0);
            float yawRate=car.Steer*speed;
            look=Mathf.Lerp(look,car.lamps.reverse?52:Mathf.Clamp(car.Steer*.5f+yawRate*.045f,-24,24),smooth);
            lean=Mathf.Lerp(lean,Mathf.Clamp(yawRate*.039f,-4,4),smooth);
            nod=Mathf.Lerp(nod,Mathf.Clamp(-acceleration*.38f,-1.7f,3.8f),smooth);
            float velocity=(car.WheelAngle-previousAngle)/Mathf.Max(dt,.001f);
            cruise=car.Relaxed && speed>5 && speed<34 && Mathf.Abs(velocity)<16 && Mathf.Abs(car.WheelAngle)<10 && car.Brake<.02f && car.Throttle<.7f && car.Impact<.01f?cruise+dt:0;
            float phase=cruise%17;
            relax=Mathf.MoveTowards(relax,phase>4.5f && phase<8?1:0,dt*(cruise>0?1.8f:6));
            previousAngle=car.WheelAngle;
            direction=Mathf.Lerp(direction,Mathf.Clamp(velocity/90,-1,1),1-Mathf.Exp(-14*dt));
            motion=Mathf.Lerp(motion,Mathf.Clamp01(Mathf.Abs(velocity)/58),1-Mathf.Exp(-dt*(Mathf.Abs(velocity)>20?22:9)));
            void Tilt(Transform t,float pitch,float yaw,float roll){
                t.rotation=frame.rotation*Quaternion.Euler(pitch,yaw,roll)*Quaternion.Inverse(frame.rotation)*t.rotation;
            }
            float reachLean=motion*1.6f;
            Tilt(spine,-16+nod+reachLean,0,lean);
            Tilt(chest,4+.48f*breath,look*.12f,0);
            Tilt(neck,10-reachLean,look*.36f,-lean*.42f);
            Tilt(head,4-nod*.55f+.33f*breath,look*.52f,-lean*.26f);
            Tilt(leftEye,0,look*.16f,0);Tilt(rightEye,0,look*.16f,0);
            GripError=FootError=0;
            Holding=0;
            for(int i=0;i<2;i++){
                float side=i==0?-1:1;
                var up=Vector3.Cross(Column,Vector3.right);
                float angle=HandAngle(car.WheelAngle,side,out float open,out float slip);
                var radial=Quaternion.AngleAxis(-angle,Column)*(Vector3.right*side);
                var tangent=Vector3.Cross(Column,radial)*side;
                var center=car.steering.position+frame.TransformDirection(radial*Rim);
                // Roll the whole grip around the leather section, keeping the finger
                // contacts on the rim while the wrist straightens near twelve o'clock.
                float lift=Vector3.Dot(radial,up);
                float high=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,1,lift));
                var roll=Quaternion.AngleAxis(side*(high*32-9*slip*(1-high)),tangent);
                var wrist=center+frame.TransformDirection(roll*WristOffset(radial,tangent,Column,slip));
                // Bring the far shoulder forward as the hand reaches over the top of the rim.
                var arm=arms[i];
                float extend=Vector3.Distance(arm.upper.position,wrist)-arm.reach+.039f;
                Tilt(arm.upper.parent,0,-side*Mathf.Clamp(extend*550,0,44),0);
                var hand=roll*Palm(radial,tangent,Column,slip);
                if(i==1 && relax>0){
                    float blend=Mathf.SmoothStep(0,1,relax);
                    wrist=Vector3.Lerp(wrist,frame.TransformPoint(-.161f,.606f,.228f),blend)
                        -frame.forward*(Mathf.Sin(blend*Mathf.PI)*.084f);
                    hand=Quaternion.Slerp(hand,Quaternion.Euler(22,-12,0),blend);
                    open=Mathf.Max(open,Mathf.Clamp01(relax*4));
                }
                arm.Solve(wrist,frame.TransformDirection(new Vector3(side*(.58f+.23f*slip+.15f*lift),-1+.15f*lift,-.31f-.12f*slip)),
                    frame.rotation*hand,-angle*.54f);
                for(int j=0;j<15;j++){
                    int bone=fingerBones[i,j];
                    float loosen=Mathf.SmoothStep(0,1,open*(j>=12?1.26f:1.04f-.06f*(j/3)))*(j>=12?.57f:.52f-.04f*(j%3));
                    bones[bone].localRotation=Quaternion.Slerp(grip[bone],rest[bone],loosen);
                }
                GripError=Mathf.Max(GripError,Vector3.Distance(wrist,arms[i].end.position));
                var contact=i==0?footRest.TransformPoint(0,0,-.013f):
                    Vector3.Lerp(gasPedal.TransformPoint(0,.069f,.019f),brakePedal.TransformPoint(.041f,-.225f,-.118f),footShift)
                    +frame.TransformDirection(0,.024f,-.045f)*Mathf.Sin(footShift*Mathf.PI);
                var shoe=frame.rotation*Quaternion.Euler(i==0?-34:-32+10*throttle-12*footShift+6*braking,side*3,0);
                var ankle=contact-shoe*new Vector3(0,-.036f,footLength[i]+.054f);
                legs[i].Solve(ankle,frame.TransformDirection(new Vector3(side*.28f,1,0)),shoe);
                FootError=Mathf.Max(FootError,Vector3.Distance(ankle,legs[i].end.position));
            }
        }
    }
}
