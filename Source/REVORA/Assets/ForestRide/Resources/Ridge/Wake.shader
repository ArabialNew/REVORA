Shader "REVORA/Displaced water" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-180"}
  Pass {
   Cull Off ZWrite Off Offset -1,-1
   Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_RidgeNoise);SAMPLER(sampler_RidgeNoise);
   #include "Assets/ForestRide/WaterFilm.hlsl"
   float _Wet;
   struct V {float4 pos:SV_POSITION;float3 w:TEXCOORD0;float2 band:TEXCOORD1;};
   V vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 tint:COLOR){
     V o;o.w=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.w);
     o.band=float2(uv.y*2-1,tint.a);return o;
   }
   half4 frag(V i):SV_Target{
     float pool=WaterDepth(i.w.xz);
     float grain=SAMPLE_TEXTURE2D_LOD(_RidgeNoise,sampler_RidgeNoise,i.w.xz/float2(12,48),0).r;
     float side=abs(i.band.x)+.16*(grain-.5);
     float fade=_Wet*i.band.y*(1-smoothstep(29,63,i.pos.w));
     float clearing=(1-smoothstep(.38,.87,side))*(.055+.23*pool);
     float lip=1-smoothstep(.02,.23,abs(side-.72));
     return half4(half3(.041,.058,.081)*lip*fade*grain*(.13+pool)*_Reflections,clearing*fade);
   }
   ENDHLSL
  }
 }
}
