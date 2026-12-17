using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Revora {
    // One projection per active road. The CPU and both road shaders sample
    // the same two periodic noise octaves, including across origin shifts.
    public sealed class WetRoad {
        readonly Transform root;
        readonly Material road;
        readonly bool highway;
        Camera camera;
        RenderTexture map;
        public Camera Camera=>camera;
        public WetRoad(Transform parent,Material surface,bool city=true){root=parent;road=surface;highway=city;}
        public static float Water(Vector3 p){
            var tex=CedarWalk.Noise;
            if(!tex)return 0;
            float film=tex.GetPixelBilinear(p.x/512,p.z/1024).r*.74f+
                tex.GetPixelBilinear(p.x/128,p.z/256).r*.26f;
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.436f,.737f,film));
        }
        float Height(float z)=>highway?Expressway.Height(z):ForestPass.Surface(ForestPass.Center(z),z)-.014f;
        public void Refresh(Camera eye,bool active){
            if(!active){
                if(camera)camera.enabled=false;
                road.SetVector("_WetEye",Vector4.zero);
                return;
            }
            if(!camera){
                camera=new GameObject("Wet pavement").AddComponent<Camera>();
                camera.transform.SetParent(root,false);
                camera.depth=-20;
                camera.nearClipPlane=.064f;camera.farClipPlane=highway?225:112;
                camera.cullingMask=1|(1<<8)|(1<<12);
                camera.allowMSAA=false;camera.allowHDR=true;
                var data=camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing=data.renderShadows=data.requiresDepthTexture=data.requiresColorTexture=false;
            }
            int width=Mathf.Clamp(eye.pixelWidth/2,480,960);
            int height=Mathf.Max(180,Mathf.RoundToInt(width/eye.aspect));
            if(!map || map.width!=width || map.height!=height){
                Release();
                map=new RenderTexture(width,height,16,RenderTextureFormat.DefaultHDR){
                    name="Wet pavement • reflected scene",filterMode=FilterMode.Trilinear,
                    useMipMap=true,autoGenerateMips=true,wrapMode=TextureWrapMode.Clamp
                };
                camera.targetTexture=map;
                road.SetTexture("_WetMirror",map);
            }
            var t=eye.transform;
            var pos=t.position;
            // Fit a tangent over the foreground instead of copying individual
            // road normals. Bumps must not move the reflected horizon.
            float z=pos.z+t.forward.z*(highway?7:4);
            float span=highway?6:3;
            var point=new Vector3(pos.x,Height(z),z);
            var up=new Vector3(0,2*span,Height(z-span)-Height(z+span)).normalized;
            point.y-=Mathf.Max(0,.24f-Vector3.Dot(pos-point,up));
            var reflected=pos-up*(2*Vector3.Dot(pos-point,up));
            // Reflect the vertical screen axis too, keeping the view right handed.
            camera.transform.SetPositionAndRotation(reflected,Quaternion.LookRotation(
                Vector3.Reflect(t.forward,up),-Vector3.Reflect(t.up,up)));
            camera.fieldOfView=Mathf.Min(130,eye.fieldOfView+9);
            camera.aspect=eye.aspect;
            camera.ResetProjectionMatrix();
            var view=camera.worldToCameraMatrix;
            var n=view.MultiplyVector(up);
            var p=view.MultiplyPoint(point-up*.09f);
            camera.projectionMatrix=camera.CalculateObliqueMatrix(new Vector4(n.x,n.y,n.z,-Vector3.Dot(n,p)));
            road.SetMatrix("_WetProjection",camera.projectionMatrix*view);
            road.SetVector("_WetEye",new Vector4(pos.x,pos.y,pos.z,highway?136:75));
            camera.enabled=true;
            #if UNITY_EDITOR
            if(Application.isBatchMode){camera.enabled=false;camera.Render();}
            #endif
        }
        public void Release(){
            if(camera)camera.targetTexture=null;
            if(map){map.Release();Object.Destroy(map);map=null;}
        }
    }
}
