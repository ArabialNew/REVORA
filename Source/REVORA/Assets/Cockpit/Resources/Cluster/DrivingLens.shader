Shader "REVORA/Driving lens" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline"}
  Pass {
   Cull Off ZTest Always ZWrite Off
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex Vert
   #pragma fragment Fragment
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   TEXTURE2D_X(_FlowMotion);
   float4 _ExposureTravel;
   float4x4 _CarLocal;
   float _DialGlass;
   half3 ReadColor(float2 uv){return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0).rgb;}
   half4 Fragment(Varyings i):SV_Target{
     float2 uv=i.texcoord;
     half3 source=ReadColor(uv);
     float2 pixels=_ScaledScreenParams.xy;
     float2 panel=float2(1-uv.x,uv.y);
     #if UNITY_UV_STARTS_AT_TOP
     if(_ProjectionParams.x>0)panel.y=1-panel.y;
     #endif
     panel*=pixels/min(pixels.x/1280,pixels.y/720);
     float radius=length(panel-float2(109.44,93.44));
     float digits=length(max(0,abs(panel-float2(70,46))-float2(46,17)));
     float mask=1-min(smoothstep(69,101,radius),smoothstep(5,22,digits));
     [branch] if(_DialGlass>.5 && mask>0){
       half3 frost=source*2;
       [unroll] for(int j=0;j<16;j++){
         float a=j*2.399963;
         frost+=ReadColor(uv+float2(cos(a),sin(a))*sqrt(j+.6)*.00185*float2(pixels.y/pixels.x,1));
       }
       half3 backing=frost*(.61/18)+half3(.003,.005,.009);
       return half4(lerp(source,backing,mask),1);
     }
     if(_ExposureTravel.w<=0)return half4(source,1);
     float z=SampleSceneDepth(uv);
     float depth=LinearEyeDepth(z,_ZBufferParams);
     if(depth<1.6 || depth>180)return half4(source,1);
     float3 p=ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP);
     float3 car=mul(_CarLocal,float4(p,1)).xyz;
     if(all(abs(car-float3(0,.84,0))<float3(1.11,.784,2.60)))return half4(source,1);
     // Subtract projected traffic velocity before limiting the blur radius.
     // A car keeping pace stays sharp while its wheels continue to rotate.
     float4 a=TransformWorldToHClip(p);
     float4 dclip=mul(UNITY_MATRIX_VP,float4(_ExposureTravel.xyz,0));
     float2 flow=SAMPLE_TEXTURE2D_X_LOD(_FlowMotion,sampler_PointClamp,uv,0).rg;
     float2 travel=((dclip.xy-dclip.w*a.xy/a.w)/a.w-flow*_ExposureTravel.w)*.5;
     #if UNITY_UV_STARTS_AT_TOP
     travel.y=-travel.y;
     #endif
     float len=length(travel*pixels);
     if(len<.6)return half4(source,1);
     travel*=min(1,pixels.y*.016/len);
     half3 sum=source;
     float total=1;
     [unroll] for(int k=-5;k<=5;k++){
       if(k==0)continue;
       float2 sampleUv=uv+travel*(k*.1);
       float d=LinearEyeDepth(SampleSceneDepth(sampleUv),_ZBufferParams);
       float weight=(1-.012*k*k)*(1-smoothstep(.04,.19,abs(d-depth)/depth));
       sum+=ReadColor(sampleUv)*weight;
       total+=weight;
     }
     return half4(lerp(source,sum/total,smoothstep(.6,2.5,len)),1);
   }
   ENDHLSL
  }
 }
}
