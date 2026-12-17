Shader "REVORA/G90 Afterfire" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15"}
  Pass {
   Cull Off ZWrite Off Blend One One
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float _Burst;
   struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
   V vert(float3 p:POSITION,float2 uv:TEXCOORD0){
     V o;o.uv=uv;
     float t=sin(p.x*25+_Time.y*125);
     p.y+=uv.y*(.056+.02*t);
     p.z+=uv.y*(.105+.074*t);
     o.pos=TransformObjectToHClip(p);return o;
   }
   half4 frag(V i):SV_Target{
     float v=i.uv.y;
     float flame=saturate(1-v-abs(i.uv.x+.14*sin(v*13-_Time.y*180)));
     return half4(lerp(half3(.4,.8,4),half3(8,1.8,.12),saturate(v*3))*flame*_Burst,0);
   }
   ENDHLSL
  }
 }
}
