// 空と塔の根元を同じ色調で描く。元の雲海は全ルートで共用。
half3 Horizon(float route)
{
    if(route>5.5) return half3(.57,.904,.98);
    if(route>4.5) return half3(.285,.148,.37);
    return route<3.5 ? half3(.68,.27,.32) : half3(.62,.84,.95);
}

// HELIX では天球上の球と薄い環を視線で交差判定。環の手前の部分だけを球の上に描く。
half3 OrbitalSky(half3 source, float3 ray)
{
    half3 sky=lerp(Horizon(5),half3(.038,.031,.164),smoothstep(-.045,.28,ray.y));
    sky=lerp(sky,half3(.004,.009,.054),smoothstep(.18,.82,ray.y));
    float3 cell=ray*187;
    float3 hash=frac(floor(cell)*float3(.1031,.11369,.13787));
    hash+=dot(hash,hash.yzx+33.33);
    float seed=frac((hash.x+hash.y)*hash.z);
    float3 off=frac(cell)-.5;
    sky+=smoothstep(.965,1,seed)*(1-smoothstep(0,.082,dot(off,off)))*smoothstep(0,.3,ray.y);
    half cloud=dot(source,half3(.3,.5,.2));
    sky=lerp(sky,half3(.084,.065,.23)+source*half3(.43,.32,.61),1-smoothstep(-.34,-.02,ray.y));
    sky+=half3(.53,.122,.091)*(.42+cloud)*exp2(-19*abs(ray.y-.015));

    float3 center=normalize(float3(-.34,.345,1));
    float cosine=dot(ray,center);
    if(cosine<.76) return sky;
    const float r=.248;
    float delta=cosine*cosine-1+r*r;
    float3 axis=normalize(float3(-.39,1,-.13));
    sky+=half3(.44,.13,.105)*exp2(-99*abs(delta));
    float depth=cosine-sqrt(max(0,delta));
    if(delta>0)
    {
        float3 n=(depth*ray-center)/r;
        float latitude=dot(n,axis);
        float swell=latitude*24+.64*sin(latitude*37+n.x)+.35*sin(8*n.x+latitude*7);
        float stripes=.235*sin(swell)+.39*sin(2.78*swell)+.13*cos(latitude*215);
        half3 albedo=lerp(half3(.63,.15,.118),half3(1,.76,.45),saturate(.55+stripes*.54+.23*latitude));
        half sun=saturate(.2+dot(n,normalize(float3(.82,.39,-.29))));
        half rim=pow(1-saturate(dot(-ray,n)),3);
        half3 globe=albedo*sun+half3(.071,.039,.127)+half3(1,.56,.22)*rim;
        sky=lerp(sky,globe,smoothstep(0,.0012,delta));
    }
    float ringDepth=dot(center,axis)/max(.001,dot(ray,axis));
    float band=length(ringDepth*ray-center)/r;
    if(band>1.23 && band<2.04 && (delta<0 || ringDepth<depth))
    {
        float strength=smoothstep(1.23,1.56,band)*(1-smoothstep(1.88,2.04,band));
        strength*=.54+.16*sin(53*band)+.078*cos(210*band);
        strength*=smoothstep(.012,.026,abs(band-1.77));
        sky=lerp(sky,half3(1,.64,.32),strength);
    }
    return sky;
}

half3 RouteSky(half3 source, float3 ray, float route)
{
    if (route < 0.5) return source;
    half light = dot(source,half3(.26,.57,.17));
    if(route>5.5)
    {
        float sun=saturate(dot(ray,normalize(float3(-.53,.52,.67))));
        half3 tint=lerp(Horizon(route),half3(.007,.43,.72),smoothstep(-.03,.42,ray.y));
        tint=lerp(tint,half3(.008,.146,.48),smoothstep(.37,.93,ray.y));
        tint=lerp(tint,half3(.995,.989,.94),.93*smoothstep(.29,.88,light)*smoothstep(.01,.26,ray.y));
        return tint+half3(1,.95,.81)*(.36*pow(sun,34)+.59*pow(sun,377)+3*smoothstep(.9988,.9994,sun));
    }
    if(route>4.5) return OrbitalSky(source,ray);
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
