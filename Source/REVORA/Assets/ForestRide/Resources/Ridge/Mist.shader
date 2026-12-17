Shader "REVORA/Wheel mist"{
 Properties{_Spray("Droplets",Float)=0}
 SubShader{
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3"}
  Pass{
   ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_RidgeNoise);SAMPLER(sampler_RidgeNoise);
   float _Spray,_Sunset;
   struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
   V vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR){
     V o;o.pos=TransformObjectToHClip(p);o.uv=uv;o.color=color;
     o.color.a*=smoothstep(.46,2,o.pos.w)*(1-smoothstep(29,48,o.pos.w));return o;
   }
   half4 frag(V i):SV_Target{
     float2 q=i.uv*2-1;
     half noise=SAMPLE_TEXTURE2D_LOD(_RidgeNoise,sampler_RidgeNoise,i.uv*.042,0).r;
     half wisps=SAMPLE_TEXTURE2D_LOD(_RidgeNoise,sampler_RidgeNoise,i.uv*.093+_Time.y*.015,0).r;
     float soft=saturate(1-dot(q,q));
     half opacity=lerp(soft*soft*(.18+.82*noise+.45*wisps),soft,_Spray);
     return half4(i.color.rgb*(.54+.48*_Sunset+_Spray*.68),opacity*i.color.a);
   }
   ENDHLSL
  }
 }
}
