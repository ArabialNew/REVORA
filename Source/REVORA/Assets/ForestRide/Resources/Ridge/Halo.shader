Shader "Ridge/Light scatter" {
 SubShader {
  Tags { "Queue"="Transparent+15" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Blend One One
   ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 color:COLOR;};
   V vert(float3 center:POSITION,float2 corner:TEXCOORD0,half4 tint:COLOR){
      V o;
      float3 p=TransformWorldToView(center);
      float size=tint.a;
      o.color=tint.rgb*(1-smoothstep(69,107,-p.z));
      // Move the lens glow toward the eye along its own ray so the bumper
      // cannot cut a hard crescent through the haze.
      p*=1-min(.45,(size<1?.49:.13)/max(.1,-p.z));
      p.xy+=corner*size;
      o.pos=mul(UNITY_MATRIX_P,float4(p,1));
      o.uv=corner;
      return o;
   }
   half4 frag(V i):SV_Target{
      float r2=dot(i.uv,i.uv);
      float haze=exp2(-r2*7)*.115+exp2(-r2*37)*.21+exp2(-r2*340)*1.3;
      float streak=exp2(-abs(i.uv.y)*180-i.uv.x*i.uv.x*5)*.24;
      return half4(i.color*(haze+streak),0);
   }
   ENDHLSL
  }
 }
}
