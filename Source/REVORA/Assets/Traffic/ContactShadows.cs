using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Revora {
    // One dynamic receiver mesh, oriented by actual body yaw. This avoids
    // looping over vehicles per road pixel or choosing only four nearest cars.
    public sealed class ContactShadows {
        const int Capacity=PassTraffic.Capacity*2+8,Across=5,Along=14;
        const int Verts=Across*Along,Indices=(Across-1)*(Along-1)*6;
        static readonly float[] Rows={-7,-5,-3.6f,-2.8f,-2,-1,0,1,2,2.8f,3.7f,5.6f,8,11};
        readonly Mesh mesh=new Mesh{name="Tyre contacts and penumbra"};
        readonly Material mat;
        readonly Vector3[] points=new Vector3[Verts*Capacity];
        readonly Vector4[] geometry=new Vector4[Verts*Capacity],wheels=new Vector4[Verts*Capacity];
        readonly int[] triangles=new int[Indices*Capacity];
        Vector3 player;
        int count,uploaded;
        bool highway;
        public ContactShadows(Transform owner){
            var go=new GameObject("Road • contact shadows"){layer=13};
            go.transform.SetParent(owner,false);
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.sharedMaterial=mat=new Material(Resources.Load<Shader>("Flow/Contact"));
            int n=0;
            for(int car=0;car<Capacity;car++)for(int j=0;j<Along-1;j++)for(int k=0;k<Across-1;k++){
                int a=car*Verts+j*Across+k;
                triangles[n++]=a;triangles[n++]=a+Across;triangles[n++]=a+1;
                triangles[n++]=a+1;triangles[n++]=a+Across;triangles[n++]=a+Across+1;
            }
        }
        public void Begin(M6Drive car){
            count=0;player=car.transform.position;highway=car.City;
            Add(car.transform,new Vector3(1.97f,1.51f,5.1f),new Vector4(.825f,1.613f,-1.393f,.38f),0);
        }
        float Height(float x,float z)=>highway?Expressway.Height(z):ForestPass.Surface(x,z);
        public void Add(Transform body,Vector3 size,Vector4 axle,int lamps){
            if(count>=Capacity)return;
            var p=body.position;
            float dist=Abs(p.z-player.z);
            float fade=1-SmoothStep(0,1,InverseLerp(highway?155:56,highway?270:97,dist));
            if(fade<=0)return;
            float lift=Max(0,p.y-Height(p.x,p.z)-.09f);
            fade*=1-SmoothStep(0,1,lift*.8f);
            if(fade<=0)return;
            var f=Vector3.ProjectOnPlane(body.forward,Vector3.up).normalized;
            var right=Vector3.Cross(Vector3.up,f);
            float width=Clamp(size.x*.46f,.85f,1);
            int at=count++*Verts;
            var info=new Vector4(axle.x,axle.y,axle.z,lamps);
            for(int j=0;j<Along;j++){
                float z=Rows[j];
                var middle=p+f*z;
                float h=highway?Expressway.Height(middle.z):0;
                float slope=highway?(Expressway.Height(middle.z+1)-Expressway.Height(middle.z-1))*.5f:0;
                for(int k=0;k<Across;k++){
                    float x=(k-2)*1.12f;
                    var q=middle+right*x;
                    q.y=(highway?h+slope*(q.z-middle.z):Height(q.x,q.z))+.022f+dist*.00012f;
                    points[at]=q;
                    geometry[at]=new Vector4(x,z,width,size.z*.5f);
                    wheels[at]=info;
                    wheels[at].w+=fade*.25f;
                    at++;
                }
            }
        }
        public void Upload(){
            mesh.SetVertices(points);
            mesh.SetUVs(0,geometry);
            mesh.SetUVs(1,wheels);
            if(uploaded!=count){
                mesh.SetTriangles(triangles,0,Indices*count,0,false);
                uploaded=count;
            }
            mesh.bounds=new Bounds(player,Vector3.one*760);
        }
        public void Close(){Object.Destroy(mesh);Object.Destroy(mat);}
    }
}
