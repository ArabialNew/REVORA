Shader "REVORA/Road contacts" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-150"}
  Pass {
   Cull Off ZWrite Off Offset -1,-1
   Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float _Wet,_Reflections;
   struct V {float4 pos:SV_POSITION; float4 local:TEXCOORD0; float4 axle:TEXCOORD1;};
   V vert(float3 p:POSITION,float4 local:TEXCOORD0,float4 axle:TEXCOORD1){
       V o;o.pos=TransformWorldToHClip(p);o.local=local;o.axle=axle;return o;
   }
   half4 frag(V i):SV_Target{
       float x=abs(i.local.x),z=i.local.y;
       float lamp=floor(i.axle.w+.1);
       float opacity=(i.axle.w-lamp)*4;
       float2 q=abs(i.local.xy)-i.local.zw+float2(.42,.58);
       float d=length(max(q,0))+min(0,max(q.x,q.y))-.34;
       float body=.39*(1-smoothstep(-.4,.28,d))+.39*(1-smoothstep(-.47,.84,d));
       float axle=min(abs(z-i.axle.y),abs(z-i.axle.z));
       float2 tyre=float2(x-i.axle.x,axle);
       float contact=exp2(-dot(tyre*tyre,float2(29,13)));
       float occlusion=1-(1-body)*(1-.91*contact);
       half3 light=0;
       if(lamp>.5){
           float edge=abs(z)-i.local.w;
           float track=abs(x-.69);
           float spot=exp2(-track*track*4.8);
           float front=smoothstep(-.16,.85,edge)*(1-smoothstep(.86,8.2,edge));
           float rear=smoothstep(-.15,.42,edge)*(1-smoothstep(.27,4.27,edge));
           float head=lamp>=4?floor(lamp*.25)-1:1;
           float tail=lamp>=4?lamp-floor(lamp*.25)*4:lamp;
           light=(z>0?half3(.048,.06,.076)*front*head:half3(.059,.002,.001)*rear*tail);
           light*=saturate(1-x*.45)+spot*(.32+_Wet*_Reflections);
       }
       return half4(light*opacity,opacity*occlusion);
   }
   ENDHLSL
  }
 }
}
