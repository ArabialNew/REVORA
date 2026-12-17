using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Revora {
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Prefs {
        public static int Weather=1,Sunset;
        public static int Get(string key,int value=0,int max=1)=>Clamp(Application.isBatchMode?value:PlayerPrefs.GetInt(key,value),0,max);
        public static void Put(string key,int value){if(!Application.isBatchMode && !M6View.Benchmark && !RoomTest.Enabled)PlayerPrefs.SetInt(key,value);}
    }

    // The local alignment repeats exactly after 64 sectors. Scenery uses the
    // absolute sector number so that rebasing never changes a visible building.
    public sealed class Expressway:MonoBehaviour {
        public static readonly string[] Names={"Синко","Порт","Тоннель","Мост"};
        static readonly float[] Starts={24,615,1248,1904};
        public const int Span=128,Period=8192,RoadMask=1<<10,WallMask=1<<11;
        // All offsets are measured from the median. Lane zero is the outside
        // lane on either carriageway; lane numbers increase towards the median.
        public const int Lanes=3;
        public const float Width=4.05f,Inside=2.1f;
        const float Outside=Inside+Lanes*Width,WallX=Outside+1.5f,HalfDeck=WallX+.1f;
        const float Middle=(Inside+Outside)*.5f,OuterLight=Outside-Width*.5f,InnerLight=Inside+Width*.5f;
        const float K=PI*2/Period;
        public Vector3 Safe;
        public Quaternion Heading;
        public int StartIndex;
        int origin;
        internal int Offset=>origin*Span;
        internal void Relocate(ref Vector3 position){
            FinishStream();
            origin=RoundToInt(position.z/Period)*(Period/Span);
            position.z-=Offset;first=int.MinValue;
            foreach(var s in ring)s.index=int.MinValue;
            Follow(position);
        }
        public static float Center(float z)=>42*Sin(z*(K*4)) + 12*Sin(z*(K*7)) + 78*Sin(z*K);
        public static float Height(float z)=>3.4f*Sin(z*(K*5)) + 1.7f*Sin(z*(K*9));
        public static Vector3 Point(float z,float x,float y=0)=>new(Center(z)+x,Height(z)+y,z);
        public static Quaternion Facing(float z,int dir=1)=>Quaternion.LookRotation((Point(z+1,0)-Point(z-1,0))*dir);
        public static float Lane(int dir,float lane)=>-dir*(Outside-(lane+.5f)*Width);
        public static int NearestLane(float offset)=>Clamp(RoundToInt((Outside-Abs(offset))/Width-.5f),0,Lanes-1);
        public static bool Tunnel(float z)=>((FloorToInt(z/Span)&31) is >=10 and <=12);
        public static Vector3 Lamp(int cell,float side){
            float z=cell*32+16;
            return Point(z,side*(Tunnel(z)?Middle:OuterLight),Tunnel(z)?6.1f:9.25f);
        }
        sealed class Section {
            public GameObject root;
            public Mesh city,road,walls;
            public MeshCollider ground,rail;
            public int index=int.MinValue;
        }
        readonly Section[] ring=new Section[17];
        readonly List<Vector3> pos=new(18000),normal=new(18000);
        readonly List<Vector4> uv=new(18000);
        readonly List<int> indices=new(25000);
        Material mat,pavement;
        public WetRoad Reflection {get;private set;}
        int first=int.MinValue;
        IEnumerator<int> streaming;
        public bool Streaming=>streaming!=null;
        float z0;
        public void Open(){
            mat=new Material(Resources.Load<Shader>("Ridge/Expressway"));
            mat.SetVector("_BaySection",new Vector4(HalfDeck,Inside,Width,Outside));
            foreach(var key in new[]{"Asphalt","AsphaltNormal","BaysideCast","BaysideWindows","BaysideSigns","BaysideNeon"}){
                var tex=Resources.Load<Texture2D>("Ridge/"+key);
                tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=key.StartsWith("Asphalt")?12:4;
                if(key=="BaysideWindows")Shader.SetGlobalTexture("_BayGlints",tex);
                mat.SetTexture("_"+key,tex);
            }
            pavement=new Material(mat);
            Reflection=new WetRoad(transform,pavement);
            for(int i=0;i<ring.Length;i++){
                var root=new GameObject("Bayside • "+i);
                root.transform.SetParent(transform,false);
                var t=ring[i]=new Section{root=root,city=new Mesh(),road=new Mesh(),walls=new Mesh()};
                MeshCollider Collision(string name,int layer){
                    var go=new GameObject(name){layer=layer};
                    go.transform.SetParent(root.transform,false);
                    return go.AddComponent<MeshCollider>();
                }
                t.ground=Collision("Pavement",10);t.rail=Collision("Rail",11);
                // This upward-facing mesh is shared by the tyres and the surface shader.
                t.ground.gameObject.AddComponent<MeshFilter>().sharedMesh=t.road;
                var surface=t.ground.gameObject.AddComponent<MeshRenderer>();
                surface.sharedMaterial=pavement;surface.shadowCastingMode=ShadowCastingMode.Off;
                root.AddComponent<MeshFilter>().sharedMesh=t.city;
                var renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
                renderer.shadowCastingMode=ShadowCastingMode.TwoSided;
                root.SetActive(false);
            }
        }
        public void Restart(){
            FinishStream();
            if(origin!=0)foreach(var s in ring)s.index=int.MinValue;
            origin=0;first=int.MinValue;
            float z=Starts[StartIndex];
            Safe=Point(z,Lane(1,1),.065f);Heading=Facing(z);
            Follow(Safe);Physics.SyncTransforms();
        }
        public void Remember(M6Drive car){
            var p=car.transform.position;
            if(Abs(p.z-Safe.z)<12 || Abs(car.YawRate)>.6f || car.Impact>.02f)return;
            foreach(var w in car.wheels)if(!w.isGrounded)return;
            int dir=p.x<Center(p.z)?1:-1;
            float offset=Lane(dir,NearestLane(p.x-Center(p.z)));
            Safe=Point(p.z,offset,.065f);Heading=Facing(p.z,dir);
        }
        public void Shift(Vector3 delta){
            origin-=RoundToInt(delta.z/Span);
            Safe+=delta;
            foreach(var s in ring)s.root.transform.position+=delta;
        }
        public void Follow(Vector3 p){
            if(streaming!=null && !streaming.MoveNext())streaming=null;
            int center=FloorToInt(p.z/Span)+origin;
            if(center==first)return;
            bool adjacent=first!=int.MinValue && Abs(center-first)==1;
            if(adjacent && Abs(p.z-((first-origin)+.5f)*Span)<Span*.5f+6)return;
            FinishStream();
            first=center;
            for(int j=-8;j<=8;j++){
                int id=center+j;
                var s=ring[(id%ring.Length+ring.Length)%ring.Length];
                if(s.index==id)continue;
                // Keep recycled collider objects registered with PhysX while
                // replacing their shared meshes. Both ends are beyond the fog.
                s.index=id;
                z0=(id-origin)*Span;
                s.root.transform.position=new Vector3(0,0,z0);
                streaming=Build(s,id);
                // At a normal crossing only one slot changes. Its nearest edge
                // is over 1 km away, beyond even the longest view distance.
                if(adjacent)break;
                FinishStream();
            }
        }
        void FinishStream(){
            if(streaming==null)return;
            while(streaming.MoveNext()){}
            streaming=null;
        }
        Vector3 P(float x,float y,float z)=>new(Center(z0+z)+x,Height(z0+z)+y,z);
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int kind,float u=1,float v=1,float param=0,float start=0){
            int n=pos.Count;
            pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
            var face=Vector3.Cross(b-a,c-a).normalized;
            normal.Add(face);normal.Add(face);normal.Add(face);normal.Add(face);
            uv.Add(new(0,start,kind,param));uv.Add(new(u,start,kind,param));
            uv.Add(new(0,v+start,kind,param));uv.Add(new(u,v+start,kind,param));
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n+2);indices.Add(n+1);indices.Add(n+3);
        }
        void Upload(Mesh m,MeshCollider col=null){
            if(col)col.sharedMesh=null;
            m.Clear();m.SetVertices(pos);
            if(!col || col.gameObject.layer==10){m.SetNormals(normal);m.SetUVs(0,uv);}
            m.SetTriangles(indices,0);
            if(col)col.sharedMesh=m;
            pos.Clear();normal.Clear();indices.Clear();uv.Clear();
        }
        static readonly Vector3 R=Vector3.right,U=Vector3.up,F=Vector3.forward;
        void Box(Vector3 mid,float w,float h,float depth,int kind,float param=0){
            var x=R*w;var y=U*h;var z=F*depth;
            var a=mid-(x+y+z)*.5f;var b=a+x+z;
            Quad(a,a+x,a+y,a+x+y,kind,w,h,param);
            Quad(b,b-x,b+y,b-x+y,kind,w,h,param);
            Quad(a+z,a,a+z+y,a+y,kind,depth,h,param);
            Quad(a+x,b,a+x+y,b+y,kind,depth,h,param);
            Quad(a+y,a+y+x,a+y+z,b+y,2,w,depth,param);
            if(kind!=4)Quad(a,a+z,a+x,b,kind,depth,w,param);
        }
        void Beam(Vector3 a,Vector3 b,float width,int kind){
            var d=b-a;
            Vector3 x=Vector3.Cross(d,Abs(d.z)<.7f*d.magnitude?F:U).normalized*width;
            var y=Vector3.Cross(d,x).normalized*width;
            Quad(a-x,a+x,b-x,b+x,kind,1,d.magnitude);
            Quad(a-y,a+y,b-y,b+y,kind,1,d.magnitude);
        }
        void Wharf(int side,int id){
            // Stacked containers, quay and rail-mounted container gantries.
            Box(P(side*57,-11,64),68,5.6f,128,2);
            for(int j=0;j<9;j++){
                float z=10+j*13;
                for(int row=0;row<3;row++){
                    int count=1+((id*5+row*7+3*j)&3);
                    for(int h=0;h<count;h++)
                        Box(P(side*(35+row*3.1f),-6.92f+2.61f*h,z),2.52f,2.58f,12,13,(j+id+h+row)&3);
                }
            }
            var baseP=P(69*side,0,66);
            var top=baseP+U*29;
            for(int j=-1;j<=1;j+=2){
                for(int k=-1;k<=1;k+=2)
                    Beam(baseP+R*(k*10)+F*(j*8)-U*9,top+R*(k*5)+F*(j*5),.85f,14);
                var tower=top+F*(j*5);
                Beam(tower,tower+U*15,.61f,14);
                Beam(tower+U*15,tower+R*(side*47),.14f,3);
                Beam(tower+U*15,tower-R*(side*27),.14f,3);
                Beam(tower-R*(side*28),tower+R*(side*49),.8f,14);
                Box(tower+U*15,.66f,.65f,.7f,6);
                Box(tower+R*(side*47)-U,1,.34f,.78f,5);
            }
            Box(top,19,3.8f,12,14);
            Box(top+R*(side*19)-U*2.7f,4,4,5,4,4);
            Box(top+R*(side*19)-U*5,2,.22f,3,5);
        }
        IEnumerator<int> Build(Section s,int id){
            bool tunnel=Tunnel(z0);
            for(int i=0;i<Span;i+=4)
                Quad(P(HalfDeck,0,i),P(-HalfDeck,0,i),P(HalfDeck,0,i+4),P(-HalfDeck,0,i+4),1,2*HalfDeck,4,tunnel?1:0,i);
            Upload(s.road,s.ground);
            yield return 0;
            int zone=id&31;
            bool bay=zone>=14 && zone<=20;
            for(int i=0;i<Span;i+=8){
                for(int dir=-1;dir<=1;dir+=2){
                    float x=dir*(WallX-.05f);
                    float top=tunnel?6.65f:!bay && ((id+dir)&7)<2?3.8f:1.12f;
                    Quad(P(x,-.25f,i),P(x,-.25f,i+8),P(x,top,i),P(x,top,i+8),0);
                    Quad(P(dir*.58f,-.2f,i),P(dir*.58f,-.2f,i+8),P(dir*.58f,1.12f,i),P(dir*.58f,1.12f,i+8),0);
                }
            }
            // Both sides of the safety walls must collide, including the camera sweep.
            int num=indices.Count;
            for(int i=num-1;i>=0;i--)indices.Add(indices[i]);
            Upload(s.walls,s.rail);
            yield return 0;
            if(tunnel){
                const float roof=HalfDeck+.1f;
                for(int i=0;i<Span;i+=4)
                    Quad(P(-roof,6.6f,i),P(roof,6.6f,i),P(-roof,6.6f,i+4),P(roof,6.6f,i+4),2,2*roof,4,.39f,i);
                if(zone==10 || zone==12){
                    int z=zone==10?0:128;
                    Box(P(0,7.36f,z),2*WallX+5,1.58f,2.4f,2);
                    for(int side=-1;side<=1;side+=2){
                        Box(P((WallX+1.15f)*side,2.9f,z),2.3f,7.4f,2.3f,2);
                        Box(P(Middle*side,7.84f,z),Outside-Inside,.13f,2.5f,5);
                        for(int lane=0;lane<Lanes;lane++){
                            var top=P(Lane(side,lane),7.25f,z+(zone==10?-1.26f:1.26f));
                            Beam(top-R*.27f,top-U*.29f,.062f,12);
                            Beam(top+R*.27f,top-U*.29f,.062f,12);
                            Beam(top+U*.28f,top-U*.29f,.062f,12);
                        }
                    }
                }
            }
            var rand=new System.Random(unchecked(id*127981+1531));
            for(int side=-1;side<=1;side+=2){
                bool port=zone>=4 && zone<=7 && side<0;
                bool screen=!tunnel && !bay && !port && ((id+side)&7)<2;
                for(int i=0;i<Span;i+=8){
                    void Wall(float x,float y,float h,int kind,float tint=1){
                        x*=side;
                        Quad(P(x,y,i),P(x,y,i+8),P(x,h,i),P(x,h,i+8),kind,8,h-y,tint);
                    }
                    Wall(.6f,-.35f,1.08f,2);Wall(WallX,-.5f,tunnel?6.65f:1.04f,2);
                    Wall(WallX-.15f,.48f,.79f,3);Wall(.7f,.78f,.91f,3);
                    if(screen)Wall(WallX+.01f,1,3.8f,8);
                    for(int rail=0;rail<2;rail++){
                        float x=rail==0?.62f:WallX-.02f;
                        Quad(P(side*(x-.16f),1.08f,i),P(side*(x+.16f),1.08f,i),P(side*(x-.16f),1.08f,i+8),P(side*(x+.16f),1.08f,i+8),3,1,8);
                    }
                    Box(P((WallX-.18f)*side,screen?1.91f:.61f,i),.14f,screen?3.8f:.92f,.16f,3);
                    Box(P((WallX-.28f)*side,.83f,i),.12f,.09f,.12f,7);
                    if(tunnel){
                        Box(P(Middle*side,6.31f,i+4),.35f,.17f,5.3f,5);
                        Box(P((WallX-.14f)*side,2.1f,i+4),.18f,.12f,7.99f,7);
                    }
                }
                if(tunnel)continue;
                for(int i=16;i<Span;i+=32){
                    var baseP=P((WallX-.22f)*side,.64f,i);
                    var tip=P(OuterLight*side,9.25f,i);
                    Beam(baseP,baseP+U*8.15f,.102f,3);
                    Beam(baseP+U*8.15f,tip,.086f,3);
                    Beam(baseP+U*7.42f,tip+R*(side*1.72f)-U*.17f,.041f,3);
                    Box(tip,.7f,.18f,1.4f,5);
                    if(side>0){
                        Beam(P(0,1,i),P(0,9.6f,i),.115f,3);
                        Beam(P(-InnerLight,9.6f,i),P(InnerLight,9.6f,i),.08f,3);
                        for(int j=-1;j<=1;j+=2)Box(P(InnerLight*j,9.46f,i),.61f,.16f,1.5f,5);
                    }
                }
                if(bay || port){
                    Quad(P(WallX*side,-14,0),P(380*side,-14,0),P(WallX*side,-14,128),P(380*side,-14,128),9,380-WallX,128);
                    if(port)Wharf(side,id);
                    else if(zone==15||zone==17){
                        const float tower=WallX+1.3f;
                        Box(P(side*tower,21,64),2.6f,66,4,2);
                        Box(P(side*tower,54,64),.8f,.42f,1.2f,6);
                        for(int q=-60;q<=60;q+=6)
                            Beam(P(side*tower,48-Abs(q)*.22f,64),P(side*(WallX+.26f),1,64+q),.094f,3);
                        if(side==1)Box(P(0,42,64),tower*2,3,3,2);
                    }
                }else Quad(P(WallX*side,-15,0),P(320*side,-15,0),P(WallX*side,-15,128),P(320*side,-15,128),2,320-WallX,128,.25f);
                for(int row=bay || port?2:0;row<4;row++){
                    for(int j=0;j<4;j++){
                        float z=16+j*32+rand.Next(-3,4);
                        float w=rand.Next(17,30),depth=rand.Next(16,28);
                        float h=rand.Next(17,row<1?51:119)+(row==3?35:0);
                        float x=side*((bay?202:port?116:39)+row*53+rand.Next(0,18));
                        var baseP=P(x,-17,z);
                        Box(baseP+U*h*.5f,w,h,depth,4,rand.Next(1,32));
                        Box(baseP+U*(h+1),w*.54f,2.5f,depth*.61f,2,.6f);
                        if(h>58){
                            Beam(baseP+U*h,baseP+U*(h+7),.15f,3);
                            Box(baseP+U*(h+7),.8f,.72f,.8f,6);
                        }
                        if(row==0 && (j+id)%2==0){
                            if(h>30)Box(baseP+U*(h-1),w+.08f,.32f,depth+.08f,side>0?5:7);
                            var sign=baseP+U*(h*.68f)+R*(-side*(w*.5f+.18f));
                            var a=sign-F*(side*1.17f)-U*4;
                            var b=sign+F*(side*1.17f)-U*4;
                            Quad(a,b,a+U*8,b+U*8,11,1,1,rand.Next(8));
                        }
                        if(row==0 && h>38){
                            for(int r=-1;r<=1;r++)
                                Box(baseP+U*(h*.49f)+R*(-side*(w*.5f+.11f))+F*(depth*.31f*r),.31f,h*.97f,.4f,3);
                        }
                    }
                    yield return 0;
                }
            }
            if(!tunnel && !bay && zone%5==2){
                Box(P(0,12,80),132,2.8f,16,2);
                for(int side=-1;side<=1;side+=2){
                    Box(P(22*side,1,80),3.7f,20,7,2);
                    Box(P(0,13.8f,80+side*7.8f),130,1,.6f,3);
                    for(int k=-3;k<=3;k++)Box(P(k*9,10.48f,80+side*6.8f),2,.15f,.33f,5);
                }
            }
            if(!tunnel && zone%3==0){
                const float truss=WallX-.4f,panel=(Outside-Inside)*.5f;
                for(int side=-1;side<=1;side+=2){
                    Beam(P(side*truss,1,98),P(side*truss,9,98),.16f,3);
                    for(int j=0;j<2;j++){
                        var c=P(side*(Inside+(.5f+j)*panel),7.68f,98+side*.37f);
                        var x=R*(-side*(panel*.5f-.14f));
                        Quad(c-x-U,c+x-U,c-x+U,c+x+U,10,1,1,((id/3+j)&7));
                    }
                }
                Beam(P(-truss,9,98),P(truss,9,98),.19f,3);
                Beam(P(-truss,7.2f,98),P(truss,7.2f,98),.15f,3);
                for(int j=0;j<16;j++)Beam(P(truss*(j/8f-1),9,98),P(truss*((j+1)/8f-1),7.2f,98),.06f,3);
            }
            Upload(s.city);
            s.root.SetActive(true);
        }
        void OnDestroy(){
            foreach(var t in ring)if(t!=null){Destroy(t.city);Destroy(t.road);Destroy(t.walls);}
            Reflection?.Release();
            if(pavement)Destroy(pavement);
            if(mat)Destroy(mat);
        }
    }
}
