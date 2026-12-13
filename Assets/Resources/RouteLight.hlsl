// 空と塔の根元を同じ色調で描く。元の雲海は全ルートで共用。
half3 Horizon(float route)
{
    return route<3.5 ? half3(.68,.27,.32) : half3(.62,.84,.95);
}

half3 RouteSky(half3 source, float3 ray, float route)
{
    if (route < 0.5) return source;
    half light = dot(source,half3(.26,.57,.17));
    if(route>2.5)
    {
        bool bay=route<3.5;
        half3 middle=bay ? half3(.26,.116,.36) : half3(.14,.56,.81);
        half3 zenith=bay ? half3(.023,.032,.18) : half3(.016,.205,.54);
        half3 tint=lerp(Horizon(route),middle,smoothstep(-.02,.27,ray.y));
        tint=lerp(tint,zenith,smoothstep(.18,.72,ray.y));
        float3 sunDir=bay ? normalize(float3(.39,.123,.91)) : normalize(float3(-.53,.52,.67));
        float spot=saturate(dot(ray,sunDir));
        half3 sunlight=bay ? half3(1,.47,.15) : half3(1,.91,.68);
        half cloud=smoothstep(.22,.82,light)*smoothstep(.05,.44,ray.y);
        tint=lerp(tint,bay ? half3(.82,.32,.42) : half3(.93,.97,1),cloud*(bay?.51:.87));
        tint+=sunlight*(pow(spot,15)*.21+pow(spot,145)*.55+smoothstep(.9983,.99855,spot)*3.5);
        return tint;
    }
    half horizon = saturate(1.0-abs(ray.y)*2.1);
    if (route < 1.5)
    {
        half3 glow = lerp(half3(.14,.065,.22),half3(1.0,.36,.145),light);
        glow += light * light * half3(.35,.42,.28);
        float sun = saturate(dot(ray,normalize(float3(-.44,.115,.89))));
        glow += half3(1.0,.61,.21)*(pow(sun,24)*.5+smoothstep(.997,.9978,sun)*2);
        return lerp(glow*.55,glow,horizon);
    }
    half3 night = lerp(half3(.02,.012,.112),half3(.35,.26,.63),light * light);
    float wave = ray.y + .12*sin(6*ray.x + 3*ray.z);
    half arc = exp2(-13*abs(wave-.29))*(.67+.32*sin(21*ray.z+11*ray.x));
    return night * (.36+.65*horizon) + half3(.015,.42,.47)*arc + half3(.015,.11,.2)*horizon;
}
