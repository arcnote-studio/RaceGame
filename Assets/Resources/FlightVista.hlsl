#ifndef FLIGHT_VISTA_INCLUDED
#define FLIGHT_VISTA_INCLUDED
TEXTURE2D(_FlightVista); SAMPLER(sampler_FlightVista);
TEXTURE2D(_HullPanels); SAMPLER(sampler_HullPanels);
TEXTURE2D(_CurtainWall); SAMPLER(sampler_CurtainWall);

// 空の経度の折り返しで隣の列を重ねる。反射も同じ方向から読む。
half3 VistaStrip(float angle, float elevation, float mip)
{
    float u=frac(angle);
    float2 uv=float2(.006+.922*u,clamp(elevation,.006,.994));
    half3 a=SAMPLE_TEXTURE2D_LOD(_FlightVista,sampler_FlightVista,uv,mip).rgb;
    // 右端の継ぎ目以外は同じ列を参照する。分岐せずに両側の色を確定させる。
    float2 adjacent=float2(min(.994,uv.x+.922),uv.y);
    half3 b=SAMPLE_TEXTURE2D_LOD(_FlightVista,sampler_FlightVista,adjacent,mip).rgb;
    return lerp(b,a,smoothstep(0,.07,u));
}

float Longitude(float3 ray) { return atan2(ray.x,ray.z)*.15915494+.5; }

half3 StarMist(float3 ray, float angle)
{
    float height=.49+ray.y*.61-.13*ray.x+.083*ray.z;
    return VistaStrip(angle,height,.45)*(1-smoothstep(.32,.5,abs(height-.5)));
}

// 平面ごとに投影軸を固定。橋や外板は同じテクスチャから継ぎ目、金属感、窓灯りを取る。
float2 PanelUV(float3 w, half3 n)
{
    half3 a=abs(n);
    if(a.y>max(a.x,a.z)) return w.xz;
    return float2(a.x>a.z ? w.z:w.x,w.y);
}
half3 Cladding(half3 base, float2 uv, half sheen)
{
    half3 detail=SAMPLE_TEXTURE2D(_HullPanels,sampler_HullPanels,uv).rgb;
    half3 spec=max(0,detail-.45);
    return base*(.38+2.84*detail)+spec*(.21+.59*sheen)+half3(.05,.081,.14)*sheen*detail;
}
#endif
