#include "FlightVista.hlsl"
// 空と塔の根元を同じ色調で描く。元の雲海は全ルートで共用。
half3 Horizon(float route)
{
    if(route>28.5) return half3(.018,.032,.084);
    if(route>27.5) return half3(.94,.51,.26);
    if(route>26.5) return half3(.052,.022,.178);
    if(route>25.5) return half3(1,.47,.395);
    if(route>24.5) return half3(.992,.52,.278);
    if(route>23.5) return half3(.41,.818,.94);
    if(route>22.5) return half3(.137,.167,.355);
    if(route>21.5) return half3(.53,.079,.039);
    if(route>20.5) return half3(.009,.014,.048);
    if(route>19.5) return half3(.97,.43,.24);
    if(route>18.5) return half3(.158,.043,.154);
    if(route>17.5) return half3(.72,.91,1);
    if(route>16.5) return half3(.34,.61,.72);
    if(route>15.5) return half3(.61,.85,.96);
    if(route>14.5) return half3(.97,.62,.75);
    if(route>13.5) return half3(.49,.92,1);
    if(route>12.5) return half3(1,.7,.42);
    if(route>10.5) return half3(.013,.019,.066);
    if(route>9.5) return half3(.115,.074,.107);
    if(route>8.5) return half3(.50,.777,.96);
    if(route>7.5) return half3(.008,.252,.397);
    if(route>6.5) return half3(.043,.065,.149);
    if(route>5.5) return half3(.57,.904,.98);
    if(route>4.5) return half3(.285,.148,.37);
    return route<3.5 ? half3(.34,.117,.225) : half3(.62,.84,.95);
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

    sky+=StarMist(ray,Longitude(ray)+.42)*smoothstep(.01,.32,ray.y)*.85;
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

// 砂漠の遠景は地上と台地の上とで見下ろす角度を変える。地形末端にも同じ遠景を使用。
half3 DesertSky(float3 ray)
{
    float y=.435+.99*ray.y+.00017*_WorldSpaceCameraPos.y;
    half3 sand=VistaStrip(Longitude(ray)*2+.135,y,0);
    sand=lerp(sand,half3(.012,.094,.245),smoothstep(.81,1.13,y));
    sand=lerp(half3(.68,.255,.066),sand,smoothstep(-.1,.12,y));
    float facing=saturate(dot(ray,normalize(float3(-.68,.33,.66))));
    sand=lerp(sand,half3(.89,.372,.156),.41*(1-smoothstep(.18,.414,y)));
    return sand+half3(1,.69,.32)*(.29*pow(facing,16)+.68*pow(facing,250)+3*smoothstep(.99947,.99967,facing));
}

half3 RouteSky(half3 source, float3 ray, float route)
{
    if (route < 0.5) return source;
    if (route>28.5)
    {
        half h=smoothstep(-.05,.46,ray.y);
        half3 midnight=lerp(Horizon(route),half3(.001,.002,.017),h);
        half cloud=saturate(source.b*1.3-source.r*.18);
        return midnight*(.63+.41*cloud)+half3(.037,.014,.035)*(1-h)*cloud;
    }
    if (route>27.5) return DesertSky(ray);
    half light = dot(source,half3(.26,.57,.17));
    if(route>12.5)
    {
        bool harbour=abs(route-19)<.5;
        bool storm=abs(route-23)<.5;
        if(route>26.5) return OrbitalSky(source,ray);
        bool lava=abs(route-22)<.5;
        half3 high=half3(.026,.25,.64);
        if(harbour || storm) high=half3(.009,.007,.064);
        if(lava)
        {
            // 灰雲の縁に低い夕日、上空に冷たい色を残して溶岩の熱と分ける。
            float horizon=saturate(ray.y+.04);
            half3 dusk=lerp(Horizon(22),half3(.045,.026,.064),smoothstep(.013,.44,horizon));
            float sun=saturate(dot(ray,normalize(float3(-.46,.22,.92))));
            half3 ash=lerp(half3(.02,.015,.038),half3(.43,.108,.056),smoothstep(.12,.86,light));
            float veil=smoothstep(.035,.29,horizon);
            dusk=lerp(dusk,ash,veil*.73);
            dusk+=half3(.77,.168,.056)*(.32*pow(sun,12)+.88*pow(sun,112));
            dusk+=half3(1,.602,.22)*(.39*pow(sun,321)+smoothstep(.9991,.99944,sun))*(.96-.57*veil*light);
            return dusk;
        }
        if(abs(route-15)<.5 || abs(route-20)<.5) high=half3(.132,.091,.46);
        if(abs(route-25)<.5) high=half3(.086,.134,.324);
        if(abs(route-26)<.5) high=half3(.125,.048,.38);
        half3 sky=lerp(Horizon(route),high,smoothstep(-.04,.47,abs(ray.y)));
        half3 cloud=half3(1,.942,.874);
        if(harbour) cloud=half3(.092,.033,.18);
        if(storm) cloud=half3(.27,.37,.53);
        half mist=smoothstep(.29,.89,light)*smoothstep(.023,.33,abs(ray.y));
        if(storm) return lerp(sky,cloud,mist)+Horizon(route)*(.47*light);
        float sun=saturate(dot(ray,normalize(float3(-.39,harbour?.293:.17,.86))));
        half3 glow=harbour?half3(.99,.21,.081):half3(.98,.59,.23);
        sky+=glow*(.19*pow(sun,34)+.56*pow(sun,241));
        sky+=half3(1,.82,.583)*(.57*pow(sun,570)+smoothstep(.99938,.99961,sun));
        return lerp(sky,cloud,mist*.73);
    }
    if(route>9.5) return lerp(Horizon(route),half3(.066,.088,.147)+.23*source,smoothstep(.01,.7,ray.y));
    if(route>8.5)
    {
        float sun=saturate(dot(ray,normalize(float3(-.4,.41,.74))));
        half3 air=lerp(Horizon(route),half3(.019,.32,.68),smoothstep(-.18,.65,ray.y));
        air=lerp(air,half3(.98,.965,.91),smoothstep(.4,.9,light)*smoothstep(.02,.3,ray.y));
        return air+half3(1,.88,.62)*(.45*pow(sun,24)+.86*pow(sun,247)+3*smoothstep(.998,.999,sun));
    }
    if(route>7.5)
    {
        // 海面の明るい窓と、遠方へ拡散する光の柱。
        float3 sun=normalize(float3(-.39,.67,.76));
        float facing=saturate(dot(ray,sun));
        float a=ray.x*2.6+ray.z*.85+.16*ray.y;
        float t=_Time.y*.087;
        float shaft=.51+.27*sin(a*17+t)+.17*cos(a*36+.49*sin(13*a)-t)+.056*sin(a*96+2*t);
        half3 water=lerp(half3(.002,.037,.12),half3(.014,.39,.52),smoothstep(-.55,.31,ray.y));
        water+=half3(.024,.35,.36)*(shaft*shaft)*(.3+.7*facing)*smoothstep(-.46,.41,ray.y);
        float2 ripple=ray.xz/max(.16,ray.y+.19);
        float waves=sin(9*ripple.x+sin(ripple.y*12)+t)+sin(38*ripple.y+1.4*sin(17*ripple.x)-t);
        water+=half3(.26,.66,.64)*smoothstep(.26,.87,ray.y)*(.72+.16*waves);
        return water+half3(.56,.84,.77)*(pow(facing,24)*.58+pow(facing,131)*.63);
    }
    if(route>6.5) return half3(.043,.065,.149);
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
        glow += half3(1.0,.61,.21)*(pow(sun,24)*.5+smoothstep(.99932,.99964,sun)*1.75);
        return lerp(glow*.55,glow,horizon);
    }
    half3 night = lerp(half3(.02,.012,.112),half3(.35,.26,.63),light * light);
    float wave = ray.y + .12*sin(6*ray.x + 3*ray.z);
    half arc = exp2(-13*abs(wave-.29))*(.67+.32*sin(21*ray.z+11*ray.x));
    return night * (.36+.65*horizon) + half3(.015,.42,.47)*arc + half3(.015,.11,.2)*horizon;
}
