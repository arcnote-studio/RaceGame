// 軌道上から眺める惑星。既存の雲海テクスチャを惑星の雲と星雲の濃淡に使う。
float OrbitHash(float3 q)
{
    float3 p=frac(q*float3(.1031,.11369,.13787));
    p+=dot(p,p.yzx+31.63);
    return frac((p.x+p.y)*p.z);
}

half3 StarField(float3 ray,half3 cloud)
{
    float3 p=ray*126;
    float star=OrbitHash(floor(p));
    float3 offset=frac(p)-.5;
    float spot=dot(offset,offset);
    half3 sky=half3(.001,.003,.015);
    float wisps=dot(cloud,half3(.45,.4,.15));
    float band=ray.y-.38*ray.x+.21*ray.z;
    float dust=exp2(-7*abs(band+.19*wisps));
    sky+=lerp(half3(.034,.072,.174),half3(.204,.056,.293),saturate(ray.z+.38))*
        (dust*(.23+1.22*wisps)+.09*wisps);
    sky+=half3(.54,.81,1)*step(.83,star)*(1-smoothstep(0,.048,spot))*(.32+1.8*smoothstep(.96,1,star));
    float3 bright=ray*39;
    float seed=OrbitHash(floor(bright));
    float3 d=frac(bright)-.5;
    sky+=lerp(half3(1,.65,.4),half3(.5,.73,1),frac(seed*33))*step(.93,seed)*
        (.26*exp2(-98*dot(d,d))+1.4*exp2(-670*dot(d,d)));
    return sky*.83+StarMist(ray,Longitude(ray)+.116*_Route)*.81;
}

half3 StardockSky(float3 ray,half3 cloud)
{
    // 視点から青い惑星への接線。コースを一周すると昼側から夜側へ回り込む。
    float3 axis=normalize(float3(-.138,-1,.05));
    float3 light=normalize(float3(.83,.12,.55));
    float v=dot(ray,axis);
    float rim=v-.307;
    float sun=saturate(dot(ray,light));
    half3 sky=0;
    if(rim>0)
    {
        float t=v-sqrt(max(0,v*v-.307*.307));
        float3 n=normalize(ray*t-axis);
        float2 map=n.xz*1.9+float2(.52,.55);
        float2 drift=float2(_Time.y*.00094,0);
        half3 vapor=SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,frac(map+drift),0).rgb;
        half3 fine=SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,frac(map.yx*2.83+drift),0).rgb;
        float swirl=sin(37*n.x+25*n.z+sin(52*n.z));
        float clouds=smoothstep(.29,.79,vapor.r*.92+fine.r*.48+.068*swirl);
        float day=smoothstep(-.045,.31,dot(n,light)+.14);
        half3 ocean=lerp(half3(.004,.064,.27),half3(.01,.4,.59),smoothstep(.3,.68,vapor.b));
        half3 earth=lerp(ocean,half3(.76,.94,1),clouds)*(.036+.94*day);
        float lights=OrbitHash(floor(n*940));
        earth+=half3(1,.47,.078)*(1-day)*step(.94,lights)*smoothstep(.45,.71,fine.r);
        earth+=half3(.028,.31,.66)*exp2(-12*rim)*(.68+.55*day);
        sky=earth+half3(.52,.86,1.1)*exp2(-109*rim);
    }
    else
    {
        sky=StarField(ray,cloud);
        sky+=half3(.037,.34,.91)*exp2(48*rim)+half3(.28,.69,.94)*exp2(215*rim);
        sky+=half3(1,.65,.31)*(.31*pow(sun,43)+1.05*pow(sun,490)+3*smoothstep(.9989,.99935,sun));

        // 暖色の衛星と、衛星本体の前後にまたがる細い環。
        float3 center=normalize(float3(-.57,.198,1));
        float facing=dot(ray,center);
        if(facing>.83)
        {
            const float radius=.159;
            float disc=facing*facing+radius*radius-1;
            float depth=facing-sqrt(max(0,disc));
            float3 plane=normalize(float3(-.29,1,.04));
            sky+=half3(.4,.077,.08)*exp2(-230*abs(disc));
            if(disc>0)
            {
                float3 normal=(ray*depth-center)/radius;
                float latitude=dot(normal,plane);
                float stripes=.5+.18*sin(latitude*33+sin(normal.z*6))+.12*sin(latitude*62)+.1*sin(latitude*126);
                half3 albedo=lerp(half3(.39,.053,.023),half3(1,.79,.52),stripes);
                half3 moon=albedo*saturate(dot(normal,light)+.19)+half3(.044,.014,.05);
                moon+=half3(.9,.31,.11)*pow(1-saturate(dot(-ray,normal)),3);
                sky=lerp(sky,moon,smoothstep(0,.00065,disc));
            }
            float b=dot(ray,plane);
            float ringZ=dot(center,plane)/max(.001,b);
            float r=length(ray*ringZ-center)/radius;
            if(r>1.2 && r<2.65 && (disc<0 || ringZ<depth))
            {
                float opacity=smoothstep(1.2,1.44,r)*(1-smoothstep(2.35,2.65,r))*smoothstep(.03,.06,abs(r-2.06));
                sky=lerp(sky,half3(1,.66,.41),opacity*(.58+.22*sin(r*69)+.17*sin(r*14)));
            }
        }
    }
    return sky;
}

