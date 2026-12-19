// 結晶上の反射点からの距離。鏡面とその像を横切る光を同じ位置で計算する。
half3 CrystalSheen(float3 offset, float4 sweep, half strength)
{
    half falloff=saturate(1-dot(offset,offset)*.000105);
    half x=dot(offset,sweep.xyz)+sweep.w;
    half band=saturate(1-abs(x)*1.6);
    half rim=saturate(1-abs(x-.78)*11);
    half3 light=half3(.025,.075,.16)+half3(.16,.42,.64)*(band*band+.38*rim);
    return light*(strength*falloff*falloff);
}
