using System;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Revora {
public partial class ForestPass {
    public const int Length=4800;
    public static float Center(float z){z=Max(0,z-54);z=z<18?z*z/36:z-9;return 12*Sin(z*.012f)+6*Sin(z*.023f-1.8f)+3*Sin(z*.034f+1.2f);}
    public static float Heading(float z)=>Atan((Center(z+1)-Center(z-1))*.5f);
    public static float Rise(float z){z+=283;return 3.7f*Sin(z*.015f-.65f)+1.21f*Sin(z*.031f)+.28f*Sin(z*.067f);}
    public static float Surface(float x,float z){
        float a=Abs(x-Center(z));
        float bump=.0024f*Sin(z*1.23f+x*.26f)+.0016f*Sin(z*2.85f-x*.53f)+.001f*Sin(z*4.15f+x*2.7f);
        // A level lay-by for inspection, with a continuous vertical curve back to the pass.
        float grade=SmoothStep(0,1,(Abs(z-15)-7)/35);
        float y=Lerp(Rise(15),Rise(z),grade)-.0036f*Min(a*a,15)+bump*Lerp(.25f,1,grade);
        if(a>3.85f)y+=Min(1,(a-3.85f)*1.1f)*(-.048f+.012f*Sin(z*3+x*4)+.012f*Sin(z*2+x*3));
        if(a>5.3f)y+=(a-5.3f)*(.056f+.108f*Sin(z*.047f+x*.038f))+.21f*Min(1,(a-5.3f)*.53f)*Sin(z*.25f+x*.62f);
        if(a>28)y+=Min(38,(a-28)*.42f)*(.66f+.43f*Sin(z*.038f+x*.029f)+.17f*Cos(z*.083f+x*.064f));
        return y;
    }
    class Batch {
        public List<Vector3> p=new(); public List<Vector3> n=new(); public List<Color32> c=new(); public List<Vector2> uv=new(); public List<int> idx=new();
        public void V(Vector3 a,Vector3 normal,Color color,float u=0,float v=0){
            p.Add(a); n.Add(normal);c.Add(color);uv.Add(new Vector2(u,v));
        }
        public void Link(int a,int b,int d,int e){
            idx.Add(a);idx.Add(b);idx.Add(d);idx.Add(d);idx.Add(b);idx.Add(e);
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 d,Vector3 e,Color color,Vector3 normal,Rect tex=default,float shade=1){
            int k=p.Count;
            V(a,normal,color*shade,tex.xMin,tex.yMin);V(b,normal,color*shade,tex.xMax,tex.yMin);
            V(d,normal,color,tex.xMin,tex.yMax);V(e,normal,color,tex.xMax,tex.yMax);Link(k,k+1,k+2,k+3);
        }
        public void Tube(Vector3 a,Vector3 b,float r,float top,Color color,int sides=6,float tile=0){
            Vector3 axis=b-a, u=Vector3.Cross(axis,Abs(axis.y)>.9f*axis.magnitude?Vector3.forward:Vector3.up).normalized, v=Vector3.Cross(axis.normalized,u);
            for(int i=0;i<=sides;i++){
                float t=(float)i/sides;var n=u*Cos(t*PI*2)+v*Sin(t*PI*2);int k=p.Count;
                V(a+n*r,n,color*.81f,t,0);V(b+n*top,n,color,t,tile);
                if(i>0)Link(k-2,k,k-1,k+1);
            }
        }
        public Breakable.Batch Finish(GameObject go,Material mat,int id){
            var o=new GameObject(mat.name);o.transform.SetParent(go.transform,false);
            var mesh=new Mesh{name=mat.name,indexFormat=p.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetColors(c);mesh.SetUVs(0,uv);mesh.SetTriangles(idx,0);
            if(id==0||id==1){
                // The indexed strips already share vertices and contain no
                // degenerate faces. Skip the redundant weld and cleanup.
                o.layer=10;
                var collider=o.AddComponent<MeshCollider>();
                collider.cookingOptions=MeshColliderCookingOptions.UseFastMidphase|MeshColliderCookingOptions.CookForFasterSimulation;
                collider.sharedMesh=mesh;
            }
            var breakable=id==7 || id==9?new Breakable.Batch(mesh,idx,p,n,uv,c):null;
            // PhysX recooks these two meshes when the pass is enabled again
            // after a highway drive. Keep their source buffers for that call.
            mesh.UploadMeshData(id>1 && breakable==null);
            o.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=o.AddComponent<MeshRenderer>();mr.sharedMaterial=mat;
            mr.shadowCastingMode=id==2||id==3||id==8?ShadowCastingMode.TwoSided:ShadowCastingMode.Off;
            p.Clear();n.Clear();idx.Clear();uv.Clear();c.Clear();
            return breakable;
        }
    }
    readonly GameObject parent;
    public WetRoad Reflection {get;}
    readonly BreakBurst burst;
    readonly Batch stems=new();
    public void Show(bool value)=>parent.SetActive(value);
    readonly Material[] mats;
    readonly Dictionary<int,GameObject> chunks=new();
    public static Material Mat(string name,float mode,string tex=null,string mask=null,string extra=null){
        var m=new Material(Resources.Load<Shader>("Ridge/Ridge")){name=name};
        m.SetFloat("_Mode",mode);
        if(tex!=null)m.SetTexture("_MainTex",Resources.Load<Texture2D>("Ridge/"+tex));
        if(mask!=null)m.SetTexture("_Mask",Resources.Load<Texture2D>("Ridge/"+mask));
        if(extra!=null)m.SetTexture("_Extra",Resources.Load<Texture2D>("Ridge/"+extra));
        return m;
    }
    readonly bool walking;
    public ForestPass(bool walking=false){
        this.walking=walking;
        parent=new GameObject("Кедровый перевал • 4.8 км");
        burst=parent.AddComponent<BreakBurst>();
        mats=new[]{Mat("Асфальт",1,"Asphalt",null,"AsphaltNormal"),Mat("Грунт",2,"Forest",null,"Grass"),
          Mat("Кора",4,"Bark"),Mat("Крона",3,"fir_tree_01-twig_diff","fir_tree_01-twig_alpha"),
          Mat("Обочина",5),Mat("Папоротник",3,"fern_02-Diffuse","fern_02-Alpha"),Mat("Травы",5.5f),Mat("Кустарник",3,"shrub_02-Diffuse","shrub_02-Alpha"),Mat("Оцинкованная сталь",7)};
        // Draw road and soil before foliage; reject hidden pixels behind the car first.
        mats[0].EnableKeyword("ROAD_SURFACE");
        Reflection=new WetRoad(parent.transform,mats[0],false);
        foreach(var tex in new[]{mats[0].mainTexture,mats[0].GetTexture("_Extra")}){
            if(!tex)continue; // Null graphics device in standalone network tests.
            tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=12;
        }
        mats[0].renderQueue=2005;
        mats[1].renderQueue=2010;
        foreach(int i in new[]{3,5,7}){
            mats[i].EnableKeyword("RIDGE_FOLIAGE");
            mats[i].renderQueue=2450;
        }
    }
    const int Step=44;
    public static Vector3 Lamp(int cell){
        float z=cell*Step+20;
        return P(cell%2==0?4.95f:-4.95f,z)+Up*6.15f+Right*(cell%2==0?-2.65f:2.65f);
    }
    void StreetLight(int cell){
        var bulb=Lamp(cell);
        float side=cell%2==0?1:-1;
        var foot=P(4.95f*side,bulb.z);
        var top=foot+Up*5.87f;
        var steel=new Color(.32f,.38f,.44f);
        prop.Tube(foot-Up*.1f,top,.096f,.051f,steel,8);
        prop.Tube(foot,foot+Up*.75f,.15f,.12f,steel,8);
        prop.Tube(top,bulb+Up*.085f,.056f,.044f,steel);
        prop.Tube(top-Up*.65f,Vector3.Lerp(top,bulb,.38f),.024f,.024f,steel);
        prop.Tube(bulb-Right*.43f+Up*.08f,bulb+Right*.43f+Up*.08f,.116f,.116f,steel,8);
        // UV 8 marks the luminous diffuser in the roadside batch.
        prop.Tube(bulb-Right*.39f-Up*.022f,bulb+Right*.39f-Up*.022f,.068f,.068f,Color.white,6,8);
        Obstacle(foot,foot,.12f,6);
    }
    int current=-100;
    IEnumerator<int> work;
    float lastZ;
    public bool Streaming=>work!=null;

    public void Follow(float z){
        int cell=FloorToInt(z/Step);
        float travel=Abs(z-lastZ);lastZ=z;
        if(current==cell){
            // A sector needs fewer than 44 slices. At high speed or low FPS
            // keep up with distance travelled rather than finishing in a burst.
            int slices=Max(1,CeilToInt(travel));
            while(work!=null && slices-- > 0)if(!work.MoveNext())work=null;
            return;
        }
        if(work!=null){while(work.MoveNext()){} work=null;}
        bool preload=Abs(current-cell)!=1;current=cell;
        int min=cell-(walking?3:1),max=cell+3;
        int[] keys=new int[chunks.Count];chunks.Keys.CopyTo(keys,0);
        foreach(int k in keys)if(k>=min&&k<=max){
            var tr=chunks[k].transform;
            for(int j=0;j<tr.childCount;j++)
                tr.GetChild(j).gameObject.SetActive(j<=4 || j>=7 || Abs(k-cell)<=1);
        }
        foreach(int k in keys)if(k<min||k>max){
            foreach(var f in chunks[k].GetComponentsInChildren<MeshFilter>(true))
                if(f.transform.parent==chunks[k].transform)UnityEngine.Object.Destroy(f.sharedMesh);
            chunks[k].SetActive(false);
            UnityEngine.Object.Destroy(chunks[k]);chunks.Remove(k);blocks.Remove(k);
        }
        for(int k=min;k<=max;k++)if(!chunks.ContainsKey(k)){
            var gen=Generate(k);
            if(preload || (k!=max && k!=min)){while(gen.MoveNext()){}}
            else work=gen;
        }
    }
    static Vector3 P(float d,float z){float x=Center(z)+d;return new Vector3(x,Surface(x,z),z);}
    static readonly Vector3 Up=Vector3.up,Right=Vector3.right,Fwd=Vector3.forward;
    Batch road=new(), dirt=new(), wood=new(), leaf=new(), prop=new(), fern=new(), grass=new(), shrub=new();
    System.Random rnd;
    float R(float a=0,float b=1)=>a+(b-a)*(float)rnd.NextDouble();
    Vector3 Dir(float t)=>new Vector3(Cos(t),0,Sin(t));
    IEnumerable<int> Strip(Batch batch,int start,float[] offsets,int count,bool paved){
        for(int j=0;j<=count;j++){
            float z=start+(float)j/count*Step;
            for(int k=0;k<offsets.Length;k++){
                float d=offsets[k];var a=P(d,z);
                float u=Abs(d);
                Color c=Color.white;
                if(!paved){
                    float s=.67f+PerlinNoise(a.x*.19f,z*.24f)*.38f;
                    c=new Color(s*.93f,s,s*.89f,Clamp01((u-4.37f)*1.4f+.22f*Sin(z*1.52f)));
                }
                Vector3 n=Vector3.Cross(P(d,z+.08f)-P(d,z-.08f),P(d+.1f,z)-P(d-.1f,z)).normalized;
                int i=batch.p.Count;
                batch.V(a,n,c,paved?d:a.x*.28f,paved?z:z*.28f);
                if(j>0&&k>0){
                    // The left shoulder runs outwards in -X. Wheel rays need upward faces.
                    if(offsets[1]<offsets[0])batch.Link(i-offsets.Length-1,i-offsets.Length,i-1,i);
                    else batch.Link(i-offsets.Length-1,i-1,i-offsets.Length,i);
                }
            }
            if(j>0 && j%44==0)yield return 0;
        }
    }
    static readonly Rect twig=new Rect(.291f,.215f,.352f,.386f);
    static readonly Rect small=new Rect(.65f,.62f,.321f,.36f);
    static readonly Rect frond=new Rect(.31f,.23f,.157f,.749f);
    void Fir(Vector3 p,float h,bool close){
        float rad=h*R(.0095f,.0145f);
        if(walking && h>1.4f)Obstacle(p,p,rad,h);
        wood.Tube(p-Up*.42f,p+Up*h,rad,.023f,new Color(.96f,.90f,.82f)*R(.77f,1),close?9:5,h*.45f);
        float clear=h<5?R(.01f,.18f):R(.08f,.42f);
        float width=h<5?R(.34f,.59f)*h:R(.145f,.237f)*h;
        Color shade=Color.Lerp(new Color(.55f,.81f,.64f),new Color(.98f,.94f,.65f),R());
        int layers=close?10:(h<5?4:6);
        for(int j=0;j<layers;j++){
            float t=(float)j/layers;
            float y=h*Lerp(clear,1,t), w=width*Pow(1-t,.73f);
            Vector3 start=p+Up*y;
            int branches=close?6:5;
            float az=j*2.31f+R();
            for(int k=0;k<branches;k++){
                Vector3 d=Dir(az+6.283f*k/branches+R(-.24f,.24f)),side=Vector3.Cross(Up,d);
                float len=w*R(.77f,1.21f);
                Vector3 end=start+len*d+Up*(R(-.26f,.09f)*len+h*.032f*t);
                Color c=shade*(R(.69f,.99f)+.12f*t);
                if(close&&j<4)wood.Tube(start,end,.018f,.004f,new Color(.56f,.6f,.47f),3,1);
                Vector3 spread=side*(len*.68f)+Up*R(-.16f,.16f)*len;
                Vector3 bend=(end-start).normalized;
                var norm=(d+Up*.55f).normalized;
                leaf.Quad(start-spread,start+spread,end-spread,end+spread,c,norm,twig,.57f);
                float s=.48f*len;
                Vector3 lift=Up*Max(h*.027f,s);
                leaf.Quad(start-lift,start+lift,end-lift,end+lift,c,norm,twig,.66f);
                if(close && j<7){
                    var tip=Vector3.Lerp(start,end,.79f);
                    var q=tip-Up*(s*.47f);
                    leaf.Quad(q-side*s,q+side*s,q-side*s+Up*s*1.36f,q+side*s+Up*s*1.36f,c,norm,small,.63f);
                }
            }
        }
        for(int i=0;i<3;i++){
            var w=Dir(i*1.0472f)*h*.046f;var t=p+Up*(h*1.025f);
            leaf.Quad(t-w-Up*h*.145f,t+w-Up*h*.145f,t-w,t+w,shade,Up,small,.72f);
        }
        if(close)for(int i=0;i<6;i++){
            Vector3 a=p+Up*h*R(.06f,clear);
            wood.Tube(a,a+Dir(R(0,6.28f))*R(.13f,.83f)-Up*.18f,.034f,.009f,Color.gray,4,1);
        }
    }
    IEnumerator<int> Generate(int id){
        rnd=new System.Random(32461+id*137);
        blocks[id]=new List<Barrier>();building=id;
        var go=new GameObject("Участок "+id);chunks[id]=go;go.transform.SetParent(parent.transform);
        int start=id*Step;
        var loose=new List<Breakable.Piece>(32);
        StreetLight(id);
        var asphalt=new[]{-3.85f,-3.4f,-2.6f,-1.9f,-1.2f,-.6f,0,.6f,1.2f,1.9f,2.6f,3.4f,3.85f};
        foreach(int slice in Strip(road,start,asphalt,176,true))yield return slice;
        for(int s=-1;s<=1;s+=2){
            var verge=new[]{s*3.85f,s*4.14f,s*4.44f,s*4.9f,s*5.35f,s*6,s*7,s*8,s*9,s*11,s*14,s*18,s*23,s*30,s*41,s*60,s*90,s*150,s*230};
            foreach(int slice in Strip(dirt,start,verge,176,false))yield return slice;
            for(int j=0;j<48;j++){
                float d=6.3f+(j%6)*R(3.8f,6.9f)+R(0,2.9f), z=start+R(0,Step);
                var p=P(s*d,z);
                Fir(p,R(8,23)*(d<10?.83f:1),d<14);
                if(j%12==11)yield return 0;
            }
            for(int i=0;i<15;i++){
                var p=P(s*R(4.92f,15.5f),start+R(0,Step))-.05f*Up;
                float h=R(.88f,3.8f);Fir(p,h,false);
                if(i%14==13)yield return 0;
            }
            for(int i=0;i<14;i++){
                float z=start+R(0,Step);
                var p=P(s*(i<3 && !HasRail(id,s)?R(4.67f,5.2f):R(5.5f,13)),z)-Up*.06f;
                float h=R(.54f,1.45f);
                var piece=new Breakable.Piece(p,h,stems.idx.Count,shrub.idx.Count);
                Color c=Color.Lerp(new Color(.6f,.83f,.48f),new Color(1,.72f,.32f),Pow(R(),3));
                for(int k=0;k<7;k++){
                    var dir=Dir(k*2.39f);
                    var b=p+(Up*R(.42f,1.05f)+dir*R(.25f,.82f))*h;
                    stems.Tube(p,b,.017f,.006f,new Color(.36f,.25f,.14f),3);
                    for(int j=0;j<8;j++){
                        var q=Vector3.Lerp(p,b,R(.39f,1.05f));var d=Dir(j*2.39f);
                        var tip=q+(d*R(.12f,.37f)+Up*R(.01f,.27f))*h;
                        var w=Vector3.Cross(Up,d)*.054f*h;
                        shrub.Quad(q-w,q+w,tip-w,tip+w,c,(d+Up).normalized,new Rect(.502f,.148f,.119f,.554f),.59f);
                    }
                }
                loose.Add(piece.End(stems.idx.Count,shrub.idx.Count));
            }
            yield return 0;
            for(int i=0;i<64;i++){
                var p=P(s*R(4.65f,11.1f),start+R(0,Step))-Up*.023f;
                float r=R(.21f,.78f);
                Color c=Color.Lerp(new Color(.63f,.92f,.58f),new Color(.98f,.91f,.62f),R());
                for(int j=0;j<7;j++){
                    var a=Dir(j*.9f+R(-.3f,.3f));var t=p+(a*R(.28f,.97f)+Up*R(.35f,1.03f))*r;
                    var b=Vector3.Cross(Up,a)*r*.27f;
                    fern.Quad(p-b,p+b,t-b,t+b,c,(Up+a).normalized,frond,.41f);
                }
            }
            yield return 0;
            for(int j=0;j<540;j++){
                if(j%490==489)yield return 0;
                float d=4.22f+Pow(R(),1.61f)*6,z=start+R(0,Step);
                var p=P(s*d,z)-Up*.036f;
                float h=R(.12f,.56f)*Min(1,d-3.98f);
                Color c=Color.Lerp(new Color(.24f,.34f,.135f),new Color(.78f,.69f,.335f),R(.04f,1f));
                for(int k=0;k<5;k++){
                    var v=Dir(R(0,6.28f));var w=Vector3.Cross(Up,v)*R(.007f,.022f);
                    var q=p+v*R(0,.115f);
                    int a=grass.p.Count;var n=(v+Up).normalized;
                    grass.V(q-w,n,c*.48f);grass.V(q+w,n,c*.48f);grass.V(q+v*h*.48f+Up*h*R(.7f,1.23f),n,c,0,.54f);
                    grass.idx.Add(a);grass.idx.Add(a+1);grass.idx.Add(a+2);
                }
            }
            for(int j=0;j<100;j++){
                var a=P(s*R(3.86f,7),start+R(0,Step));float r=R(.02f,.16f);
                Stone(a,r,new Color(.36f,.32f,.28f)*R(.65f,1.4f),j);
            }
            if(!HasRail(id,s))for(int j=0;j<2;j++){
                float z=start+7+22*j;var q=P(4.57f*s,z);
                var piece=new Breakable.Piece(q,.88f,stems.idx.Count,-1);
                prop.Tube(q-Up*.18f,q+Up*.105f,.059f,.056f,new Color(.57f,.44f,.31f));
                stems.Tube(q+Up*.1f,q+Up*.88f,.055f,.049f,new Color(.88f,.86f,.77f));
                stems.Tube(q+Up*.61f,q+Up*.82f,.057f,.055f,new Color(.06f,.08f,.105f));
                stems.Tube(q+Up*.675f,q+Up*.757f,.061f,.061f,s==1?new Color(1,.18f,.035f):Color.white);
                loose.Add(piece.End(stems.idx.Count,-1));
            }
            if(HasRail(id,s))BuildRail(id,s);
        }
        for(int z=start;z<start+Step;z++){
            if(z>0&&z%500==0&&z<Length){
                var basePoint=P(5.15f,z);Obstacle(basePoint,basePoint,.08f,2.27f);
                prop.Tube(basePoint-Up*.22f,basePoint+Up*2.26f,.038f,.038f,Color.gray);
                Vector3 mid=basePoint+Up*1.91f;
                var blue=new Color(.067f,.19f,.32f);
                prop.Quad(mid-Right*.62f-Up*.38f,mid+Right*.62f-Up*.38f,mid-Right*.62f+Up*.38f,mid+Right*.62f+Up*.38f,blue,-Fwd);
                for(int k=-1;k<=1;k++){
                    Vector3 q=mid+Right*.348f*k-Fwd*.012f;
                    float sign=Sign(Center(z+39)-Center(z));
                    for(int j=-1;j<=1;j+=2){
                        Vector3 a=q-Right*.115f*sign+Up*j*.234f;
                        var d=q+Right*.086f*sign;
                        prop.Quad(a,a+Right*.117f,d,d+Right*.117f,Color.white,-Fwd);
                    }
                }
            }
            if(!walking && z==Length){
                for(int i=0;i<20;i++)for(int j=0;j<3;j++){
                    float d=(i-10)*.37f;var dz=z+j*.37f;
                    prop.Quad(P(d,dz)+Up*.018f,P(d+.37f,dz)+Up*.018f,P(d,dz+.37f)+Up*.018f,P(d+.37f,dz+.37f)+Up*.018f,
                        (i+j)%2==0?Color.white:Color.black,Up);
                }
                var left=P(-4.3f,z);var right=P(4.3f,z);var flag=new Color(1,.28f,.045f);
                foreach(var side in new[]{left,right})prop.Tube(side,side+Up*5,.119f,.119f,flag,8);
                prop.Quad(left+Up*4,right+Up*4,left+Up*5,right+Up*5,flag,-Fwd);
            }
        }
        int ii=0;Breakable.Batch foliage=null;
        foreach(var b in new[]{road,dirt,wood,leaf,prop,fern,grass,shrub,rail}){
            if(ii!=8 || b.p.Count>0){
                var geometry=b.Finish(go,mats[ii],ii);
                if(ii==7)foliage=geometry;
                if(ii>=5 && ii<7 && Abs(id-current)>1)go.transform.GetChild(ii).gameObject.SetActive(false);
            }
            ii++;yield return 0;
        }
        var stalks=stems.Finish(go,mats[4],9);
        foreach(var piece in loose)Breakable.Install(go.transform,piece,stalks,foliage,mats[4],mats[7],burst);
        BuildColliders(go,blocks[id]);
    }
}
}
