using UnityEngine;
using static UnityEngine.Mathf;

namespace Revora {
    // Power is combined metric horsepower at the crank. The battery, gearbox,
    // wheel torque split and the traction controller still have their own limits.
    public sealed class M5Setup {
        static readonly string[] Stages={"Сток","Stage 1","Stage 2","Stage 3","Свой"};
        static readonly int[] Power={727,900,1100,1300};
        static readonly int[] Bottom={100,103,106,108};
        static readonly int[] Pedal={100,110,120,130};
        static readonly int[] Limit={313,350,380,410};
        static readonly string[] Tyres={"Сток","Спорт","Полуслик","Слик","Дождевая","Дрифт"};
        static readonly string[] Notes={
            "Дорожный баланс в любую погоду.",
            "Быстрая реакция на руль, хороший зацеп на сухом.",
            "Сильный зацеп на сухом. Осторожнее в лужах.",
            "Максимум сцепления на сухом, слабый отвод воды.",
            "Лучше держит мокрый асфальт и глубокую воду.",
            "Плавный срыв задней оси и управляемое скольжение."
        };
        // Dry grip, rain grip, standing water loss, peak slip, residual grip.
        static readonly float[] Dry={1,1.08f,1.16f,1.25f,.954f,.99f};
        static readonly float[] Rain={.904f,.934f,.846f,.655f,1.014f,.865f};
        static readonly float[] Pool={.095f,.102f,.172f,.284f,.036f,.105f};
        static readonly float[] Peak={1,.95f,.89f,.83f,1.05f,1.14f};
        static readonly float[] Slide={.88f,.86f,.83f,.78f,.9f,.93f};
        public int Stage {get;private set;}
        public int Compound {get;private set;}
        public int BrakeForce {get;private set;}=100;
        public int BrakeEfficiency {get;private set;}=100;
        public int FrontBias {get;private set;}=60;
        int power,bottom,pedal,limit;
        internal int SessionLimit=1500;
        public int Hp=>Min(SessionLimit,Stage==4?power:Power[Stage]);
        internal void Apply(CarSpec spec){
            Stage=4;power=spec.hp;bottom=spec.low;pedal=spec.response;limit=spec.top;
            Compound=spec.tyre;BrakeForce=spec.force;BrakeEfficiency=spec.efficiency;FrontBias=spec.bias;
        }
        public int Low=>Stage==4?bottom:Bottom[Stage];
        public int Response=>Stage==4?pedal:Pedal[Stage];
        public int Top=>Stage==4?limit:Limit[Stage];
        public string Description=>Notes[Compound];
        public string Label(int i)=>i switch {
            0=>Stages[Stage],1=>Hp+" л.с.",2=>Low+" %",3=>Response+" %",
            4=>Top+" км/ч",5=>Tyres[Compound],6=>BrakeForce+" %   ›",_=>""
        };
        public string BrakeLabel(int i)=>i switch {
            0=>BrakeForce+" %",1=>BrakeEfficiency+" %",2=>FrontBias+" %",_=>""
        };
        public void Load(){
            Stage=Prefs.Get("TuneStage",0,4);Compound=Prefs.Get("Tyres",0,5);
            power=Max(727,Prefs.Get("TuneHp",1000,1500));
            bottom=Max(65,Prefs.Get("TuneLow",100,135));
            pedal=Max(65,Prefs.Get("TunePedal",100,155));
            limit=Max(200,Prefs.Get("TuneLimit",360,450));
            BrakeForce=Max(60,Prefs.Get("BrakeForce",100,140));
            BrakeEfficiency=Max(70,Prefs.Get("BrakeEfficiency",100,130));
            FrontBias=Max(52,Prefs.Get("BrakeBias",60,72));
            if(M6View.Benchmark)Restore();
        }
        public void Restore(){
            Stage=Compound=0;
            Prefs.Put("TuneStage",0);Prefs.Put("Tyres",0);
            ChangeBrake(3,0);
        }
        public void ChangeBrake(int row,int dir){
            int d=dir<0?-1:1;
            switch(row){
                case 0:BrakeForce=Clamp(BrakeForce+d*5,60,140);break;
                case 1:BrakeEfficiency=Clamp(BrakeEfficiency+d*5,70,130);break;
                case 2:FrontBias=Clamp(FrontBias+d,52,72);break;
                case 3:BrakeForce=BrakeEfficiency=100;FrontBias=60;break;
            }
            Prefs.Put("BrakeForce",BrakeForce);Prefs.Put("BrakeEfficiency",BrakeEfficiency);
            Prefs.Put("BrakeBias",FrontBias);
        }
        // Pressure sets the torque available at all speeds. Pad efficiency
        // changes its high-speed bite; the final few metres stay progressive.
        public float BrakeTorque(float pedal,float speed){
            float pads=Lerp(1,BrakeEfficiency*.01f,InverseLerp(6,27,speed));
            return 5125*pedal*(BrakeForce*.01f)*pads;
        }
        public void Change(int row,int dir){
            int d=dir<0?-1:1;
            if(row==0)Stage=(Stage+d+Stages.Length)%Stages.Length;
            if(row==5)Compound=(Compound+d+Tyres.Length)%Tyres.Length;
            if(row is >=1 and <=4){
                if(Stage!=4){
                    power=Hp;bottom=Low;pedal=Response;limit=Top;Stage=4;
                }
                int Step(int x,int step,int min,int max)=>Clamp((d>0?x/step+1:(x-1)/step)*step,min,max);
                if(row==1)power=Step(power,10,727,1500);
                if(row==2)bottom=Step(bottom,5,65,135);
                if(row==3)pedal=Step(pedal,5,65,155);
                if(row==4)limit=Step(limit,5,200,450);
                Prefs.Put("TuneHp",power);Prefs.Put("TuneLow",bottom);
                Prefs.Put("TunePedal",pedal);Prefs.Put("TuneLimit",limit);
            }
            Prefs.Put("TuneStage",Stage);Prefs.Put("Tyres",Compound);
        }
        public float Torque(float stock,float rpm,float boost){
            if(Stage==0)return stock;
            float low=1-SmoothStep(0,1,InverseLerp(1800,4900,rpm));
            float gain=Hp/727f*Lerp(1,Low*.01f,low);
            float requested=stock*Lerp(1,gain,Clamp01(.17f+boost*.83f));
            return Min(requested,Hp*7023.5f/Max(900,rpm));
        }
        public float Grip(bool rear,float wet,float water,float speed){
            int t=Compound;
            float mu=Lerp(Dry[t],Rain[t],wet)*(1-Pool[t]*water*InverseLerp(7,46,speed));
            return rear && t==5?mu*.77f:mu;
        }
        public void Shape(ref WheelFrictionCurve lat,ref WheelFrictionCurve lon){
            lat.extremumSlip=.18f*Peak[Compound];lon.extremumSlip=.265f*Peak[Compound];
            lat.asymptoteSlip=.58f*Peak[Compound];lon.asymptoteSlip=.86f*Peak[Compound];
            lat.asymptoteValue=Slide[Compound];lon.asymptoteValue=Slide[Compound]-.01f;
        }
    }
}
