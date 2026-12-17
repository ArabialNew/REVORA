Shader "Ridge/Horizon" {
SubShader{
 Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
 Cull Off ZWrite Off
 Pass{
 HLSLPROGRAM
 #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Assets/ForestRide/EveningSky.hlsl"
 struct OUT {float4 pos:SV_POSITION; float3 dir:TEXCOORD0;};
 OUT vert(float4 p:POSITION){OUT o;o.pos=TransformObjectToHClip(p.xyz);o.dir=p.xyz;return o;}
 float4 frag(OUT i):SV_Target{
    return float4(EveningSky(normalize(i.dir)),1);
 }
 ENDHLSL
 }
}
}
