using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Revora {
public partial class ForestPass {
    // Same surveyed line for steel, supports, character collision and camera occlusion.
    struct Barrier {
        public Vector2 a,delta;
        public float r,h;
        public Vector2 Closest(Vector2 p)=>a+delta*Clamp01(Vector2.Dot(p-a,delta)/Max(.00001f,delta.sqrMagnitude));
    }
    readonly Dictionary<int,List<Barrier>> blocks=new();
    int building;
    readonly Batch rail=new();
    void Obstacle(Vector3 a,Vector3 b,float r,float h){
        if(!walking)return;
        blocks[building].Add(new Barrier{a=new Vector2(a.x,a.z),delta=new Vector2(b.x-a.x,b.z-a.z),r=r,h=h});
    }
    // Physics lives with its terrain chunk, so unloading also removes the obstacles.
    static void BuildColliders(GameObject chunk,List<Barrier> barriers){
        var root=new GameObject("Roadside").transform;
        root.SetParent(chunk.transform,false);
        for(int i=0;i<barriers.Count;i++){
            var b=barriers[i];
            var p=new Vector3(b.a.x,Surface(b.a.x,b.a.y),b.a.y);
            if(b.delta==Vector2.zero){
                var trunk=root.gameObject.AddComponent<CapsuleCollider>();
                trunk.center=p+Up*(b.h*.5f);
                trunk.height=b.h;
                trunk.radius=b.r;
                continue;
            }
            // Merge consecutive 50 cm guardrail segments into short straight runs.
            var end=b.a+b.delta;
            for(int j=1;j<6 && i+1<barriers.Count && barriers[i+1].a==end;j++){
                var next=barriers[++i];
                end=next.a+next.delta;
            }
            var q=new Vector3(end.x,Surface(end.x,end.y),end.y);
            var rail=new GameObject("Rail").AddComponent<BoxCollider>();
            rail.transform.SetParent(root,false);
            rail.transform.SetPositionAndRotation((p+q+Up*b.h)*.5f,Quaternion.LookRotation(q-p));
            rail.size=new Vector3(b.r*2,b.h,(q-p).magnitude+.02f);
        }
    }
    public Vector3 Constrain(Vector3 start,Vector3 proposed){
        var q=new Vector2(proposed.x,proposed.z);
        q.y=Clamp(q.y,-58,Length+58);
        var mid=Center(q.y);
        q.x=Clamp(q.x,mid-26,mid+26);
        int i=FloorToInt(q.y/Step);
        for(int iter=0;iter<3;iter++){
            bool pushed=false;
            for(int k=i-1;k<=i+1;k++){
                if(!blocks.TryGetValue(k,out var list)) continue;
                foreach(var b in list){
                    float limit=b.r+.29f;
                    var d=q-b.Closest(q);
                    if(d.sqrMagnitude>=limit*limit)continue;
                    if(d.sqrMagnitude<.000001f) return start;
                    q+=d.normalized*(limit-d.magnitude+.001f);
                    pushed=true;
                }
            }
            if(!pushed)break;
        }
        return new Vector3(q.x,Surface(q.x,q.y),q.y);
    }
    public float ClearCamera(Vector3 focus,Vector3 direction,float wanted){
        int i=FloorToInt(focus.z/Step);
        for(float t=.15f;t<wanted;t+=.11f){
            var p=focus+direction*t;
            float alt=p.y-Surface(p.x,p.z);
            if(alt<.18f)return Max(.08f,t-.14f);
            var q=new Vector2(p.x,p.z);
            for(int k=i-1;k<=i+1;k++){
                if(!blocks.TryGetValue(k,out var list))continue;
                foreach(var b in list){
                    if(alt>b.h+.14f || Abs(q.y-b.a.y)>1.75f)continue;
                    float r=b.r+.155f;
                    if((q-b.Closest(q)).sqrMagnitude<r*r)return Max(.07f,t-.15f);
                }
            }
        }
        return wanted;
    }
    static bool HasRail(int id,int s){
        int phase=((id+(s==1?1:8))%13+13)%13;
        return phase<=3 || phase==6 || phase==7;
    }
    static readonly float[] high={.409f,.426f,.441f,.454f,.471f,.504f,.521f,.556f,.575f,.594f,.629f,.646f,.678f,.696f,.709f,.722f,.738f};
    static readonly float[] depth={.037f,.008f,.006f,.012f,.03f,.087f,.093f,.047f,.025f,.025f,.084f,.093f,.073f,.036f,.014f,.009f,.034f};
    static readonly Color zinc=new Color(.66f,.7f,.724f);
    static readonly Color zincDark=new Color(.368f,.404f,.44f);
    static Vector3 Base(int side,float z,bool begin,bool end,int start){
        float t=begin?Clamp01((start+5-z)/5):0;
        if(end)t=Max(t,Clamp01((z-start-Step+5)/5));
        float flare=t*t;
        return P(side*(4.34f+.51f*flare),z)-Up*(flare*.8f);
    }
    void BuildRail(int id,int side){
        int start=id*Step;
        bool begin=!HasRail(id-1,side),end=!HasRail(id+1,side);
        var inside=Right*(-side);
        Vector3 Path(float z)=>Base(side,z,begin,end,start);
        for(int j=0;j<Step*2;j++){
            float z=start+j*.5f;
            Vector3 a=Path(z),b=Path(z+.5f);
            var tangent=(b-a).normalized;
            float ht=.74f+(a.y-Surface(a.x,a.z));
            if(ht>.13f)Obstacle(a+inside*.034f,b+inside*.034f,.116f,ht);
            // W beam with rolled lips and a raised seam every four metres.
            var finish=zinc*(.955f+.04f*Sin(Floor(z/4)*37));
            for(int k=0;k<high.Length-1;k++){
                var u=Up*high[k]+inside*depth[k];
                var v=Up*high[k+1]+inside*depth[k+1];
                var n=(Vector3.Cross(tangent,v-u)*side).normalized;
                var tint=finish*(k==0||k==15?.69f:1);
                rail.Quad(a+u,b+u,a+v,b+v,tint,n);
                if(j%8==0){
                    var lip=inside*.008f;
                    rail.Quad(a+u+lip,a+u+lip+tangent*.082f,a+v+lip,a+v+lip+tangent*.082f,tint*.91f,n);
                    rail.Quad(a+u,a+u+lip,a+v,a+v+lip,zincDark,-tangent);
                }
            }
            if(ht<.17f)continue;
            if(j%4==0){
                var c=a-inside*.083f;
                var f=Vector3.ProjectOnPlane(tangent,Up).normalized;
                var across=Vector3.Cross(Up,f);
                // Galvanized channel post, top and standoff.
                foreach(int sign in new[]{-1,1}){
                    var v=c+f*(sign*.059f);
                    rail.Quad(v-across*.048f-Up*.18f,v+across*.048f-Up*.18f,v-across*.048f+Up*.708f,v+across*.048f+Up*.708f,zinc*.86f,f*sign);
                }
                var q=c-inside*.048f;
                rail.Quad(q-f*.06f-Up*.18f,q+f*.06f-Up*.18f,q-f*.06f+Up*.708f,q+f*.06f+Up*.708f,zinc,-inside);
                var top=c+Up*.708f;
                rail.Quad(top-across*.052f-f*.062f,top+across*.052f-f*.062f,top-across*.052f+f*.062f,top+across*.052f+f*.062f,zinc,Up);
                var bolt=a+Up*.582f;
                rail.Tube(bolt-inside*.148f,bolt+inside*.027f,.045f,.045f,zincDark,8);
                Bolt(bolt+inside*.029f,inside,.019f);
            }
            if(j%8==0)foreach(float y in new[]{.466f,.689f}){
                for(int k=0;k<2;k++)Bolt(a+Up*y+inside*.047f+tangent*(.027f+k*.035f),inside,.012f);
            }
            if(j%16==0){
                var c=a+Up*.606f+inside*.12f;
                rail.Quad(c-Up*.081f-inside*.043f,c-Up*.081f+inside*.052f,c+Up*.081f-inside*.043f,c+Up*.081f+inside*.052f,zincDark,-tangent);
                for(int k=-1;k<=1;k+=2){
                    var r=c+tangent*(.006f*k);
                    var col=k*side<0?new Color(1,.32f,.062f):new Color(.95f,.94f,.85f);
                    prop.Quad(r-Up*.064f-inside*.028f,r-Up*.064f+inside*.038f,r+Up*.064f-inside*.028f,r+Up*.064f+inside*.038f,col,tangent*k);
                }
            }
        }
    }
    void Bolt(Vector3 p,Vector3 axis,float r){
        rail.Tube(p-axis*.005f,p+axis*.003f,r*1.32f,r*1.32f,zincDark,12);
        rail.Tube(p+axis*.003f,p+axis*.016f,r,r*.88f,zinc,6);
    }
    void Stone(Vector3 a,float size,Color c,int seed){
        var r=size*(seed%11==0?.72f:.34f);
        Vector3 top=a+Up*r*.51f+Fwd*r*.12f;
        for(int i=0;i<6;i++){
            Vector3 Rim(int j)=>a+Dir(j*PI/3f+seed)*(r*(1+.173f*Sin(seed+j*PI/3f)))+Up*(r*.14f*Cos(seed+j*PI/3));
            Vector3 left=Rim(i),right=Rim(i+1);
            Vector3 n=Vector3.Cross(right-left,top-left).normalized;
            if(n.y<0)n=-n;
            prop.Quad(left-Up*r,right-Up*r,left,right,c*.86f,Dir(i*PI/3+seed));
            prop.Quad(left,right,top,top,c,n);
        }
    }
}
}
