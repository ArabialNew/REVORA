using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Revora {
    public sealed partial class M6Drive {
        public bool G90=>true;
        public Shader glassShader,mirrorShader;
        public bool Wipers,HighBeam;
        public float TractionCut=>1-traction;
        public float Charge {get;private set;}=1;
        public float Electric {get;private set;}
        public int Paint {get;private set;}
        public static readonly string[] PaintNames={"Storm Bay","Brooklyn","Pure White"};
        readonly Color[] paints={new(.26f,.39f,.53f),new(.43f,.45f,.48f),new(.94f,.96f,1)};
        readonly Color32[] caliperColors={new(0,157,255,255),new(176,12,209,255),new(127,142,27,255)};
        readonly Texture2D[] plates=new Texture2D[3];
        Transform shell;
        readonly Transform[] parts=new Transform[16];
        readonly AnimationCurve[] curves=new AnimationCurve[4];
        readonly Dictionary<string,Material> finishes=new();
        readonly List<Mesh> geometry=new();
        readonly Vector3[] mounts=new Vector3[16];
        readonly List<(int part,string mode,string texture)> surfaces=new();
        float wipePhase;
        float exhaustPulse,previousPedal;
        int previousGear;
        Renderer flames;
        Material jets;
        Material enamel;
        Material instruments,sportDisplay;
        static readonly int Meters=Shader.PropertyToID("_Meters"),Energy=Shader.PropertyToID("_Energy");
        public void Repaint(int index){
            Paint=(index+paints.Length)%paints.Length;
            if(enamel)enamel.SetColor("_Tone",paints[Paint]);
            foreach(var m in finishes.Values){
                if(m.name=="caliper" || m.name.StartsWith("painted_metal"))m.SetColor("_Tone",caliperColors[Paint]);
                if(m.name=="EXT_Plate" || m.name=="EXT_PLATE")m.SetTexture("_MainTex",plates[Paint]);
            }
        }
        Material Finish(string mode,string tex){
            string key=mode+"|"+tex;
            if(finishes.TryGetValue(key,out var existing))return existing;
            bool glass=mode=="Windows" || mode=="Tinted";
            var shader=glass?glassShader:mode=="mirrors"?mirrorShader:Resources.Load<Shader>(mode=="Screen"?"G90/Instruments":"G90/Pearl");
            var m=new Material(shader){name=mode};
            finishes.Add(key,m);
            if(glass){m.SetFloat("_Tint",mode=="Tinted"?.69f:.22f);return m;}
            if(mode=="mirrors")return m;
            m.SetTexture("_MainTex",Resources.Load<Texture2D>("G90/"+tex));
            if(mode=="Screen"){
                m.SetTexture("_Characters",Resources.Load<Texture2D>("G90/Characters"));
                if(tex=="T45")instruments=m;
                else{sportDisplay=m;m.SetFloat("_CenterScreen",1);}
                return m;
            }
            Color tone=Color.white;
            float gloss=.13f,lit=0;
            if(mode=="CarPaint"){enamel=m;tone=paints[Paint];gloss=1;}
            else if(mode=="Switches")lit=.17f;
            else if(mode=="int_light_polosa")lit=2.2f;
            else if(mode.Contains("chrome") || mode.Contains("silver")){gloss=.63f;tone=Color.white*.46f;}
            else if(mode=="black_int" || mode=="CSR2_InteriorA" || mode=="int_misc" || mode=="roof" || mode=="black_gloss_int"){
                tone=new Color(.27f,.31f,.38f);gloss=.065f;
            }
            else if(mode.Contains("carbon") || mode.Contains("gloss"))gloss=.46f;
            else if(mode.Contains("leather") || mode=="CSR2_InteriorTillingColourZone"){
                tone=mode=="leather_color"?new Color(.72f,.125f,.065f):new Color(.22f,.24f,.28f);
                gloss=.045f;
            }
            else if(mode=="caliper" || mode.StartsWith("painted_metal")){
                tone=new Color(.025f,.24f,1);gloss=.4f;
            }
            else if(mode=="Material #25")gloss=.018f;
            else if(VehicleLights.IsLamp(mode))gloss=.26f;
            m.SetColor("_Tone",tone);
            m.SetFloat("_Gloss",gloss);
            m.SetFloat("_Lit",lit);
            return m;
        }
        static BinaryReader Bank(string name){
            var asset=Resources.Load<TextAsset>("G90/"+name);
            var stream=new MemoryStream(asset.bytes);
            Resources.UnloadAsset(asset);
            return new BinaryReader(stream);
        }
        void LoadG90(){
            using var drive=Bank("Drive");
            for(int j=0;j<4;j++){
                curves[j]=new AnimationCurve();
                int count=drive.ReadInt32();
                for(int i=0;i<count;i++)curves[j].AddKey(drive.ReadSingle(),drive.ReadSingle());
            }
            shell=new GameObject("BMW M5 G90 • Extremor").transform;
            shell.SetParent(transform,false);
            // Retain the small part table so joining a drive doesn't reread
            // the entire vertex bank for each remote M5.
            using var b=Source==null?Bank("Body"):null;
            for(int i=0;i<parts.Length;i++){
                parts[i]=i switch {13=>driver.gasPedal,14=>driver.brakePedal,15=>driver.footRest,_=>new GameObject("G90."+i).transform};
                if(i<13)parts[i].SetParent(shell,false);
                mounts[i]=Source!=null?Source.mounts[i]:new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                parts[i].localPosition=mounts[i];
            }
            int groups=Source!=null?Source.surfaces.Count:b.ReadInt32();
            for(int i=0;i<groups;i++){
                int part;string mode,tex;
                Mesh mesh;
                if(Source!=null){
                    mesh=Source.geometry[i];
                    (part,mode,tex)=Source.surfaces[i];
                }else{
                part=b.ReadByte();int a=b.ReadByte(),t=b.ReadByte();
                mode=new string(b.ReadChars(a));tex=new string(b.ReadChars(t));
                surfaces.Add((part,mode,tex));
                int vertices=b.ReadInt32(),indices=b.ReadInt32();
                mesh=new Mesh{name=mode};
                mesh.SetVertexBufferParams(vertices,new VertexAttributeDescriptor(VertexAttribute.Position),
                    new VertexAttributeDescriptor(VertexAttribute.Normal),new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
                var bytes=b.ReadBytes(vertices*32);
                mesh.SetVertexBufferData(bytes,0,0,bytes.Length);
                mesh.SetIndexBufferParams(indices,IndexFormat.UInt32);
                var faces=new int[indices];
                System.Buffer.BlockCopy(b.ReadBytes(indices*4),0,faces,0,indices*4);
                mesh.SetIndexBufferData(faces,0,0,indices);
                mesh.subMeshCount=1;
                mesh.SetSubMesh(0,new SubMeshDescriptor(0,indices));
                mesh.RecalculateBounds();mesh.UploadMeshData(true);
                geometry.Add(mesh);
                }
                var go=new GameObject(mode){layer=Source!=null?12:mode=="mirrors"?9:8};
                go.transform.SetParent(parts[part],false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=go.AddComponent<MeshRenderer>();
                r.sharedMaterial=Finish(mode,tex);
                r.shadowCastingMode=mode=="CarPaint" || mode=="Material #25" || mode=="black_ext"?ShadowCastingMode.On:ShadowCastingMode.Off;
                r.lightProbeUsage=LightProbeUsage.Off;
                r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
            jets=new Material(Resources.Load<Shader>("G90/Afterfire"));
            finishes.Add("Afterfire",jets);
            var fire=new GameObject("Four outlets"){layer=8};
            fire.transform.SetParent(parts[12],false);
            var quad=new Mesh();
            var points=new Vector3[16];
            var uv=new Vector2[16];
            var triangles=new int[24];
            for(int i=0;i<4;i++){
                int k=i*4;
                for(int j=0;j<4;j++){
                    float x=(i<2?-1:1)*((i&1)==0?.48f:.602f);
                    uv[k+j]=new Vector2((j&1)*2-1,j/2);
                    points[k+j]=new Vector3(x+uv[k+j].x*.046f,-.07f,-.21f-.29f*uv[k+j].y);
                }
                new[]{k,k+1,k+2,k+2,k+1,k+3}.CopyTo(triangles,i*6);
            }
            quad.vertices=points;quad.uv=uv;quad.triangles=triangles;
            geometry.Add(quad);
            fire.AddComponent<MeshFilter>().sharedMesh=quad;
            flames=fire.AddComponent<MeshRenderer>();
            flames.sharedMaterial=jets;flames.enabled=false;
            for(int i=0;i<plates.Length;i++)plates[i]=Resources.Load<Texture2D>("G90/Plate"+i);
            Repaint(Paint);
            lamps.Bind();
        }
        void OnDestroy(){
            if(Blueprint)Destroy(Blueprint.transform.parent.gameObject);
            foreach(var m in finishes.Values)Destroy(m);
            foreach(var mesh in geometry)Destroy(mesh);
        }
        void Assemble(){
            LoadG90();
            driver.transform.localPosition+=new Vector3(.002f,.056f,.008f);
            steering=parts[1];
            rims=new[]{parts[2],parts[3],parts[4],parts[5]};
            calipers=new[]{parts[6],parts[7],parts[8],parts[9]};
            Shader.SetGlobalFloat("_G90",1);
        }
        float HybridTorque(float rolling,float dt){
            // AC stores the naturally aspirated curve separately from both wastegates.
            float pressure=.898f*boost*Mathf.Min(1,Mathf.Pow(Rpm/1800,2));
            float ice=curves[0].Evaluate(Rpm)*(1+2*pressure);
            float assist=Mathf.Min(curves[2].Evaluate(Rpm),curves[1].Evaluate(rolling)*.16f);
            assist=Mathf.Min(assist,Mathf.Min(894-ice,5105000/Rpm-ice));
            assist=Mathf.Max(0,assist)*Mathf.Clamp01(Charge*40);
            float regen=curves[3].Evaluate(Rpm)*(1+Brake*3)*Mathf.InverseLerp(30,180,rolling)*(1-Throttle);
            Electric=(Gear>0?assist*Throttle:0)-regen;
            Charge=Mathf.Clamp01(Charge-Electric*Rpm*.10472f*dt*(Electric>0?1.08f:.78f)/67000000);
            return ice+(Gear>0?assist:0);
        }
        void UpdateDisplays(){
            int signals=lamps.Flash?(lamps.leftIndicator?1:0)|(lamps.rightIndicator?2:0):0;
            var energy=new Vector4(Throttle,Brake,Charge,signals);
            instruments.SetVector(Meters,new Vector4(DisplayKmh,Rpm,Gear,Manual?1:0));
            instruments.SetVector(Energy,energy);
            sportDisplay.SetVector(Energy,energy);
        }
        void AccessoryMotion(){
            if(previousPedal>.55f && Throttle<.12f && Rpm>3500)exhaustPulse=.34f;
            if(Gear>previousGear && previousGear>0 && Throttle>.65f && Rpm>5400)exhaustPulse=.13f;
            previousGear=Gear;previousPedal=Throttle;
            exhaustPulse=Mathf.Max(0,exhaustPulse-Time.deltaTime);
            flames.enabled=exhaustPulse>0;
            if(flames.enabled)jets.SetFloat("_Burst",Mathf.Min(1,exhaustPulse*10));
            if(Remote==null)Shader.SetGlobalFloat("_WipePhase",wipePhase);
            if(Wipers || wipePhase>0){
                wipePhase+=Time.deltaTime*.81f;
                if(wipePhase>=1)wipePhase=Wipers?wipePhase-1:0;
                float sweep=1-Mathf.Cos(wipePhase*2*Mathf.PI);
                for(int i=10;i<=11;i++)parts[i].localRotation=Quaternion.AngleAxis(sweep*(i==10?38:43.6f),new Vector3(0,1,1));
            }
            parts[12].localPosition=new Vector3(0,.36f+Mathf.Sin(Time.time*81)*(.0007f+.0013f*Throttle),-2.28f);
        }
    }
}
