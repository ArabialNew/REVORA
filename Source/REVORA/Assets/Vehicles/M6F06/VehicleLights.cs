using System.Collections.Generic;
using UnityEngine;

namespace Revora {
    [DisallowMultipleComponent, ExecuteAlways]
    public sealed class VehicleLights : MonoBehaviour {
        [Header("Exterior lights")]
        public bool runningLights=true;
        public bool lowBeam;
        public bool brake;
        public bool reverse;
        public bool leftIndicator;
        public bool rightIndicator;
        [Tooltip("Flash the selected indicators in Play mode.")]
        public bool blinkInPlay=true;
        [Range(.5f,2.2f)] public float flashesPerSecond=1.45f;
        [SerializeField] public Light[] projectors;
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        static readonly Color Amber=new Color(1f,.25f,.008f,1);
        static readonly Color Red=new Color(1f,.009f,.003f,1);
        static readonly Color Warm=new Color(1f,.78f,.51f,1);
        static readonly Color White=new Color(.73f,.86f,1f,1);
        struct Channel {
            public Renderer renderer;
            public int index;
            public string material;
        }
        readonly List<Channel> channels=new List<Channel>();
        MaterialPropertyBlock block;
        int previous=-1;
        public static bool IsLamp(string name) {
            switch(name) {
                case "DRL":case "xenon":case "Light guide":case "Stop":case "Reverse":
                case "Turn L":case "Turn R":case "Signal lens L":case "Signal lens R":
                case "Plate light":return true;
                default:return false;
            }
        }
        void OnEnable() { Bind(); }
        void OnValidate() { previous=-1; }
        void OnDisable() {
            if(projectors!=null) foreach(var spot in projectors) if(spot)spot.enabled=false;
            foreach(var slot in channels) if(slot.renderer) slot.renderer.SetPropertyBlock(null,slot.index);
            previous=-1;
        }
        public void Bind() {
            if(block==null) block=new MaterialPropertyBlock();
            channels.Clear();
            foreach(var r in GetComponentsInChildren<MeshRenderer>(true)) {
                var materials=r.sharedMaterials;
                for(int i=0;i<materials.Length;i++) {
                    if(!materials[i] || !IsLamp(materials[i].name))continue;
                    channels.Add(new Channel{renderer=r,index=i,material=materials[i].name});
                }
            }
            previous=-1;
            Apply();
        }
        public int SlotCount => channels.Count;
        public bool Flash=>!blinkInPlay || !Application.IsPlaying(gameObject) || Mathf.Repeat(Time.time*flashesPerSecond,1f)<.5f;
        void LateUpdate() { Apply(); }
        public void Apply() {
            bool flash=Flash;
            bool left=flash && leftIndicator, right=flash && rightIndicator;
            bool park=runningLights||lowBeam;
            int bits=(park?1:0)|(lowBeam?2:0)|(brake?4:0)|(reverse?8:0)|(left?16:0)|(right?32:0);
            if(previous==bits)return;
            previous=bits;
            if(projectors!=null)foreach(var spot in projectors) if(spot)spot.enabled=lowBeam;
            foreach(var c in channels) {
                if(!c.renderer)continue;
                Color light=Color.black;
                switch(c.material) {
                    case "DRL":if(park)light=White*2.7f;break;
                    case "xenon":if(lowBeam)light=White*9f;break;
                    case "Light guide":if(park)light=Red*2.65f;break;
                    case "Stop":if(brake)light=Red*4.5f;else if(park)light=Red*.18f;break;
                    case "Reverse":if(reverse)light=Warm*3.1f;break;
                    case "Turn L":case "Signal lens L":if(left)light=Amber*3.5f;break;
                    case "Turn R":case "Signal lens R":if(right)light=Amber*3.5f;break;
                    case "Plate light":if(park)light=Warm*1.35f;break;
                }
                block.Clear();
                c.renderer.GetPropertyBlock(block,c.index);
                block.SetVector(Emission,light);
                c.renderer.SetPropertyBlock(block,c.index);
            }
        }
    }
}
