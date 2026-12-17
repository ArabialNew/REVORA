Shader "REVORA/Navigation" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline"}
  Pass {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Map); SAMPLER(sampler_Map);
   TEXTURE2D(_PassLine); SAMPLER(sampler_PassLine);
   float4 _VehicleCenter, _CarAxis;
   float4x4 _CarLocal;
   struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
   V vert(float3 p:POSITION){
      V o;
      float3 wp=TransformObjectToWorld(p);
      o.pos=TransformWorldToHClip(wp);
      float3 q=mul(_CarLocal,float4(wp,1)).xyz;
      o.uv.y=(q.y-.812-q.x*.011)/.108;
      o.uv.x=(q.x+.119-.007*o.uv.y)/.25;
      return o;
   }
   half4 frag(V i):SV_Target{
      float2 uv=i.uv;
      float2 p=(uv-float2(.62,.31))*float2(310,133);
      float2 world=_VehicleCenter.xz+p;
      float road=SAMPLE_TEXTURE2D(_PassLine,sampler_PassLine,float2((world.y+161)/5120,.5)).r;
      float d=abs(world.x-road);
      half3 c=SAMPLE_TEXTURE2D(_Map,sampler_Map,saturate(uv)).rgb;
      half3 teal=half3(.055,.81,.68);
      c+=teal*(1-smoothstep(0,8,d))*.21;
      c=lerp(c,teal,1-smoothstep(1.6,3,d));
      float2 arrow=float2(dot(p,float2(_CarAxis.y,-_CarAxis.x)),dot(p,_CarAxis.xy));
      float chevron=max(abs(arrow.x)*1.95+arrow.y-11,-arrow.y-3-abs(arrow.x)*.55);
      c=lerp(c,half3(.002,.012,.02),1-smoothstep(1,3,chevron));
      c=lerp(c,half3(1,.62,.18),1-smoothstep(-1,1,chevron));
      return half4(c*.79,1);
   }
   ENDHLSL
  }
 }
}
