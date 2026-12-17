#ifndef REVORA_EVENING_SKY
#define REVORA_EVENING_SKY
float _Sunset,_Rain;
float SkyHash(float2 p){float3 q=frac(p.xyx*.103);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
float CloudNoise(float2 p){
    float2 i=floor(p),f=smoothstep(0,1,frac(p));
    return lerp(lerp(SkyHash(i),SkyHash(i+float2(1,0)),f.x),lerp(SkyHash(i+float2(0,1)),SkyHash(i+1),f.x),f.y);
}
float3 EveningSky(float3 dir){
    float2 uv=dir.xz/(max(dir.y,0)+.075)*1.6;
    float c=CloudNoise(uv)*.5+CloudNoise(uv*2.13)*.25+CloudNoise(uv*4.3)*.125+CloudNoise(uv*8.7)*.07+CloudNoise(uv*17)*.04;
    float3 sky=lerp(float3(.025,.051,.108),float3(.002,.006,.023),smoothstep(-.05,.48,dir.y));
    float2 star=dir.xz/(max(0,dir.y)+.21)*275;
    float glint=step(.994,SkyHash(floor(star)))*(1-smoothstep(.04,.31,length(frac(star)-.5)));
    sky+=glint*float3(.48,.71,.95)*smoothstep(.1,.45,dir.y);
    float d=saturate(dot(dir,normalize(float3(.13,.29,1))));
    sky+=float3(.47,.67,1)*(.09*pow(d,35)+.25*pow(d,650)+3.5*smoothstep(.99978,.99984,d));
    sky=lerp(sky,float3(.046,.068,.121)+.038*pow(d,6),smoothstep(.43,.75,c)*smoothstep(.02,.18,dir.y)*.86);
    sky=lerp(sky,lerp(float3(.88,.39,.188),float3(.091,.133,.295),smoothstep(-.05,.48,dir.y))*(.65+.35*c)+float3(2,.68,.21)*pow(d,130),_Sunset);
    sky=lerp(lerp(float3(.023,.049,.097),float3(.68,.335,.207),_Sunset),sky,smoothstep(.001,.12,dir.y));
    return sky*(1-.28*_Rain);
}
#endif
