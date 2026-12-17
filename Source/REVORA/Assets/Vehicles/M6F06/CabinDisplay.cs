using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Revora {
    public sealed class CabinDisplay:MonoBehaviour {
        readonly Camera[] cams=new Camera[3];
        readonly RenderTexture[] maps=new RenderTexture[3];
        static readonly string[] Names={"_GlassL","_GlassC","_GlassR"};
        void Create(int i){
            var cam=cams[i]=new GameObject(Names[i]).AddComponent<Camera>();
            cam.transform.SetParent(transform,false);
            int side=i-1;
            cam.transform.localPosition=side==0?new Vector3(0,1.21f,.33f):new Vector3(side*1.012f,1.046f,.478f);
            cam.transform.localRotation=Quaternion.Euler(5,180-side*18,0);
            cam.cullingMask=~((1<<9)|(1<<11)|(1<<5));
            cam.depth=-10-i;cam.nearClipPlane=.04f;cam.farClipPlane=114;
            cam.allowHDR=false;cam.allowMSAA=false;cam.fieldOfView=side==0?24:43;
            var data=cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=data.renderShadows=data.requiresDepthTexture=data.requiresColorTexture=false;
        }
        public void Refresh(bool enabledView,bool highway,int quality){
            Shader.SetGlobalMatrix("_CarLocal",transform.worldToLocalMatrix);
            Shader.SetGlobalFloat("_LiveMirrors",enabledView?1:0);
            for(int i=0;i<3;i++){
                if(!enabledView){if(cams[i])cams[i].enabled=false;continue;}
                if(!cams[i])Create(i);
                var c=cams[i];
                c.farClipPlane=highway?(quality==2?246:166):114;
                int width=(quality==2?512:256)*(i==1?2:1);
                if(!maps[i] || maps[i].width!=width){
                    Release(i);
                    maps[i]=new RenderTexture(width,i==1?width/4:width*3/4,16,RenderTextureFormat.ARGB32){wrapMode=TextureWrapMode.Clamp};
                    c.targetTexture=maps[i];Shader.SetGlobalTexture(Names[i],maps[i]);
                }
                c.enabled=true;
                #if UNITY_EDITOR
                if(Application.isBatchMode){c.enabled=false;c.Render();}
                #endif
            }
        }
        void Release(int i){
            if(cams[i])cams[i].targetTexture=null;
            if(maps[i]){maps[i].Release();Destroy(maps[i]);}
        }
        void OnDestroy(){for(int i=0;i<3;i++)Release(i);}
    }
}
