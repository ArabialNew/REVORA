Shader "REVORA/Rain" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent"}
  Pass {
   Blend SrcAlpha One
   ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    float _Highway,_RevoraBeams;
    float4 _VehicleCenter,_CarAxis;
    struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 col:COLOR;};
   V vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 col:COLOR){
     V o;o.pos=TransformObjectToHClip(p);o.uv=uv;o.col=col;
      float3 w=TransformObjectToWorld(p);
      float2 d=w.xz-_VehicleCenter.xz;
      float z=dot(d,_CarAxis.xy),x=abs(dot(d,_CarAxis.yx*float2(1,-1)));
      float beam=smoothstep(2,5,z)*(1-smoothstep(1,2.9,w.y-_VehicleCenter.y))*saturate(1-x/max(1,.65*z));
      float tunnel=frac(w.z/4096)*32;
      o.col.a*=1-_Highway*smoothstep(9.99,10.01,tunnel)*(1-smoothstep(12.99,13.01,tunnel));
      o.col.a*=smoothstep(1.8,4,o.pos.w)*(1-smoothstep(14,32,o.pos.w))*(.62+beam*_RevoraBeams);
      return o;
   }
   half4 frag(V i):SV_Target{
     float2 q=abs(i.uv*2-1);
      return half4(i.col.rgb,i.col.a*exp2(-q.x*q.x*5)*(1-q.y*q.y));
   }
   ENDHLSL
  }
 }
}
