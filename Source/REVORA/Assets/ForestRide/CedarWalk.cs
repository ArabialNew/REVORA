using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Revora {
    // The existing scene references this component by its original GUID.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CedarWalk : MonoBehaviour {
        ForestPass landscape;
        public static Texture2D Noise {get;private set;}
        public WetRoad Reflection=>landscape.Reflection;
        public bool Streaming=>landscape.Streaming;
        public void Follow(float z)=>landscape.Follow(z);
        public void Show(bool value)=>landscape.Show(value);
        void Awake(){
            var camera = Camera.main;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 110f;
            camera.fieldOfView = 65f;
            var optics=camera.GetUniversalAdditionalCameraData();
            optics.renderPostProcessing=true;
            optics.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
            optics.requiresDepthTexture=false;
            optics.requiresColorTexture=false;
            RenderSettings.skybox = new Material(Resources.Load<Shader>("Ridge/Horizon"));
            RenderSettings.fog = false;
            Shader.SetGlobalFloat("_Walking",1);
            // Hardware bilinear filtering interpolates four lattice corners per sample.
            var noise=Noise=new Texture2D(256,256,TextureFormat.R8,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat};
            var bytes=new byte[256*256];
            new System.Random(812).NextBytes(bytes);
            noise.SetPixelData(bytes,0);
            noise.Apply(false,false);
            Shader.SetGlobalTexture("_RidgeNoise",noise);
            var unused = new Vector4(100000,100000,100000,0);
            Shader.SetGlobalVector("_RearHub",unused);
            Shader.SetGlobalVector("_FrontHub",unused);
            const float z = 8;
            float x = ForestPass.Center(z)+.52f;
            camera.transform.SetPositionAndRotation(new Vector3(x,ForestPass.Surface(x,z)+1.68f,z),Quaternion.Euler(4,6,0));
            landscape = new ForestPass(true);
            landscape.Follow(z);
        }
        void OnDestroy(){
            landscape?.Reflection.Release();
            Shader.SetGlobalFloat("_Walking",0);Shader.SetGlobalTexture("_RidgeNoise",null);Destroy(Noise);Noise=null;
        }
    }
}
