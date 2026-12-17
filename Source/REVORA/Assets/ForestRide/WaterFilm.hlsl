#ifndef REVORA_WATER_FILM
#define REVORA_WATER_FILM
TEXTURE2D(_WetMirror);SAMPLER(sampler_WetMirror);
float4x4 _WetProjection;
float4 _WetEye;
float _Reflections;
float WaterDepth(float2 p){
    float film=SAMPLE_TEXTURE2D_LOD(_RidgeNoise,sampler_RidgeNoise,p/float2(512,1024),0).r*.74;
    film+=SAMPLE_TEXTURE2D_LOD(_RidgeNoise,sampler_RidgeNoise,p/float2(128,256),0).r*.26;
    return smoothstep(.436,.737,film);
}
float2 Raindrop(float2 p,float time){
    float2 cell=floor(p);
    float seed=SAMPLE_TEXTURE2D_LOD(_RidgeNoise,sampler_RidgeNoise,(cell+.5)/256,0).r;
    float t=frac(time+seed*9);
    float2 offset=frac(p)-.5-(frac(seed*float2(46,111))-.5)*.24;
    float d=length(offset);
    float ring=(d-.37*t)*33;
    return offset/max(.001,d)*exp2(-ring*ring)*(1-t)*smoothstep(0,.13,t);
}
half3 Film(half3 road,float3 world,float dist,float2 normal,float wet,float pool,float paint,
           float fresnel,half3 ambient,float rain){
    if(_Reflections<.01 || wet<.001)return road;
    float3 delta=GetCameraPositionWS()-_WetEye.xyz;
    float range=max(_WetEye.w,1);
    // Analytic light is the base layer in mirrors, at the edges of the render
    // texture, and beyond its range. Never darken a patch without a valid sample.
    float weight=0;
    half3 image=0;
    [branch] if(_WetEye.w>0 && dot(delta,delta)<.0001 && dist<range){
        float4 q=mul(_WetProjection,float4(world,1));
        float2 uv=q.xy/max(.01,q.w)*.5+.5;
        float2 edge=smoothstep(.018,.087,min(uv,1-uv));
        weight=edge.x*edge.y*smoothstep(0,.4,q.w)*(1-smoothstep(.46,1,dist/range));
        float2 ripple=0;
        [branch] if(rain>.01 && dist<20){
            ripple=Raindrop(world.xz*4,_Time.y*1.95)+Raindrop(world.xz*6+.5,_Time.y*2.7);
            ripple*=rain*(1-smoothstep(6,20,dist));
        }
        float rippleNoise=SAMPLE_TEXTURE2D_LOD(_RidgeNoise,sampler_RidgeNoise,world.xz/float2(64,16),0).r-.5;
        float2 smear=(normal*float2(.004,.012)+float2(0,rippleNoise*.009))*(1.15-.84*pool);
        smear+=ripple*float2(.0024,.0056);
        float lod=lerp(2.6,.92,pool)+.74*smoothstep(9,65,dist);
        image=min(3.1,SAMPLE_TEXTURE2D_LOD(_WetMirror,sampler_WetMirror,uv+smear,lod).rgb);
        road+=dot(ripple,ripple)*half3(.066,.084,.11)*wet;
    }
    float coat=wet*(1-.5*paint)*_Reflections;
    road+=ambient*coat*(1-.83*weight);
    return lerp(road,image,weight*coat*(.16+.50*fresnel));
}
#endif
