Shader "REVORA/Leaf and wood" {
 SubShader{
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest"}
  Pass{
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float _Sunset;
   struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
   V vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR){
     V o;o.pos=TransformObjectToHClip(p);o.uv=uv;o.color=color;return o;
   }
   half4 frag(V i):SV_Target{
     float2 q=i.uv*2-1;
     float leaf=step(.7,i.color.a);
     clip(lerp(.21*(1-.65*q.y),.56*(1-q.y*q.y),leaf)-abs(q.x));
     return half4(i.color.rgb*(.43+.4*_Sunset+.18*q.x),1);
   }
   ENDHLSL
  }
 }
}
