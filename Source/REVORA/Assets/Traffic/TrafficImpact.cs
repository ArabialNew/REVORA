using UnityEngine;
namespace Revora {
    public sealed class TrafficImpact:MonoBehaviour {
        public float Release;
        public bool Hit;
        void OnCollisionEnter(Collision impact){
            if(impact.impulse.sqrMagnitude<350*350)return;
            Release=Time.time+Mathf.Clamp(impact.relativeVelocity.magnitude*.083f,.42f,2.65f);
            Hit=true;
        }
    }
}
