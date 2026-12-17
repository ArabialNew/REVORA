using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Revora {
    // Draw once, after glass and traffic but before tonemapping and the
    // independent HUD canvas. No history textures to invalidate on rebasing.
    public sealed class DrivingLens:ScriptableRenderPass {
        readonly Camera eye;
        readonly Material lens;
        readonly ShaderTagId motionTag=new("RevoraTrafficMotion");
        static readonly int FlowMap=Shader.PropertyToID("_FlowMotion");
        bool active,trafficMotion;
        public int Frames {get;private set;}
        public DrivingLens(Camera camera){
            eye=camera;
            lens=new Material(Resources.Load<Shader>("Cluster/DrivingLens"));
            renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            RenderPipelineManager.beginCameraRendering+=Enqueue;
        }
        public void Close(){
            RenderPipelineManager.beginCameraRendering-=Enqueue;
            Object.Destroy(lens);
        }
        public void Set(M6Drive car,int blur,bool dial,bool traffic){
            float shutter=blur switch {1=>.0045f,2=>.008f,3=>.013f,_=>0};
            shutter*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(30,125,car.Kmh));
            active=dial || shutter>0;
            trafficMotion=traffic && shutter>0;
            if(!active)return;
            Vector3 shift=car.Velocity*shutter;
            lens.SetVector("_ExposureTravel",new Vector4(shift.x,shift.y,shift.z,shutter));
            lens.SetFloat("_DialGlass",dial?1:0);
        }
        void Enqueue(ScriptableRenderContext context,Camera camera){
            if(active && camera==eye)camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }
        class Draw {
            public TextureHandle source,motion;
            public Material lens;
        }
        class Flow {
            public RendererListHandle vehicles;
        }
        TextureHandle Motion(RenderGraph graph,ContextContainer frameData,UniversalResourceData data){
            if(!trafficMotion)return graph.defaultResources.blackTexture;
            var desc=graph.GetTextureDesc(data.activeColorTexture);
            desc.name="Traffic velocity";desc.format=GraphicsFormat.R16G16_SFloat;
            desc.clearBuffer=true;desc.clearColor=Color.clear;
            var motion=graph.CreateTexture(desc);
            var draw=new DrawingSettings(motionTag,new SortingSettings(eye));
            var filter=new FilteringSettings(RenderQueueRange.transparent,1<<12);
            var list=new RendererListParams(frameData.Get<UniversalRenderingData>().cullResults,draw,filter);
            using(var builder=graph.AddRasterRenderPass<Flow>("REVORA • traffic motion",out var pass)){
                pass.vehicles=graph.CreateRendererList(list);
                builder.UseRendererList(pass.vehicles);
                builder.SetRenderAttachment(motion,0,AccessFlags.Write);
                builder.SetRenderAttachmentDepth(data.activeDepthTexture,AccessFlags.Read);
                builder.SetRenderFunc(static (Flow flow,RasterGraphContext ctx)=>ctx.cmd.DrawRendererList(flow.vehicles));
            }
            return motion;
        }
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData){
            var data=frameData.Get<UniversalResourceData>();
            if(data.isActiveTargetBackBuffer || !data.cameraDepthTexture.IsValid())return;
            var input=data.activeColorTexture;
            var motion=Motion(graph,frameData,data);
            var desc=graph.GetTextureDesc(input);
            desc.name="Driving lens";desc.clearBuffer=false;
            var output=graph.CreateTexture(desc);
            using(var builder=graph.AddRasterRenderPass<Draw>("REVORA • driving lens",out var pass)){
                pass.source=input;pass.lens=lens;pass.motion=motion;
                builder.UseTexture(input);
                builder.UseTexture(motion);
                builder.UseTexture(data.cameraDepthTexture);
                builder.SetRenderAttachment(output,0,AccessFlags.Write);
                builder.SetRenderFunc(static (Draw draw,RasterGraphContext ctx)=>{
                    draw.lens.SetTexture(FlowMap,draw.motion);
                    Blitter.BlitTexture(ctx.cmd,draw.source,new Vector4(1,1,0,0),draw.lens,0);
                });
            }
            data.cameraColor=output;
            Frames++;
        }
    }
}
