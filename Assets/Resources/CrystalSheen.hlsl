// 光の帯の位置は結晶の表面と反射方向だけで決まる。
half CrystalSheen(float3 surfacePos, half3 reflected)
{
    float facet=dot(surfacePos,float3(.023,.028,.011))+reflected.x*5;
    return abs(frac(facet*.19)-.5);
}
