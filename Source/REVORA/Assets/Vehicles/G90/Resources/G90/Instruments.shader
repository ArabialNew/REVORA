Shader "REVORA/G90 Instruments" {
 Properties {
    _MainTex("Display face",2D)="black"{}
    _Characters("Signed distance atlas",2D)="black"{}
    _CenterScreen("Sport displays",Float)=0
    _Meters("km/h, rpm, gear, manual",Vector)=(0,0,1,0)
    _Energy("Throttle, brake, charge, signals",Vector)=(0,0,1,0)
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass {
    Cull Off
    HLSLPROGRAM
    #pragma target 3.5
    #pragma vertex vert
    #pragma fragment frag
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
    TEXTURE2D(_Characters);SAMPLER(sampler_Characters);
    CBUFFER_START(UnityPerMaterial)
      float4 _Meters,_Energy;
      float _CenterScreen;
    CBUFFER_END
    struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
    V vert(float3 p:POSITION,float2 uv:TEXCOORD0){
        V o;o.pos=TransformObjectToHClip(p);o.uv=uv;return o;
    }

    // Sample one character, independently of the adjacent atlas cells. Pixel
    // size comes from the original mesh UVs, before selecting a numeral.
    float Glyph(float2 p,uint code,float size,float px){
        float2 local=p/size+.5;
        if(any(abs(local-.5)>.5))return 0;
        float2 uv=(float2(code&3u,code>>2)+clamp(local,.005,.995))*.25;
        float d=SAMPLE_TEXTURE2D_LOD(_Characters,sampler_Characters,float2(uv.x,1-uv.y),0).r;
        return saturate(.5+(d-.5)*32/max(.65,px*128/size));
    }
    float Number(float2 p,uint value,float size,float spacing,float px){
        int last=value>=100?2:value>=10?1:0;
        p.x-=spacing*.5*last;
        int column=clamp((int)floor(.5-p.x/spacing),0,last);
        uint digit=column==0?value:column==1?value/10u:value/100u;
        p.x+=spacing*column;
        return Glyph(p,digit%10u,size,px);
    }
    float band(float x,float low,float high,float px){
        return saturate(.5+min(x-low,high-x)/px);
    }
    half3 Cluster(half3 face,float2 p,float px){
        bool right=p.x>1024;
        float x=min(p.x,2048-p.x);
        float wing=x-216-max(402-p.y,0)*1.42-max(p.y-402,0)*.51;
        float level=656-450*saturate(right?_Meters.y/8000:_Meters.x/450);
        float arc=band(wing,3,45,px)*band(p.y,level,656,px);
        half3 color=right?half3(1,.018,.036):half3(.014,.43,1);
        face+=color*arc;
        face+=band(wing,-26,58,px)*band(p.y,level-6,level+6,px);
        float charge=band(p.x,430,430+150*_Energy.z,px)*band(p.y,342,402,px);
        face+=charge*half3(.026,.89,.73);

        float speed=Number(p-float2(1024,368),(uint)_Meters.x,406,240,px);
        face=lerp(face,half3(1.48,1.56,1.65),speed);
        float gear;
        if(_Meters.z<0)gear=Glyph(p-float2(1533,372),11,210,px);
        else{
            gear=Glyph(p-float2(1460,390),_Meters.w>.5?12:10,122,px);
            gear+=Glyph(p-float2(1576,372),(uint)_Meters.z,184,px);
        }
        face+=half3(.9,1.06,1.28)*gear;
        int lights=(int)_Energy.w;
        if((lights & (right?2:1))!=0){
            float2 arrow=float2(x-738,abs(p.y-114));
            float shape=min(arrow.x-arrow.y,56-arrow.x);
            shape=max(shape,min(16-arrow.y,min(arrow.x-46,103-arrow.x)));
            face+=half3(.06,1.4,.25)*saturate(.5+shape/px);
        }
        return face;
    }
    half3 Sport(half3 face,float2 p,float px){
        int row=clamp((int)floor((p.y-165)/151),0,2);
        float y=p.y-230-row*151;
        float amount=_Energy[row];
        uint percent=(uint)floor(amount*100+.5);
        float center=percent>=100?745:percent>=10?778:811;
        float letters=Number(float2(p.x-center,y),percent,104,66,px);
        letters+=Glyph(float2(p.x-900,y),13,87,px);
        face+=half3(.85,.96,1.1)*letters;
        float x=p.x+(y-61)*.470588-160;
        float fill=band(x,0,amount*785,px)*band(y,44,78,px)*saturate(amount*785/px);
        half3 color=row==0?half3(.015,.38,1):row==1?half3(1,.024,.044):half3(.02,.85,.67);
        return face+fill*color;
    }
    half4 frag(V i):SV_Target{
        float2 p=float2(i.uv.x,1-i.uv.y)*float2(2048,_CenterScreen>.5?672:768);
        float px=max(1,max(length(ddx(p)),length(ddy(p))));
        half3 face=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
        if(_CenterScreen>.5)face=Sport(face,p,px);
        else face=Cluster(face,p,px);
        return half4(face,1);
    }
    ENDHLSL
  }
 }
}
