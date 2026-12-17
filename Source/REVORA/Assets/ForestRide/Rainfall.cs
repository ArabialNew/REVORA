using UnityEngine;
using UnityEngine.Rendering;
namespace Revora {
    public sealed class Rainfall:MonoBehaviour {
        ParticleSystem rain;
        Material drops;
        public void Shift(Vector3 delta)=>Translate(rain,delta);
        public static void Translate(ParticleSystem effect,Vector3 delta){
            if(!effect || !effect.isPlaying || effect.particleCount==0)return;
            var particles=new ParticleSystem.Particle[effect.particleCount];
            int count=effect.GetParticles(particles);
            for(int i=0;i<count;i++)particles[i].position+=delta;
            effect.SetParticles(particles,count);
        }
        public void Set(bool active){
            if(!rain && !active)return;
            if(!rain){
                rain=new GameObject("Rain"){layer=13}.AddComponent<ParticleSystem>();
                rain.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                rain.transform.SetParent(transform,false);
                var main=rain.main;main.startLifetime=.71f;main.startSpeed=0;main.startSize=new ParticleSystem.MinMaxCurve(.006f,.019f);
                main.maxParticles=8800;main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.startColor=new ParticleSystem.MinMaxGradient(new Color(.56f,.67f,.83f,.15f),new Color(.76f,.8f,.9f,.38f));
                var shape=rain.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(31,4,50);
                var emission=rain.emission;emission.rateOverTime=11900;
                var velocity=rain.velocityOverLifetime;velocity.enabled=true;
                velocity.space=ParticleSystemSimulationSpace.World;
                velocity.x=new ParticleSystem.MinMaxCurve(-2.2f,-1.2f);velocity.y=new ParticleSystem.MinMaxCurve(-26,-19);velocity.z=new ParticleSystem.MinMaxCurve(.3f,1.25f);
                var renderer=rain.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.lengthScale=3;renderer.velocityScale=.0065f;
                renderer.cameraVelocityScale=.003f;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                drops=new Material(Resources.Load<Shader>("Ridge/Rain"));renderer.sharedMaterial=drops;
            }
            if(active && !rain.isPlaying)rain.Play();
            if(!active)rain.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        public void Track(M6Drive car){
            if(!rain || Prefs.Weather!=2)return;
            var p=car.transform.position;
            rain.transform.position=p+Vector3.up*10+car.transform.forward*9+car.Velocity*.39f;
            rain.transform.rotation=Quaternion.Euler(0,car.transform.eulerAngles.y,0);
            var emission=rain.emission;
            emission.enabled=!car.City || !Expressway.Tunnel(p.z+car.Velocity.z*.39f);
        }
        void OnDestroy(){if(drops)Destroy(drops);}
    }
}
