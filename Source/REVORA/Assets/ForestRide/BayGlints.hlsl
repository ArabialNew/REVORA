#ifndef REVORA_BAY_GLINTS
#define REVORA_BAY_GLINTS
TEXTURE2D(_BayGlints);SAMPLER(sampler_BayGlints);
float _Highway,_Covered;
// Approximate the parallax of lit offices along the two sides of the roadway.
// The projection is world-locked and wraps exactly at the origin shift.
half3 BayGlints(float3 w,float3 ray,float lod){
    float side=abs(ray.x);
    float t=29/max(.24,side);
    float2 facade=(w.zy+t*ray.zy)/float2(64,112);
    half3 windows=SAMPLE_TEXTURE2D_LOD(_BayGlints,sampler_BayGlints,facade,lod).rgb;
    float band=smoothstep(.18,.58,side)*smoothstep(-.09,.05,ray.y)*(1-smoothstep(.42,.88,ray.y));
    float z=frac((w.z+t*ray.z)/32);
    float roof=1-smoothstep(.015,.095,abs(frac((w.x+t*ray.x)/10)-.5));
    return lerp(windows*band,half3(.26,.35,.47)*roof*smoothstep(.2,.8,ray.y),_Covered)
        +half3(.041,.062,.105)*smoothstep(.15,.55,ray.y)*(.9+.1*z);
}
#endif
