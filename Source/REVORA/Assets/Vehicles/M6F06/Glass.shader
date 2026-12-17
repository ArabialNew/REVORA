Shader "REVORA/Automotive Glass" {
 Properties { _Tint("Tint",Range(0,1))=.22 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
  Pass {
   Tags { "LightMode"="UniversalForwardOnly" }
   Blend One OneMinusSrcAlpha
   ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Assets/ForestRide/BayGlints.hlsl"
    TEXTURECUBE(_RevoraForest);
    SAMPLER(sampler_RevoraForest);
    TEXTURE2D(_RidgeNoise);SAMPLER(sampler_RidgeNoise);
     float _RevoraInterior;
     float _Rain,_Sunset,_WipePhase,_Reflections;
     float4 _Accent;
     float _CustomAccent;
     float4x4 _CarLocal;
    float _Tint;
    float4 _NearestLamp;
   struct Varyings {float4 pos:SV_POSITION; float3 wp:TEXCOORD0; half3 n:TEXCOORD1;};
   Varyings vert(float3 p:POSITION,float3 n:NORMAL){
       Varyings o;
       o.wp=TransformObjectToWorld(p);
       o.pos=TransformWorldToHClip(o.wp);
       o.n=TransformObjectToWorldNormal(n);
       return o;
   }
   half4 frag(Varyings i):SV_Target {
       float3 v=GetWorldSpaceNormalizeViewDir(i.wp);
       float3 n=normalize(i.n);
        float inclination=1-saturate(abs(dot(n,v)));
        float fresnel=.042+.88*pow(inclination,5);
        float3 ray=reflect(-v,n);
        float3 env=SAMPLE_TEXTURECUBE_LOD(_RevoraForest,sampler_RevoraForest,ray,1.35).rgb;
         float3 reflected=min(env,2)*float3(.118,.22,.38)+float3(.018,.04,.083)*saturate(ray.y);
         if(_Highway>.5)reflected=reflected*.21+BayGlints(i.wp,ray,1.18)*_Reflections*(1-.93*_RevoraInterior);
        float3 lamp=_NearestLamp.xyz-i.wp;
        float glint=pow(saturate(dot(ray,normalize(lamp))),440)*saturate(140/(1+dot(lamp,lamp)));
        reflected+=float3(6,3.8,1.8)*glint;
        float inside=saturate(_RevoraInterior);
        float absorb=_Tint*lerp(1,.27,inside);
        fresnel=lerp(fresnel,.071+.18*fresnel,inside);
        float3 local=mul(_CarLocal,float4(i.wp,1)).xyz;
        float band=local.y-1.11-.06*local.z;
        half3 strip=lerp(half3(.07,.38,.82),_Accent.rgb,_CustomAccent);
        reflected+=inside*strip*(.3*exp2(-abs(band)*92)+.04);
        reflected+=_Sunset*half3(.25,.083,.01);
        if(_Rain>.5 && _Highway*_Covered<.5){
           float2 cell=float2(local.x+local.z*.54,local.y-local.z*.46)*float2(84,58);
           float seed=SAMPLE_TEXTURE2D_LOD(_RidgeNoise,sampler_RidgeNoise,(floor(cell)+.5)/256,0).r;
           float2 drop=frac(cell)-.5+(frac(seed*float2(31,83))-.5)*.51;
           float age=frac(seed*33+_Time.y*(.24+.32*seed));
           drop.y+=age*age*.15;
           float size=.046+.125*age;
           float2 q=drop*float2(1,1.04-.33*age)/size;
           float d=length(q);
           float aa=clamp(fwidth(d),.1,.84);
           float edge=1-smoothstep(.18,.18+aa,abs(d-.8));
           float bead=(1-smoothstep(.19,.62+aa,length(q-float2(-.28,.39))))+.35*edge*saturate(-q.y+.22);
           float trail=1-smoothstep(.025,.092,abs(drop.x));
           bead+=trail*smoothstep(.09,.17,drop.y)*age*.12;
           float sweep=.5-.5*cos(_WipePhase*6.283185);
           float blade=saturate((local.y-.94)*2.18+.36*abs(local.x));
           float clear=step(.24,local.z)*step(abs(local.x),.76)*smoothstep(blade-.08,blade+.05,sweep);
           float wet=smoothstep(.06,.32,age)*(1-smoothstep(.81,1,age))*smoothstep(.26,.64,seed)*(1-clear);
           reflected+=bead*wet*half3(.69,.78,.92);
        }
        return half4(reflected*fresnel+half3(.003,.009,.014)*absorb,
                     fresnel+absorb*(1-fresnel));
   }
   ENDHLSL
  }
 }
}
