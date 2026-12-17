using UnityEngine;
using UnityEngine.Rendering;

namespace Revora {
    public sealed class BreakBurst:MonoBehaviour {
        ParticleSystem pieces;
        Material material;
        public int Count=>pieces?pieces.particleCount:0;
        void Awake(){
            pieces=new GameObject("Shoulder debris").AddComponent<ParticleSystem>();
            pieces.transform.SetParent(transform,false);
            pieces.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=pieces.main;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=680;main.gravityModifier=1;
            var emission=pieces.emission;emission.enabled=false;
            var shape=pieces.shape;shape.enabled=false;
            var spin=pieces.rotationOverLifetime;spin.enabled=true;
            spin.z=new ParticleSystem.MinMaxCurve(-15,15);
            var size=pieces.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,1),new Keyframe(.65f,1),new Keyframe(1,0)));
            var r=pieces.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.sharedMaterial=material=new Material(Resources.Load<Shader>("Ridge/Chips"));
            pieces.Play();
        }
        public void Scatter(Vector3 p,Vector3 velocity,bool bush){
            for(int j=0;j<(bush?45:24);j++){
                bool leaf=bush && j%5!=0;
                Color tint=leaf?new Color(.38f,.62f,.22f):new Color(.94f,.7f,.42f);
                tint*=Random.Range(.63f,1.14f);tint.a=leaf?1:.4f;
                float lift=Random.Range(1.7f,5.3f);
                pieces.Emit(new ParticleSystem.EmitParams{
                    position=p+Random.insideUnitSphere*.16f,
                    velocity=velocity*Random.Range(.1f,.68f)+new Vector3(Random.Range(-3.2f,3.2f),lift,Random.Range(-2.2f,2.2f)),
                    rotation=Random.Range(0,360),startColor=tint,startLifetime=.19f+lift*.19f,
                    startSize=Random.Range(.04f,leaf?.16f:.125f)
                },1);
            }
        }
        void OnDestroy(){Destroy(material);}
    }
}
