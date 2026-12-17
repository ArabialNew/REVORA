using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Revora {
    // Intact scenery stays batched. Only an actual strike extracts the affected
    // triangles, leaving their neighbours and the survey marker base in place.
    public sealed class Breakable:MonoBehaviour {
        public struct Piece {
            public Vector3 point;
            public float height;
            public int wood,leaf,woodEnd,leafEnd;
            public Piece(Vector3 point,float height,int wood,int leaf){
                this.point=point;this.height=height;this.wood=wood;this.leaf=leaf;
                woodEnd=leafEnd=0;
            }
            public Piece End(int w,int l){woodEnd=w;leafEnd=l;return this;}
        }
        Piece piece;
        // Reuse the chunk's CPU copy on impact. Reading mesh.vertices and
        // mesh.triangles for each bush would allocate the entire thicket.
        public sealed class Batch {
            readonly Mesh mesh;
            readonly int[] indices;
            readonly Vector3[] positions,normals;
            readonly Vector2[] uv;
            readonly Color32[] colors;
            public Batch(Mesh mesh,List<int> tris,List<Vector3> verts,List<Vector3> n,List<Vector2> tex,List<Color32> tint){
                this.mesh=mesh;
                indices=tris.ToArray();positions=verts.ToArray();normals=n.ToArray();uv=tex.ToArray();colors=tint.ToArray();
            }
            public Mesh Detach(int start,int end,Vector3 origin){
                int min=int.MaxValue,max=0;
                for(int i=start;i<end;i++){min=Min(min,indices[i]);max=Max(max,indices[i]);}
                int[] fragment=new int[end-start];
                for(int i=start;i<end;i++){fragment[i-start]=indices[i]-min;indices[i]=0;}
                mesh.SetTriangles(indices,0,false);
                int count=max-min+1;
                for(int i=min;i<=max;i++)positions[i]-=origin;
                var part=new Mesh{name="Snapped "+mesh.name};
                part.SetVertices(positions,min,count);
                part.SetNormals(normals,min,count);
                part.SetUVs(0,uv,min,count);
                part.SetColors(colors,min,count);
                part.SetTriangles(fragment,0);part.UploadMeshData(true);
                return part;
            }
        }
        Batch wood,leaf;
        Mesh brokenWood,brokenLeaf;
        Material bark,green;
        BreakBurst burst;
        BoxCollider trigger;
        public bool Bush=>piece.leaf>=0;
        public bool Broken {get;private set;}
        public static void Install(Transform chunk,Piece part,Batch stems,Batch leaves,Material bark,Material green,BreakBurst burst){
            var go=new GameObject(part.leaf<0?"Marker":"Shrub");
            go.transform.SetParent(chunk,false);
            go.transform.position=part.point+Vector3.up*(part.height*.5f);
            var item=go.AddComponent<Breakable>();
            item.piece=part;item.wood=stems;item.leaf=leaves;
            item.green=green;item.bark=bark;item.burst=burst;
            var box=item.trigger=go.AddComponent<BoxCollider>();
            box.isTrigger=true;
            float w=item.Bush?part.height*.89f:.154f;
            box.size=new Vector3(w,part.height,w);
        }
        Mesh Extract(Batch batch,Material material,int start,int end){
            var mesh=batch.Detach(start,end,transform.position);
            var child=new GameObject(mesh.name);
            child.transform.SetParent(transform,false);
            child.AddComponent<MeshFilter>().sharedMesh=mesh;
            child.AddComponent<MeshRenderer>().sharedMaterial=material;
            return mesh;
        }
        void OnTriggerEnter(Collider other)=>Strike(other);
        void OnTriggerStay(Collider other)=>Strike(other);
        void Strike(Collider other){
            if(Broken || other is WheelCollider)return;
            var car=other.attachedRigidbody;
            if(!car || car.mass<500)return;
            var velocity=car.GetPointVelocity(transform.position);
            float speed=velocity.magnitude;
            if(speed<.7f)return;
            Broken=true;
            trigger.enabled=false;
            brokenWood=Extract(wood,bark,piece.wood,piece.woodEnd);
            if(Bush)brokenLeaf=Extract(leaf,green,piece.leaf,piece.leafEnd);
            var b=gameObject.AddComponent<Rigidbody>();
            b.mass=Bush?1.1f:3.7f;
            b.interpolation=RigidbodyInterpolation.Interpolate;
            b.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            b.linearDamping=Bush?1.22f:.42f;
            b.angularDamping=.66f;b.maxAngularVelocity=23;
            var chunk=gameObject.AddComponent<BoxCollider>();
            chunk.size=Bush?trigger.size*.46f:new Vector3(.112f,.764f,.112f);
            foreach(var c in car.GetComponentsInChildren<Collider>())Physics.IgnoreCollision(chunk,c);
            float side=Sign(piece.point.x-ForestPass.Center(piece.point.z));
            Vector3 direction=velocity/speed;
            var launch=direction*Min(18,speed*.73f)+Vector3.up*Min(6.5f,1.3f+speed*.16f)+Vector3.right*(side*1.65f);
            b.linearVelocity=launch;
            b.angularVelocity=Vector3.Cross(Vector3.up,direction)*Min(19,speed*.9f)+Vector3.forward*side*6;
            car.AddForceAtPosition(-launch*b.mass,transform.position,ForceMode.Impulse);
            if(car.TryGetComponent<DriveSound>(out var sound))sound.CueSound(Bush?Cue.Rub:Cue.WoodA);
            burst.Scatter(transform.position,launch,Bush);
            Destroy(gameObject,5);
        }
        void OnDestroy(){
            if(brokenWood)Destroy(brokenWood);
            if(brokenLeaf)Destroy(brokenLeaf);
        }
    }
}
