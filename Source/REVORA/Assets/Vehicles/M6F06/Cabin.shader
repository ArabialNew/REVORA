Shader "REVORA/Cabin trim" {
 Properties {
    _BaseMap("Trim",2D)="white" {}
    _BaseColor("Dye",Color)=(1,1,1,1)
    _Sheen("Finish",Float)=1
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-10"}
  Cull Off
  Pass {
   Tags {"LightMode"="UniversalForwardOnly"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
    half _Sheen;
   CBUFFER_END
   float4x4 _CarLocal;
   float4 _CabinSun;
   float _CabinPower;
   struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 p:TEXCOORD1; half3 n:TEXCOORD2; float3 eye:TEXCOORD3;};
   V vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0){
     V o;
     float3 world=TransformObjectToWorld(p);
     o.pos=TransformWorldToHClip(world);
     o.p=mul(_CarLocal,float4(world,1)).xyz;
     o.n=mul((float3x3)_CarLocal,TransformObjectToWorldNormal(n));
     o.eye=mul((float3x3)_CarLocal,GetCameraPositionWS()-world);
     o.uv=uv;
     return o;
   }
   half4 frag(V i):SV_Target {
     half3 n=normalize(i.n),v=normalize(i.eye);
     half3 dye=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
     float3 p=i.p;
     half sky=saturate(n.y*.58+n.z*.24+.42);
     half window=smoothstep(.35,1.02,p.y);
     half edge=1-abs(dot(n,v));
     half3 light=half3(.032,.041,.070)+half3(.13,.21,.38)*sky*window;
     // Broad moving highlights, attenuated under the roof and below the belt line.
     half street=_CabinSun.w*window*saturate(.31+.69*dot(n,_CabinSun.xyz));
     half3 warm=half3(1,.58,.29);
     light+=warm*street;
     half spec=pow(saturate(dot(n,normalize(v+_CabinSun.xyz))),24)*street;
     half highlight=pow(saturate(dot(n,normalize(v+half3(-.44,.85,.29)))),17);
     half3 col=dye*light+_Sheen*(.043*warm*spec+half3(.032,.057,.091)*(sky*edge*edge+.66*highlight))*window;
     // Indirect light from the instrument recess and centre display.
     float3 panel=p-float3(-.395,.91,.56),map=p-float3(0,.935,.64);
     half3 bounce=half3(.012,.028,.060)/(1+24*dot(panel,panel))
                 +half3(.004,.023,.032)/(1+27*dot(map,map));
     // A recessed amber wash along the doors and passenger fascia.
     float band=p.y-.785-.024*p.z;
     half door=smoothstep(.68,.77,abs(p.x));
     half fascia=smoothstep(.44,.55,p.z)*smoothstep(.09,.24,p.x);
     half trim=max(door,fascia)*(1-smoothstep(.86,1.04,abs(p.x)));
     half wash=trim*(.033/(1+band*band*600)+.46/(1+band*band*230000));
     col+=_CabinPower*(bounce*(.07+.45*saturate(n.z)+.18*sky)+wash*half3(1,.19,.032));
     return half4(col,1);
   }
   ENDHLSL
  }
 }
}
