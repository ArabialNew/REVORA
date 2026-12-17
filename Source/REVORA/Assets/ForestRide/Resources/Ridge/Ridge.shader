Shader "Ridge/Light" {
Properties {
 _MainTex("Albedo",2D)="white" {}
 _Mask("Opacity",2D)="white" {}
 _Extra("Surface",2D)="white" {}
 _WetMirror("Wet road",2D)="black" {}
 _Mode("Material family",Float)=0
}
SubShader{
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Cull Off
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
 TEXTURE2D(_Extra); SAMPLER(sampler_Extra);
 CBUFFER_START(UnityPerMaterial)
 float _Mode;
 CBUFFER_END
  float4 _RearHub, _FrontHub;
  float4 _VehicleCenter;
  float4 _CarAxis; // forward.xz, half track and half wheelbase
  float _RevoraBeams;
   float _Wet,_Sunset,_Rain;
   float4 _PassLamps[7];
   float _NightDetail;
  float _FirstLamp, _Tail, _CarSlope;
 float _Walking;
 struct IN { float4 pos:POSITION; float3 normal:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; };
 struct OUT {float4 pos:SV_POSITION; float3 wp:TEXCOORD0; half3 n:TEXCOORD1; half4 c:COLOR; float2 uv:TEXCOORD2; };
  TEXTURE2D(_RidgeNoise); SAMPLER(sampler_RidgeNoise);
  #include "Assets/ForestRide/WaterFilm.hlsl"
 float noise(float2 p){
    float2 f=frac(p);
    return SAMPLE_TEXTURE2D_LOD(_RidgeNoise,sampler_RidgeNoise,(floor(p)+f*f*(3-2*f)+.5)/256.,0).r;
 }
 OUT vert(IN v){
  OUT o;
  o.wp=TransformObjectToWorld(v.pos.xyz);
  if(_Mode==3||_Mode==5.5){
    float breeze=.024*sin(o.wp.x*.72+o.wp.z*.51+_Time.y*1.58)+.017*sin(o.wp.z*1.41+_Time.y*.82);
    o.wp.x+=breeze*max(0.,v.uv.y);
  }
    o.pos=TransformWorldToHClip(o.wp); o.n=TransformObjectToWorldNormal(v.normal);
    o.uv=v.uv;o.c=v.color;return o;
 }
 void cutout(float2 uv){if(_Mode==3)clip(SAMPLE_TEXTURE2D(_Mask,sampler_Mask,uv).r-.33);}
 ENDHLSL
 Pass {
 Tags {"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_local_fragment _ ROAD_SURFACE RIDGE_FOLIAGE
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma target 3.5
 half4 frag(OUT i):SV_Target{
    // Branch cards overlap heavily in the main view, the water and the three
    // mirrors. Strip the other materials from this variant before compilation.
    #if defined(RIDGE_FOLIAGE)
    #define _Mode 3
    clip(SAMPLE_TEXTURE2D(_Mask,sampler_Mask,i.uv).r-.33);
    #elif defined(ROAD_SURFACE)
    #define _Mode 1
    #else
    if(_Mode==5 && i.uv.y>1.1)return half4(9,5.1,2.1,1);
    #endif
    float3 v=GetCameraPositionWS()-i.wp;
    float dist=length(v);v/=max(.001,dist);
    #ifndef ROAD_SURFACE
    // Keep the inspection orbit clear through foreground firs and the guardrail.
    // The opposite shoulder and all shadow casters remain in place.
    if(_VehicleCenter.w>0 && _Mode>2){
       float3 toEye=GetCameraPositionWS()-_VehicleCenter.xyz;
       clip(dist-max(0.,length(toEye)-3.05));
    }
    #endif
    half3 n=normalize(i.n);
    half3 albedo=pow(abs(i.c.rgb),2.2);
    half spec=.022,gloss=18,metal=0;
    float2 roadNormal=0;float marking=0;
    float2 xz=i.wp.xz;
    // Articulated meshes carry vertex paint and per-corner alloy/roughness.
    if(_Mode==0){
       metal=i.uv.x;
       gloss=lerp(150,5,i.uv.y);
       spec=lerp(.19,.003,i.uv.y)+metal*.38;
    }
    #ifdef ROAD_SURFACE
    {
       float2 uv=i.uv/7.7;
       float u=abs(i.uv.x), z=i.uv.y;
       half3 a=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
       half3 b=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv.yx*1.73+.12).rgb;
       float grain=(b.r-.1);
       a=lerp(a,lerp(a,b*.89+.008,.64),_Walking*smoothstep(.25,.63,noise(xz*.36)));
       float patch=noise(xz*.21)*.65+noise(xz*.73)*.35;
       albedo=lerp(a,b,.15+patch*.34)*half3(.8,.86,.94)*(.74+.42*noise(xz*.14));
       albedo*=.98-.19*(1-smoothstep(.07,.51,abs(abs(u-1.86)-.77)));
       float edgePaint=(1-smoothstep(.056,.07,abs(u-3.39)));
       float dash=(1-smoothstep(.052,.064,u))*step(frac((z+.2)/8),.43);
       float paint=saturate(edgePaint+dash)*saturate(.78+grain*3-.6*step(.76,patch));
       paint*=1-_Walking*(.074+.58*smoothstep(.74,.94,noise(xz*41)));
       albedo=lerp(albedo,half3(.78,.73,.59),paint);
       marking=paint;
       albedo=lerp(albedo,half3(.18,.147,.09),smoothstep(3.46,3.91,u+grain*.7+patch*.13)*.7);
       half2 bump=pow(abs(SAMPLE_TEXTURE2D(_Extra,sampler_Extra,uv).rg),.45454)*2-1;
       n=normalize(n+half3(bump.x,0,bump.y)*lerp(.48,.19,_Walking));
       roadNormal=bump;spec=.059;gloss=22;
    }
    #endif
    if(_Mode==2){
       half3 dirt=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
       half3 moss=SAMPLE_TEXTURE2D(_Extra,sampler_Extra,i.uv*.76).rgb;
       albedo*=lerp(dirt,moss,i.c.a)*1.56;
    }
    if(_Mode==7){
       if(dot(n,v)<0)n=-n;
       float mottle=noise(xz*52+i.wp.y*39);
       albedo*=.92+.155*mottle;metal=.36;gloss=46;spec=.28;
    }
    if(_Mode==3||_Mode==4){albedo*=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb*1.78;}
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.wp+n*.014));
    half3 l=sun.direction;
    half ndl=saturate(dot(n,l));
    if(_Mode==3)ndl=.18+.69*abs(dot(n,l));
    half3 env=lerp(half3(.006,.009,.021),half3(.028,.056,.117),saturate(n.y*.56+.45));
    if(_Mode==3)env*=.87;
    if(_Mode>=2 && _Mode<7)albedo=lerp(albedo,dot(albedo,half3(.2126,.7152,.0722)).xxx,.24);
    half shadow=sun.shadowAttenuation;
    if(_Mode>=1 && _Mode<=4)shadow*=.8+.2*noise(i.wp.xz*.32);
    half3 light=env+sun.color*(ndl*shadow*.56);
    // One analytic pool per road section. No extra light or shadow pass for the woods.
    int lampIndex=clamp((int)(floor((i.wp.z+2)/44)-_FirstLamp),0,6);
    float3 lamp=_PassLamps[lampIndex].xyz-i.wp;
    float s2=dot(lamp.xz,lamp.xz);
    float pool=saturate(1-s2/340);
    pool=pool*pool*saturate(lamp.y*.55)*49/(30+s2);
    half3 sodium=half3(1,.54,.234);
    light+=sodium*pool*(.34+.66*saturate(dot(n,normalize(lamp))));
    float3 delta=i.wp-_VehicleCenter.xyz;
    delta.xz=float2(dot(delta.xz,float2(_CarAxis.y,-_CarAxis.x)),dot(delta.xz,_CarAxis.xy));
    delta.y-=delta.z*_CarSlope;
    float travel=max(.01,delta.z-2.25);
    float2 offset=float2(abs(delta.x)-.68,.04*travel+delta.y+.09);
    float2 cone=offset/(.32+float2(.47,.135)*travel);
    float beam=(1-smoothstep(.14,1,dot(cone,cone)))*smoothstep(2.2,3.8,delta.z);
    float high=saturate((_RevoraBeams-1)*1.25);
    beam*=1-smoothstep(34+high*21,65+high*33,travel);
    beam*=1-smoothstep(.005,.055,offset.y/travel-high*.054);
    light+=half3(.70,.84,1)*beam*_RevoraBeams*610/(86+travel*travel);
    float tail=saturate(1-abs(abs(delta.x)-.65)*.59)*smoothstep(2.25,2.9,-delta.z)*(1-smoothstep(2.9,6.8,-delta.z));
    light+=half3(1,.008,.003)*_Tail*tail*tail;
    half3 col=albedo*(light+half3(.24,.111,.063)*_Sunset);
    #ifndef ROAD_SURFACE
    [branch] if(_Mode==0||_Mode==7)
    #endif
    {
       half3 h=normalize(l+v);
       half f=pow(1-saturate(dot(n,v)),4);
       col+=spec*sun.color*shadow*pow(saturate(dot(n,h)),gloss);
       half3 rr=reflect(-v,n);
       col+=((metal*.19+f*spec*2)*smoothstep(-.15,.42,rr.y))*half3(.12,.24,.49);
       if(_Mode==7)col+=half3(.043,.068,.097)*smoothstep(.12,.93,rr.y);
        #ifdef ROAD_SURFACE
        {
          float3 r=reflect(-v,normalize(lerp(float3(0,1,0),n,.64)));
          float3 ray=lamp-r*max(0,dot(lamp,r));
          float depth=WaterDepth(xz);
          float puddle=_Wet*(.32+.68*depth);
          float shine=exp2(-dot(ray.xz,ray.xz)*.95-ray.y*ray.y*.094);
          col*=1-.34*puddle;
          col+=_Reflections*sodium*shine*.04;
          half3 reflected=sodium*shine*.57*smoothstep(.1,2,lamp.y)+half3(.039,.075,.143)*f;
          if(_NightDetail>0 && _Wet>.5 && _Reflections>0){
             float2 stretch=ray.xz*float2(1,.35);
             half ripple=noise(xz*float2(11,35));
             float sheen=exp2(-dot(stretch,stretch)*.28-ray.y*ray.y*.026);
             reflected+=sodium*sheen*.24*(.36+.85*ripple);
             reflected+=half3(.015,.032,.066)*f*(.65+ripple);
          }
           col=Film(col,i.wp,dist,roadNormal,puddle,depth,marking,f,reflected,_Rain);
        }
        #endif
    }
    if(_Mode==3)col+=half3(.028,.05,.077)*pow(saturate(dot(-v,l)),6)*shadow*albedo.g;
    if(_Mode==0){
        half edge=pow(1-saturate(dot(v,n)),3);
        col+=half3(1,.74,.35)*edge*(.03+.18*saturate(dot(l,n)))*shadow;
    }
    if(_Walking>.5){
       if(_Mode==2 && _VehicleCenter.w==0){
           float shade=exp(-dot(xz-_RearHub.xz,xz-_RearHub.xz)*28)+exp(-dot(xz-_FrontHub.xz,xz-_FrontHub.xz)*28);
           col*=1-.75*saturate(shade);
       }
       col*=lerp(half3(.91,.981,1.062),half3(1.09,1.035,.98),saturate(ndl*shadow));
    }
    float fdist=max(0.,dist-15);
    float haze=1-exp(-fdist*fdist*.000074-fdist*.0035);
    haze=lerp(haze,1,smoothstep(78,108,dist));
    col=lerp(col,half3(.015,.028,.064)+half3(.019,.033,.059)*pow(saturate(dot(l,-v)),6),haze);
    col=max(0.,col-.0004);
    return half4(col,1);
 }
 ENDHLSL
 }
 Pass {
 Tags {"LightMode"="ShadowCaster"}
 ZWrite On ColorMask 0
 HLSLPROGRAM
 #pragma vertex cast
 #pragma fragment depth
 float3 _LightDirection;
 OUT cast(IN v){OUT o=vert(v);o.pos=TransformWorldToHClip(ApplyShadowBias(o.wp,o.n,_LightDirection));return o;}
 half4 depth(OUT i):SV_Target{cutout(i.uv);return 0;}
 ENDHLSL
 }
 Pass {
 Tags {"LightMode"="DepthOnly"}
 ZWrite On ColorMask R
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment depth2
 half depth2(OUT i):SV_Target{cutout(i.uv);return i.pos.z;}
 ENDHLSL
 }
}
}
