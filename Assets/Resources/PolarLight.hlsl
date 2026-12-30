#ifndef POLAR_LIGHT_INCLUDED
#define POLAR_LIGHT_INCLUDED
TEXTURE2D(_PolarRange); SAMPLER(sampler_PolarRange);

static const float3 PolarMoon=normalize(float3(-.41,.265,1));

// 氷面に映る空と実際の空で、月の方向とオーロラの位相を共有する。
half3 Aurora(float3 ray)
{
    float t=_Time.y*.11;
    float bend=ray.x*5+t;
    float band=ray.y-.17-.067*sin(bend)-.053*cos(ray.z*9+.6*t);
    half veil=smoothstep(-.027,.012,band)*exp2(-9*max(0,band));
    half curtain=.69+.19*sin(37*ray.x+14*ray.z+t)+.12*cos(116*ray.x-9*ray.z+t);
    half fold=exp2(-32*abs(band-.07-.055*sin(bend*2)));
    return lerp(half3(.014,.89,.52),half3(.31,.076,.69),smoothstep(.01,.19,band))*
        (veil+.43*fold)*curtain*smoothstep(.03,.18,ray.y);
}

half3 PolarHorizon(float3 ray, float lon, float altitude)
{
    float u=frac(lon*2+.458);
    float v=clamp(.424+ray.y*1.64+altitude*.000176,.01,.99);
    float2 uv=float2(.006+.922*u,v);
    half3 peak=SAMPLE_TEXTURE2D_LOD(_PolarRange,sampler_PolarRange,uv,.08).rgb;
    half3 seam=SAMPLE_TEXTURE2D_LOD(_PolarRange,sampler_PolarRange,float2(min(.994,uv.x+.922),v),.08).rgb;
    peak=lerp(seam,peak,smoothstep(0,.07,u));
    peak=peak*half3(.61,.71,.93)+half3(.039,.07,.142);
    return lerp(half3(.21,.315,.49),peak,smoothstep(.21,.44,v));
}

half3 PolarSky(float3 ray, float lon, half3 cloud)
{
    half3 night=cloud*.53+StarMist(ray,lon+.59)*half3(.18,.32,.48);
    half3 sky=lerp(half3(.19,.26,.51),night,smoothstep(.015,.29,ray.y));
    float moon=length(ray-PolarMoon);
    sky+=half3(.64,.84,1)*(.27*exp2(-15*moon)+1.34*(1-smoothstep(.046,.048,moon)));
    sky+=Aurora(ray);
    float elevation=.424+ray.y*1.64+_WorldSpaceCameraPos.y*.000176;
    if(elevation>.83) return sky;
    half3 peaks=PolarHorizon(ray,lon,_WorldSpaceCameraPos.y);
    half rock=smoothstep(.016,.135,peaks.r-peaks.b*.4);
    half fade=lerp(smoothstep(.585,.774,elevation),smoothstep(.66,.814,elevation),rock*.46);
    return lerp(peaks,sky,fade);
}
#endif