// 隕石帯では地平線を消し、遠方の降着円盤と反対側の青い連星を方角の目印にする。
half3 MeteorSky(float3 ray,half3 cloud)
{
    float3 center=normalize(float3(.57,.24,1));
    float3 axis=normalize(cross(float3(.24,1,0),center));
    float3 up=cross(center,axis);
    float facing=dot(ray,center);
    float2 p=float2(dot(ray,axis),dot(ray,up));
    float radius=length(p);
    float band=dot(ray,normalize(float3(-.24,1,.18)))+.24*(cloud.g-.34);
    float filaments=exp2(-9*abs(band))*(.22+cloud.g*1.21);
    half3 sky=StarField(ray,cloud)*half3(.62,.47,.89);
    sky+=lerp(half3(.31,.033,.24),half3(.033,.38,.46),saturate(.55-ray.x+.26*ray.z))*
        (filaments*(.85+.34*sin(34*band+cloud.b*9)));
    float3 sun=normalize(float3(-.38,.19,-1));
    float lobe=saturate(dot(sun,ray));
    float companion=saturate(dot(normalize(sun+float3(.085,-.05,0)),ray));
    sky+=half3(.14,.64,1)*(.35*pow(lobe,33)+1.6*pow(lobe,560)+4*smoothstep(.99972,.99997,lobe));
    sky+=half3(1,.45,.3)*(.78*pow(companion,1086)+3*smoothstep(.99985,.99997,companion));
    if(facing>.32)
    {
        // 円盤の上下の像を光輪の外側に沿わせ、中心は背景を遮る黒い影にする。
        float ring=.153;
        float d=radius-ring;
        float bias=1-smoothstep(.35,.94,radius);
        float lift=exp2(-6.5*abs(p.x));
        float y=p.y-.007;
        float arc=max(0,.185-p.x*p.x*2.82);
        float local=abs(y)-arc;
        float2 disc=float2(p.x,local*5.2);
        float discR=length(disc);
        float beam=abs(y+.013*lift);
        float shear=27*discR+sin(34*p.x)*.3+cloud.b*1.8;
        float strands=.82+.14*sin(3*shear)+.14*sin(7*shear+.4);
        float bend=exp2(-82*abs(local))*.78*lift;
        float streak=(exp2(-67*beam)*.8+exp2(-349*beam))*strands;
        float halo=exp2(-16*abs(d))+.32*exp2(-15*beam);
        half3 fire=lerp(half3(1,.22,.06),half3(1,.76,.47),saturate(.59-1.5*p.x));
        sky+=bias*(half3(.54,.063,.064)*halo+fire*(streak+bend));
        sky=lerp(half3(.001,.001,.008),sky,smoothstep(-.004,.002,d));
        sky+=half3(1,.65,.32)*exp2(-344*abs(d))*1.46;
    }
    return sky;
}
