Shader "REVORA/Traffic" {
   Properties { _MainTex("Atlas",2D)="white"{} _Paint("Paint",Color)=(1,1,1,1) _Wheel("Rotation",Float)=0 _Braking("Brake",Float)=0 _Signal("Indicator",Float)=0 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Transparent-100"}
  HLSLINCLUDE
     #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
     #include "Assets/ForestRide/BayGlints.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURECUBE(_RevoraForest); SAMPLER(sampler_RevoraForest);
   float4 _Paint,_VehicleCenter,_CarAxis,_PassLamps[7];
     float _Wheel,_Braking,_FirstLamp,_RevoraBeams,_TrafficRange,_Signal,_Sunset,_Reflections;
   float4 _FlowVelocity;
   struct V {float4 pos:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float4 uv:TEXCOORD2;float side:TEXCOORD3;float2 roll:TEXCOORD4;};
   V vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float4 info:TEXCOORD1){
     V o;
     o.roll=0;
     if(info.x>0){
       float s,c;sincos(_Wheel,s,c);
       float2x2 rot=float2x2(c,-s,s,c);
       p.yz=mul(rot,p.yz-info.xy)+info.xy;n.yz=mul(rot,n.yz);
       o.roll=float2(info.y-p.z,p.y-info.x)*_FlowVelocity.w;
     }
     // The original lamps sit behind transparent cover meshes.
     if(info.z==3)p.z+=.065;
     if(info.z==4)p.z-=.07;
      o.w=TransformObjectToWorld(p);o.side=p.x;
     o.pos=TransformWorldToHClip(o.w);
     o.n=TransformObjectToWorldNormal(n);
     o.uv=float4(uv,info.zw);
     return o;
   }
  ENDHLSL
  Pass {
   Cull Off
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   half4 frag(V i):SV_Target{
     float3 centre=TransformObjectToWorld(float3(0,0,0));
     float3 cam=GetCameraPositionWS();
      float range=min(_TrafficRange,_ProjectionParams.z*.965);
      clip(range-distance(cam,centre));
     float id=round(i.uv.w);
     float2 tile=float2(fmod(id,4),floor(id/4));
      // Take gradients before wrapping. A seam must not select the mip of
      // the entire atlas, which includes the white licence plate and lights.
      float2 texel=float2(.24609375,-.4921875);
      float2 dx=ddx(i.uv.xy)*texel,dy=ddy(i.uv.xy)*texel;
      float2 pad=min(.24,.009+1.6*max(abs(ddx(i.uv.xy)),abs(ddy(i.uv.xy))));
      float2 uv=(tile+clamp(.0078125+.984375*frac(i.uv.xy),pad,1-pad))*float2(.25,.5);
      uv.y=1-uv.y;
      half3 tex=SAMPLE_TEXTURE2D_GRAD(_MainTex,sampler_MainTex,uv,clamp(dx,-.044,.044),clamp(dy,-.044,.044)).rgb;
     int mode=(int)round(i.uv.z);
     half3 n=normalize(i.n),v=normalize(GetCameraPositionWS()-i.w);
     float3 ray=reflect(-v,n);
     half3 reflection=min(2,SAMPLE_TEXTURECUBE_LOD(_RevoraForest,sampler_RevoraForest,ray,2).rgb)*half3(.09,.16,.28);
      float3 lamp=_PassLamps[clamp((int)floor((i.w.z+2)/44)-(int)_FirstLamp,0,6)].xyz-i.w;
      if(_Highway>.5)lamp=float3(3,8,16-frac(i.w.z/32)*32);
     half pool=saturate(1-dot(lamp.xz,lamp.xz)/340);
     half3 gold=half3(1,.63,.36)*pool*pool;
     float2 d=i.w.xz-_VehicleCenter.xz;
     float ahead=dot(d,_CarAxis.xy),side=dot(d,_CarAxis.yx*float2(1,-1));
     half beam=_RevoraBeams*smoothstep(1,4,ahead)*(1-smoothstep(25,60,ahead))*
        saturate(1-abs(side)/max(1,1+ahead*.43))*saturate(.34-dot(n.xz,_CarAxis.xy));
     half3 light=half3(.105,.16,.265)*(.78+.46*n.y)+gold*(.26+.54*saturate(dot(n,normalize(lamp))))+half3(.71,.84,1)*beam;
     half3 base=mode==1?_Paint.rgb*(.18+.82*tex):mode==2?half3(.012,.026,.046):mode==7?half3(.21,.22,.24):tex;
     half rim=pow(1-saturate(abs(dot(n,v))),4);
       half3 col=base*(light+half3(.33,.17,.1)*_Sunset)+(.13+rim)*reflection*_Reflections*(mode==1||mode==7?1:.17);
      col+=gold*pow(saturate(dot(ray,normalize(lamp))),90)*(mode==1||mode==2?1.4:.22);
      if(mode==2){
        half3 env=reflection;
        if(_Highway>.5)env=BayGlints(i.w,ray,2.4)*.43;
        half luminance=dot(env,half3(.24,.66,.10));
        env=lerp(luminance.xxx,env,.24)+_Sunset*half3(.24,.117,.052);
        col=half3(.009,.013,.014)*(.76+.56*n.y)+(.075+rim*.59)*env*_Reflections
            +gold*.55*pow(saturate(dot(ray,normalize(lamp))),80);
      }
      if(mode==8){
        half rubber=.021+.032*saturate(tex.r*3);
        col=rubber*(light*.74+.062+_Sunset*.18)+.009*rim;
      }
     if(mode==3)col+=half3(5,6.6,9);
     if(mode==4)col+=half3(3.2,.018,.006)*(1+_Braking*2);
      if(mode==5)col+=half3(6,.018,.006)*_Braking;
      if((mode==3 || mode==4) && _Signal*i.side>.58 && frac(_Time.y*1.55)<.46)col=half3(6,1.9,.02);
     if(mode==6)col+=tex*.35;
     float dist=distance(i.w,GetCameraPositionWS());
      half3 fog=lerp(half3(.023,.049,.097),half3(.68,.335,.207),_Sunset);
      return half4(lerp(col,fog,.6*smoothstep(range*.43,range*.97,dist)),1-smoothstep(range*.74,range*.97,distance(cam,centre)));
   }
   ENDHLSL
  }
  Pass {
   Tags {"LightMode"="RevoraTrafficMotion"}
   ZTest Equal ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment motion
   // Only the visible surface contributes. Use physical velocities rather
   // than previous transforms, which jump when a car is recycled.
   float2 motion(V i):SV_Target{
     float3 velocity=_FlowVelocity.xyz+TransformObjectToWorldDir(float3(0,i.roll),false);
     float4 a=TransformWorldToHClip(i.w);
     float4 d=mul(UNITY_MATRIX_VP,float4(velocity,0));
     return (d.xy-d.w*a.xy/a.w)/a.w;
   }
   ENDHLSL
  }
 }
}
