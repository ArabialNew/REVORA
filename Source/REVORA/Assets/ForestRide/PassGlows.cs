using UnityEngine;
using UnityEngine.Rendering;

namespace Revora {
    // Seven streetlights and four lenses, batched and depth-tested against the scene.
    public sealed class PassGlows : MonoBehaviour {
        internal const int Count=11+PassTraffic.Capacity*3;
        readonly Vector3[] positions=new Vector3[Count*4];
        readonly Color[] tints=new Color[Count*4];
        Mesh mesh;
        Material material;
        void Awake(){
            mesh=new Mesh{name="Night • scattered light"};
            mesh.MarkDynamic();
            var uv=new Vector2[Count*4];
            var triangles=new int[Count*6];
            for(int i=0;i<Count;i++){
                int k=i*4,t=i*6;
                uv[k]=new Vector2(-1,-1);uv[k+1]=new Vector2(1,-1);
                uv[k+2]=new Vector2(-1,1);uv[k+3]=new Vector2(1,1);
                triangles[t]=k;triangles[t+1]=triangles[t+4]=k+1;
                triangles[t+2]=triangles[t+3]=k+2;triangles[t+5]=k+3;
            }
            mesh.vertices=positions;mesh.uv=uv;mesh.triangles=triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.sharedMaterial=material=new Material(Resources.Load<Shader>("Ridge/Halo"));
        }
        public void ClearAfter(int slot){
            for(int i=slot;i<Count;i++)Set(i,Vector3.zero,Color.clear,0);
        }
        public void Set(int i,Vector3 position,Color tint,float size){
            tint.a=size;
            for(int k=i*4;k<i*4+4;k++){positions[k]=position;tints[k]=tint;}
        }
        public void UpdateLights(Vector4[] lamps,M6Drive car,Camera eye){
            for(int i=0;i<7;i++)Set(i,(Vector3)lamps[i]-Vector3.up*.12f,new Color(2.2f,1.12f,.4f),2.65f);
            var frame=car.transform;
            var view=frame.InverseTransformPoint(eye.transform.position).normalized;
            bool exterior=frame.InverseTransformPoint(eye.transform.position).sqrMagnitude>5;
            float front=car.lamps.lowBeam?Mathf.SmoothStep(0,1,view.z):0;
            float back=car.lamps.brake?.62f:car.lamps.runningLights||car.lamps.lowBeam?.24f:0;
            for(int i=0;i<2;i++){
                int side=2*i-1;
                float facing=exterior?Mathf.Clamp01(view.z+.91f*side*view.x):0;
                Set(7+i,frame.TransformPoint(side*.692f,car.G90?.706f:.636f,car.G90?2.23f:2.124f),new Color(.72f,.87f,1)*(front*facing),.63f);
                Set(9+i,frame.TransformPoint(side*.61f,car.G90?.872f:.792f,-2.40f),new Color(1,.018f,.004f)*(exterior?back*Mathf.Clamp01(-view.z+.48f*side*view.x):0),.46f);
            }
            mesh.vertices=positions;mesh.colors=tints;
            mesh.bounds=new Bounds(frame.position,Vector3.one*240);
        }
        void OnDestroy(){Destroy(mesh);Destroy(material);}
    }
}
