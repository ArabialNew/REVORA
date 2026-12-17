Shader "REVORA/Bayside" {
 Properties{
  _Asphalt("Road",2D)="gray"{}
  _AsphaltNormal("Surface",2D)="gray"{}
  _BaysideCast("Cast concrete",2D)="gray"{}
  _BaysideWindows("Curtain wall",2D)="gray"{}
  _BaysideSigns("Routes",2D)="white"{}
  _BaysideNeon("Signs",2D)="white"{}
  _BaySection("Half deck, inside line, lane width, outside line",Vector)=(15.85,2.1,4.05,14.25)
  _WetMirror("Wet road",2D)="black"{}
 }
 SubShader{
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass{
   Cull Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Assets/ForestRide/EveningSky.hlsl"
   TEXTURE2D(_Asphalt);SAMPLER(sampler_Asphalt);
   TEXTURE2D(_AsphaltNormal);SAMPLER(sampler_AsphaltNormal);
   TEXTURE2D(_BaysideCast);SAMPLER(sampler_BaysideCast);
   TEXTURE2D(_BaysideWindows);SAMPLER(sampler_BaysideWindows);
   TEXTURE2D(_BaysideSigns);SAMPLER(sampler_BaysideSigns);
   TEXTURE2D(_BaysideNeon);SAMPLER(sampler_BaysideNeon);
   TEXTURE2D(_RidgeNoise);SAMPLER(sampler_RidgeNoise);
   #include "Assets/ForestRide/WaterFilm.hlsl"
    float4 _VehicleCenter,_CarAxis,_BaySection;
   float _Wet,_RevoraBeams,_Tail,_RoadRange;
   struct V{float4 pos:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;float4 uv:TEXCOORD2;};
   V vert(float3 p:POSITION,float3 n:NORMAL,float4 uv:TEXCOORD0){
     V o;o.w=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.w);o.n=n;o.uv=uv;return o;
   }
   half4 frag(V i):SV_Target{
     float3 v=GetCameraPositionWS()-i.w;
     float dist=max(.01,length(v));v/=dist;
     float3 n=dot(v,i.n)<0?-i.n:i.n;
     float2 uv=i.uv.xy;
     int k=(int)round(i.uv.z);
     float2 to=i.w.xz-_VehicleCenter.xz;
     float z=dot(to,_CarAxis.xy),x=abs(dot(to,_CarAxis.yx*float2(1,-1)));
     float head=saturate(1-abs(x-.71)/max(1.05,.41*z))*smoothstep(1.9,4,z)*(1-smoothstep(22,76,z))*_RevoraBeams;
     head*=1-smoothstep(.6,3.8,abs(i.w.y-_VehicleCenter.y+.4+z*.01));
     half3 sky=lerp(half3(.023,.049,.097),half3(.68,.335,.207),_Sunset)*(1-_Rain*.28);
     half3 amber=half3(1,.62,.345),white=half3(.74,.87,1);
     float dz=frac(i.w.z/32)*32-16;
     float pool=exp2(-dz*dz*.016);
     half3 color;
     [branch] if(k==4){
       float2 size=lerp(float2(56,94),float2(97,135),frac(i.uv.ww*float2(.37,.53)));
       half3 windows=SAMPLE_TEXTURE2D(_BaysideWindows,sampler_BaysideWindows,uv/size+i.uv.ww*.171).rgb;
       half brightness=.47+.61*frac(i.uv.w*.315);
       color=windows*brightness*(.98-.43*_Sunset)+sky*(.18+.16*abs(n.z));
       color+=pow(1-saturate(dot(v,n)),4)*sky*.23;
     }else if(k==5)color=white*4.6;
     else if(k==6)color=half3(4,.025,.052);
     else if(k==7)color=amber*2;
     else if(k==12)color=half3(.028,3.8,1.44);
     else if(k==13){
       half3 paint=i.uv.w<.5?half3(.23,.042,.026):i.uv.w<1.5?half3(.027,.095,.16):i.uv.w<2.5?half3(.031,.158,.122):half3(.23,.22,.21);
       color=paint*lerp(.5,.8,_Sunset)*(.83+.17*cos(uv.x*27)*saturate(1-7*fwidth(uv.x)));
     }else if(k==14)color=half3(.35,.061,.027)*(.68+.28*n.y+.32*_Sunset);
     else if(k==10){
       float route=round(i.uv.w);
       float2 tile=float2(fmod(route,2),3-floor(route*.5));
       color=SAMPLE_TEXTURE2D(_BaysideSigns,sampler_BaysideSigns,(tile+uv)*float2(.5,.25)).rgb*(.62+.23*pool+.44*_Sunset);
       if(dot(v,i.n)>0)color=half3(.052,.073,.098)*(.8+.34*abs(cos(uv.y*23)));
     }else if(k==11){
       color=SAMPLE_TEXTURE2D(_BaysideNeon,sampler_BaysideNeon,float2((i.uv.w+.012+uv.x*.976)/8,uv.y)).rgb*1.38;
     }else{
       Light sun=GetMainLight(TransformWorldToShadowCoord(i.w));
       float direct=saturate(dot(n,sun.direction))*sun.shadowAttenuation;
       half3 light=half3(.069,.114,.211)*(.83+n.y*.26)+sun.color*direct*.43+_Sunset*half3(.21,.105,.068);
       light+=white*head*1.36+amber*(.071+.39*pool);
       [branch] if(k==1){
          float u=abs(uv.x-_BaySection.x);
          float inner=_BaySection.y,laneWidth=_BaySection.z,outer=_BaySection.w;
         float2 roadUV=float2(uv.x,i.w.z);
         half3 a=SAMPLE_TEXTURE2D(_Asphalt,sampler_Asphalt,roadUV/8).rgb;
         half b=SAMPLE_TEXTURE2D(_Asphalt,sampler_Asphalt,roadUV.yx/16).r;
         float2 bump=pow(abs(SAMPLE_TEXTURE2D(_AsphaltNormal,sampler_AsphaltNormal,roadUV/8).rg),.45454)*2-1;
          float lane=frac((u-inner)/laneWidth)*laneWidth;
         float aa=clamp(fwidth(u),.009,.32);
          float edge=min(abs(u-inner),abs(u-outer));
         float dash=abs(frac(i.w.z/16)-.5);
         float painted=1-smoothstep(.075,.075+aa,edge);
         float width=clamp(fwidth(i.w.z)*.063,.01,.25);
          if(u>inner+.5 && u<outer-.5)painted=max(painted,(1-smoothstep(.08,.08+aa,min(lane,laneWidth-lane)))*(1-smoothstep(.16,.16+width,dash)));
         painted*=saturate(.74+a.r*1.97)*saturate(.24/aa);
          float tracks=1-smoothstep(.06,.43,abs(abs(lane-.5*laneWidth)-.78));
         half3 base=lerp(lerp(a,b.xxx,.33),half3(.104,.105,.094),.19)*half3(.83,.91,1.03)*(1-.16*tracks);
         base=lerp(base,half3(.78,.8,.82),painted);
         float joint=1-smoothstep(.016,.016+width,abs(frac(i.w.z/32+.48)-.5)*32);
         base*=1-.47*joint;
         float tunnel=i.uv.w;
         light=lerp(light,white*(.41+.09*cos(i.w.z*.785)+1.4*head)+amber*.13,tunnel);
          float middle=(outer+inner)*.5;
          float dx=lerp(min(abs(u-outer+.5*laneWidth),abs(u-inner-.5*laneWidth)),abs(u-middle),tunnel);
         light+=white*(.22+.25*pool)*exp2(-dx*dx*.037);
         float puddles=WaterDepth(i.w.xz);
         float wet=_Wet*(.32+.68*puddles)*(1-.89*tunnel);
         color=base*light*(1-.40*wet);
         float fres=pow(1-saturate(dot(n,v)),4);
         float slope=bump.x*.29;
          float2 spec=float2(dx+sign(u-middle)*v.x*dz*.31+slope,dz+9*v.z);
         float shine=exp2(-spec.x*spec.x*.45-spec.y*spec.y*.02);
         color+=_Reflections*fres*(sky*.07+white*shine*.025);
         color=Film(color,i.w,dist,bump,wet,puddles,painted,fres,fres*(sky*.28+lerp(amber,white,.43)*shine*.34),_Rain*(1-tunnel));
         color+=_Reflections*_Sunset*amber*wet*.3*pow(saturate(-v.z),40);
         color+=half3(.115,.002,.001)*_Tail*smoothstep(2.2,3,-z)*(1-smoothstep(3,7,-z))*exp2(-5*pow(abs(x-.71),2))*(.48+wet);
       }else if(k==9){
         float wave=SAMPLE_TEXTURE2D(_Asphalt,sampler_Asphalt,i.w.xz*float2(.024,.23)).r;
         color=sky*(.23+wave*.95);
       }else if(k==8){
         float2 m=frac(uv*float2(.5,2));
         color=light*lerp(half3(.083,.112,.14),half3(.27,.34,.43),max(step(m.x,.043),step(m.y,.07)));
       }else if(k==3){
         color=light*half3(.28,.311,.375)+sky*.36+amber*pool*.085;
       }else{
         half3 cast=SAMPLE_TEXTURE2D(_BaysideCast,sampler_BaysideCast,uv*.125).rgb;
         color=cast*light*max(.35,i.uv.w);
       }
     }
     float range=min(_RoadRange,_ProjectionParams.z*.98);
     float fog=smoothstep(range*.17,range,dist);
     [branch] if(dist>range*.61 && v.y<0)
       sky=lerp(sky,EveningSky(-v),smoothstep(.61,.98,dist/range));
     return half4(lerp(color,sky,fog),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}
