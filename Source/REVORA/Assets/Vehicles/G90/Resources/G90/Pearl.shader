Shader "REVORA/G90 Pearl" {
 Properties {
    _MainTex("Diffuse",2D)="white"{}
    _Tone("Finish",Color)=(1,1,1,1)
    _Gloss("Gloss",Float)=.1
    _Lit("Backlight",Float)=0
    _EmissionColor("Lamp",Color)=(0,0,0,0)
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Assets/ForestRide/BayGlints.hlsl"
   float4 _Accent;
   float _CustomAccent,_Sunset;
   float _Reflections;
   TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
   TEXTURECUBE(_RevoraForest);SAMPLER(sampler_RevoraForest);
   float4 _NearestLamp;
   half _CabinPower;
   CBUFFER_START(UnityPerMaterial)
    half4 _Tone,_EmissionColor;
    half _Gloss,_Lit;
   CBUFFER_END
   struct V {float4 pos:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;};
   V vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0){
     V o;o.w=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.w);
     o.n=TransformObjectToWorldNormal(n);o.uv=uv;return o;
   }
   half4 frag(V i):SV_Target{
     float3 n=normalize(i.n),v=GetWorldSpaceNormalizeViewDir(i.w),r=reflect(-v,n);
     float3 lamp=_NearestLamp.xyz-i.w;
     half falloff=saturate(72/(1+dot(lamp,lamp)));
     half3 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
     half3 gold=half3(1,.59,.27)*falloff;
     half3 light=half3(.105,.157,.246)*(.78+.57*n.y)+gold*(.07+.55*saturate(dot(n,normalize(lamp))));
     half3 env=min(2,SAMPLE_TEXTURECUBE_LOD(_RevoraForest,sampler_RevoraForest,r,3.8-3.1*_Gloss).rgb);
     half edge=pow(1-saturate(abs(dot(n,v))),4);
     half spec=saturate(dot(r,normalize(lamp)));
     half3 reflectance=env*half3(.045,.089,.16)*(1-.81*_Highway)+gold*(5*pow(spec,330)+.22*pow(spec,26));
     if(_Highway>.5 && _Gloss>.3)reflectance+=BayGlints(i.w,r,3.4-2.25*_Gloss)*.62;
     half3 base=tex*_Tone.rgb;
     if(_Gloss>.99)base=(.19+.81*tex)*_Tone.rgb;
     Light sun=GetMainLight(TransformWorldToShadowCoord(i.w));
     light+=sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction))*.21;
     light+=_Sunset*half3(.15,.077,.046)*saturate(.5+n.y);
     half3 horizon=lerp(half3(.034,.074,.154),half3(.57,.232,.119),_Sunset);
     reflectance+=horizon*(1-smoothstep(.02,.33,abs(r.y-.11)));
     half3 col=base*light+reflectance*_Gloss*(.22+1.11*edge)*_Reflections;
     if(_Gloss>.94)col+=sun.color*sun.shadowAttenuation*pow(saturate(dot(r,sun.direction)),165)*.67;
     if(_Lit>2)tex=lerp(tex,_Accent.rgb*max(tex.r,max(tex.g,tex.b)),_CustomAccent);
     col+=_EmissionColor.rgb+_Lit*tex*(.43+.57*_CabinPower);
     return half4(col,1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}
