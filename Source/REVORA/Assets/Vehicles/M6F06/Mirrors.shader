Shader "REVORA/Mirrors" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline"}
  Pass {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_GlassL); TEXTURE2D(_GlassC); TEXTURE2D(_GlassR); SAMPLER(sampler_GlassL);
   TEXTURECUBE(_RevoraForest);SAMPLER(sampler_RevoraForest);
   float4x4 _CarLocal;float _LiveMirrors;
   struct V {float4 pos:SV_POSITION;float3 uv:TEXCOORD0;float3 ray:TEXCOORD1;};
   V vert(float3 p:POSITION,float3 n:NORMAL){
     V o;float3 w=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(w);
     float3 q=mul(_CarLocal,float4(w,1)).xyz;
     float s=abs(q.x)<.4?0:sign(q.x);
     o.uv=float3(.5-(q.x-s*.969)*(s==0?4.05:5.7),.5+(q.y-(s==0?1.223:1.032))*(s==0?16:7.45),s);
     o.ray=reflect(-GetWorldSpaceNormalizeViewDir(w),TransformObjectToWorldNormal(n));
     return o;
   }
   half4 frag(V i):SV_Target{
     float2 uv=saturate(i.uv.xy);
     half3 col=SAMPLE_TEXTURECUBE_LOD(_RevoraForest,sampler_RevoraForest,i.ray,2).rgb*.09;
     if(_LiveMirrors>.5)col=i.uv.z<-.5?SAMPLE_TEXTURE2D(_GlassL,sampler_GlassL,uv).rgb:
       i.uv.z>.5?SAMPLE_TEXTURE2D(_GlassR,sampler_GlassL,uv).rgb:SAMPLE_TEXTURE2D(_GlassC,sampler_GlassL,uv).rgb;
     return half4(col*half3(.72,.83,.97)+half3(.004,.006,.011),1);
   }
   ENDHLSL
  }
 }
}
