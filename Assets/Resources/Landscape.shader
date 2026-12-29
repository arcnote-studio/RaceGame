Shader "RaceGame/Landscape"
{
    Properties
    {
        _Route ("Route", Float) = 3
        _Gneiss ("Mountain rock", 2D) = "white" {}
        _FlightVista ("Horizon", 2D)="black" {}
        _HullPanels ("Cladding", 2D)="gray" {}
        _CurtainWall ("Glass", 2D)="black" {}
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RouteLight.hlsl"
            TEXTURE2D(_Gneiss);
            SAMPLER(sampler_Gneiss);
            CBUFFER_START(UnityPerMaterial)
                float _Route;
            CBUFFER_END
            struct Input { float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half4 color:COLOR;
            };
            Varyings vert(Input v)
            {
                Varyings o;
                o.world=TransformObjectToWorld(v.pos.xyz);
                o.normal=TransformObjectToWorldNormal(v.normal);
                if((abs(_Route-14)<.5 || abs(_Route-4)<.5) && v.color.a>.7h && v.color.a<.9h)
                {
                    // 格子だけをカメラに追従させ、波の位相はワールド座標で固定する。
                    o.world.xz+=floor(_WorldSpaceCameraPos.xz/8)*8;
                    float2 delta=o.world.xz-_WorldSpaceCameraPos.xz;
                    float nearSea=1-smoothstep(165,307,length(delta));
                    float3 kx=float3(.082,-.053,.181), kz=float3(.042,.141,-.091);
                    float3 phase=o.world.x*kx+o.world.z*kz-_Time.y*float3(.95,1.22,1.43);
                    float3 height=float3(.52,.26,.10)*nearSea;
                    float3 slope=height*cos(phase);
                    o.world.y+=dot(height,sin(phase));
                    o.normal=normalize(float3(-dot(kx,slope),1,-dot(kz,slope)));
                }
                o.clip=TransformWorldToHClip(o.world);
                // In the harbour the sea fills gaps between reflected facades.
                // Keep its world-space coordinates for wave shading, with depth behind the skyline.
                if(abs(_Route-19)<.5 && v.color.a>.7h && v.color.a<.9h)
                    o.clip.z=lerp(o.clip.z,UNITY_RAW_FAR_CLIP_VALUE*o.clip.w,.999);
                o.uv=v.uv;
                o.color=v.color;
                return o;
            }
            float variation(float2 cell)
            {
                float3 v=frac(cell.xyx*float3(.1031,.1077,.0973));
                v+=dot(v,v.yzx+19.19);
                return frac((v.x+v.y)*v.z);
            }
            half3 glass(float2 uv,float3 w,half3 albedo,half3 n,half3 v,float d)
            {
                float2 seed=floor(albedo.rg*87);
                float2 tex=uv/float2(78,68)+seed*.121;
                float2 cell=floor(tex*float2(24,14));
                half3 curtain=SAMPLE_TEXTURE2D(_CurtainWall,sampler_CurtainWall,tex).rgb;
                float frame=variation(cell);
                half3 interior=lerp(half3(.52,.84,1.15),half3(1.28,.68,.37),variation(floor(tex*3)+seed));
                half3 wall=curtain*(.47+frame*.6)*interior+albedo*.041;
                // 通りの反対側を窓ごとにわずかに異なる角度で映す。
                float3 ray=reflect(-v,n);
                float az=Longitude(ray)*2+(_Route>10?.29:0)+.0017*frame;
                if(abs(_Route-16)<.5)
                {
                    half3 reflected=VistaStrip(az,max(.41,.42+ray.y*.82),1.9);
                    wall=wall*.81+reflected*.33+albedo*.33;
                }
                else
                {
                    half3 opposite=VistaStrip(az,.39+ray.y*.56,2.14+min(d*.002,2));
                    half grazing=1-saturate(dot(v,n));
                    wall+=opposite*(.105+.34*grazing*grazing)+half3(.024,.044,.092)*grazing*grazing;
                    // 数階ごとに設備階を設ける。光の芯より広い範囲を照らしてガラスに色を拾わせる。
                    float deck=abs(frac((uv.y+seed.x*.86)/(63+seed.y*3))-.5);
                    half zone=1-smoothstep(.026,.051,deck);
                    float rail=abs(deck-.025);
                    half led=(1-smoothstep(.003,.008+min(.019,fwidth(uv.y)*.005),rail))*(1-smoothstep(280,946,d));
                    half3 strip=lerp(half3(.073,.66,1),half3(1,.296,.126),step(.5,frac(seed.y*.372)));
                    wall=lerp(wall,half3(.009,.016,.039),.8*zone);
                    wall+=strip*(.48*led+.081*exp2(-56*rail));
                    wall+=half3(.012,.019,.061)*smoothstep(180,530,w.y);
                    if(_Route<3.5)
                    {
                        // NEON BAY: panes across the canal return moving streaks of the opposite bank.
                        float pane=dot(w.xz,float2(n.z,-n.x))*.038+ray.x*2.2+ray.z*3.7;
                        half sweep=exp2(-12*abs(frac(pane)-.5));
                        half3 tint=lerp(half3(.01,.56,1),half3(1,.018,.22),smoothstep(-.7,.7,sin(2.8*pane)));
                        wall=wall*(.72+.24*smoothstep(.02,.38,curtain.r+curtain.b))
                            +tint*(.041+.17*sweep)*(.37+.63*grazing);
                    }
                }
                return wall;
            }
            half3 stone(float3 w, half3 n)
            {
                // ワールド座標から三方向に同じ岩肌を投影。岩壁と棚の継ぎ目も連続する。
                float3 p=w/139;
                float fault=sin(p.z*.91+p.x*.48)+sin(p.x*1.27+p.y*.46);
                p.y+=.107*fault;
                p.xz+=.069*float2(sin(p.y*1.91+p.z),cos(p.y*1.62+p.x));
                half3 blend=n*n;
                blend*=blend;
                blend/=max(.001,dot(blend,half3(1,1,1)));
                half3 cliff=SAMPLE_TEXTURE2D(_Gneiss,sampler_Gneiss,p.zy).rgb*blend.x
                          +SAMPLE_TEXTURE2D(_Gneiss,sampler_Gneiss,p.xz).rgb*blend.y
                          +SAMPLE_TEXTURE2D(_Gneiss,sampler_Gneiss,p.xy).rgb*blend.z;
                // 斜面の緑、雪線、濡れた裾。細かい割れ目に合わせて地層の境界を崩す。
                half detail=SAMPLE_TEXTURE2D(_Gneiss,sampler_Gneiss,float2(p.x-p.z*.74,p.y+p.z*.45)*3.31).g;
                half veins=saturate((cliff.g-.13)*2.1+(detail-.22)*.92);
                half moss=smoothstep(.38,.75,abs(n.y)+.35*veins+.09*fault)*(1-smoothstep(275,525,w.y));
                half3 base=cliff*half3(1.09,1.13,1.18)*(.65+detail*1.28);
                half3 cover=lerp(half3(.024,.098,.059),half3(.22,.44,.104),veins);
                base=lerp(base,cover,moss*.94);
                half snow=smoothstep(640,727,w.y+52*fault+101*abs(n.y)+78*veins);
                base=lerp(base,half3(.75,.88,1)*(.81+.46*detail),snow);
                half sun=saturate(dot(n,normalize(half3(-.53,.52,.67)))*.85+.15);
                // 以遠の稜線と手前の岩肌に大きさの違う陰影を重ねる。
                half flank=.5+.5*sin(.93*p.x+1.65*p.z+1.13*p.y+fault);
                half shadow=smoothstep(.28,.7,flank+.18*veins);
                half gutter=saturate((veins-.32)*1.42);
                half3 light=half3(.224,.429,.68)*(.72+.32*n.y)+half3(1.5,1.33,1.04)*sun*(.51+.61*shadow);
                base*=.83+.35*gutter+.16*shadow;
                if(abs(_Route-14)<.5)
                    base=lerp(base,cover*half3(.81,1.09,.67),saturate(.34+.7*abs(n.y)));
                if(abs(_Route-18)<.5)
                {
                    half shelf=.34*abs(n.y)+.29*veins+.13*fault+.27*detail;
                    half ice=smoothstep(.17,.45,shelf+w.y*.00069+.14*saturate(1-w.y*.013));
                    half3 frost=half3(.72,.864,1)*(.75+detail*.64);
                    half3 rock=cliff*half3(.91,1.69,2.42)+half3(.04,.08,.14);
                    return lerp(rock,frost,ice)*(.63*light+half3(.129,.225,.36))+half3(.047,.12,.22)*gutter;
                }
                if(abs(_Route-13)<.5)
                    return (.118+cliff)*(1+.26*sin(35*p.y+detail*2))*half3(1.93,.71,.32)*light;
                half occlusion=lerp(.57,1.0,smoothstep(-80,161,w.y));
                return base*light*occlusion;
            }
            float ripple(float2 uv)
            {
                float2 grid=floor(uv), f=frac(uv);
                f=f*f*(3-2*f);
                return lerp(lerp(variation(grid),variation(grid+float2(1,0)),f.x),
                    lerp(variation(grid+float2(0,1)),variation(grid+1),f.x),f.y);
            }
            half3 river(float3 w,half3 v,half3 n)
            {
                float t=_Time.y;
                float2 drift=float2(.31*t,-.175*t);
                float swell=ripple(w.xz*.046+drift);
                float wave=ripple(w.xz*float2(.12,.26)-drift+swell*.78);
                half fresnel=pow(1-saturate(v.y),3);
                bool bay=_Route<3.5;
                half3 deep=half3(.005,.164,.225);
                float reflection=ripple(w.xz*.007+(.045*wave+.089*swell));
                half3 water=deep;
                if(bay || abs(_Route-19)<.5)
                {
                    // 反射の縦筋を岸に向け、さざ波で小さく崩す。水面の砂嵐を防ぐため遠くは粗いミップに。
                    float port=step(10,_Route);
                    float az=Longitude(-v)*2+port*.29;
                    float chop=(wave-.5)*.014+(swell-.5)*.009;
                    float depth=saturate(v.y*1.46);
                    half3 lights=VistaStrip(az+chop,.315-.275*depth+chop*3,1.1+fresnel*1.4);
                    half3 ink=half3(.006,.013,.047)+half3(.037,.006,.018)*port;
                    half3 ribbon=lerp(half3(.015,.49,.83),half3(.91,.028,.198),smoothstep(.33,.67,reflection));
                    half3 city=lights*lerp(half3(.78,.73,1.18),half3(1.06,.45,.58),port);
                    water=ink+city*(.5+fresnel*.43+chop*26)+ribbon*(.036+.23*smoothstep(.49,.85,wave)*swell);
                    if(port>.5) water=half3(.002,.006,.021)+water*half3(.19,.45,.54);
                    else
                    {
                        half bars=exp2(-13*abs(frac(az*39+chop*23)-.5));
                        water*=half3(.54,.65,.91);
                        water+=ribbon*(.18+.72*bars)*smoothstep(.24,.87,swell*.47+wave*.53);
                    }
                }
                else if(abs(_Route-18)<.5)
                {
                    // Wind-scoured snow. Keep the fine ridge lines out of the distance.
                    float s=w.x*.061+w.z*.022+reflection*5;
                    half ridge=smoothstep(.48,.97,sin(s+.29*swell));
                    half drift=smoothstep(.31,.79,reflection+.12*wave);
                    water=lerp(half3(.21,.45,.73),half3(.88,.97,1),drift*.61+.24*ridge+.15*swell);
                }
                else if(abs(_Route-13)<.5) {
                    half dunes=sin(w.x*.043+w.z*.017+2*swell+5*reflection);
                    half3 sand=half3(.67,.347,.155)*(.75+.23*reflection+.071*dunes+.06*wave);
                    // The salt flat alternates between chalk and shallow reflective brine.
                    half wet=smoothstep(.34,.61,reflection+.12*dunes);
                    half3 sky=VistaStrip(Longitude(-v)*2+.301+.005*wave,.45+.64*v.y,1.43);
                    half3 salt=lerp(half3(.88,.76,.58),half3(.94,.86,.76),swell);
                    half3 mirror=lerp(half3(.27,.43,.56),sky*half3(.96,.79,.65),.43+.48*fresnel);
                    water=lerp(lerp(sand,salt,.72),mirror,.19+.73*wet);
                }
                else if(abs(_Route-20)<.5) water=half3(.131,.091,.122)*(.61+.51*reflection+.11*swell);
                else if(abs(_Route-16)<.5 || abs(_Route-17)<.5 || abs(_Route-24)<.5)
                {
                    half3 sky=VistaStrip(Longitude(-v)*2+.008*wave,.31+.73*v.y+.056*swell,2.23);
                    half3 lake=half3(.008,.087,.143)*(.5+.52*wave+.51*reflection);
                    water=lerp(lake,sky*.66,.09+.58*fresnel)+half3(.36,.54,.57)*smoothstep(.79,.93,wave*.4+swell*.6);
                    half crest=smoothstep(.57,.81,.67*wave+.33*swell);
                    if(abs(_Route-16)<.5)
                        water+=half3(.62,.77,.91)*crest*(.14+.69*fresnel);
                    else
                    {
                        half shallows=smoothstep(.36,.73,reflection+.27*crest);
                        water+=half3(.017,.24,.21)*shallows*(1-fresnel);
                        water+=half3(.55,.84,.86)*crest*crest*.32;
                    }
                }
                else if(_Route>15.5) water=half3(.036,.17,.236)*(.54+.61*wave)+Horizon(_Route)*fresnel*.48;
                else if(_Route>5.5)
                {
                    float reef=ripple(w.xz*.00191+.12*reflection);
                    half3 lagoon=lerp(half3(.003,.108,.28),half3(.009,.689,.637),smoothstep(.14,.9,reef));
                    float shine=dot(v,normalize(float3(.53,.52,-.67)));
                    float glitter=smoothstep(.64,.93,wave*.52+swell*.48);
                    float foam=smoothstep(.742,.91,swell*.37+wave*.3+reflection*.33);
                    half3 sea=lagoon*(.7+.28*wave+.19*swell)+half3(.58,.93,1)*foam;
                    sea+=half3(1,.91,.73)*glitter*(.21+3.5*pow(saturate(shine),12));
                    half3 sky=VistaStrip(Longitude(-v)*2+_Route*.177+(wave-.5)*.031,.39+.84*v.y+swell*.051,2);
                    sea+=half3(.104,.34,.27)*smoothstep(.56,.84,reflection)*swell;
                    if(abs(_Route-14)<.5)
                    {
                        // 波の斜面で空の映り込みを変え、波頭には途切れた白い反射を走らせる。
                        float face=dot(n.xz,float2(.82,-.57));
                        float crest=smoothstep(.018,.084,face+.035*(wave-.5));
                        sea*=1+1.86*face;
                        sea+=half3(.44,.78,.83)*crest*smoothstep(.37,.84,.65*wave+.35*swell);
                        fresnel=pow(1-saturate(dot(v,n)),3);
                    }
                    half shoal=smoothstep(.35,.82,reef+.17*swell);
                    sea*=lerp(half3(.49,.63,.88),half3(1,1.15,1.07),shoal);
                    half surf=1-smoothstep(.008,.05,abs(reef+.136*wave-.69));
                    sea+=half3(.59,.98,.95)*surf*smoothstep(.41,.83,swell)*.55;
                    water=lerp(sea,sky*.8,.074+.72*fresnel);
                }
                else
                {
                    half3 sheen=half3(.019,.56,.418);
                    half3 color=lerp(deep,sheen,(swell*.21+wave*.12+.22*reflection)*(.72+.28*reflection));
                    // 峡谷の水面。波の傾きに合わせて岩壁の映り込みと白波が動く。
                    float face=dot(n.xz,float2(.82,-.57));
                    fresnel=pow(1-saturate(dot(v,n)),3);
                    half3 cliffs=VistaStrip(Longitude(-v)*2+.068+.015*(wave-.5)+n.x*.34,.25+.76*v.y+.04*swell+n.z*.52,2.3);
                    color=lerp(color,cliffs*half3(.49,.71,.88),.12+fresnel*.64);
                    half glint=smoothstep(.76,.965,wave*.54+swell*.46+face);
                    half crest=smoothstep(.018,.08,face+.035*(wave-.5))*smoothstep(.33,.83,.65*wave+.35*swell);
                    water=color*(1+2.1*face)+glint*half3(.48,.77,.87)*.65+crest*half3(.38,.73,.73);
                }
                return water;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 toEye=_WorldSpaceCameraPos.xyz-i.world;
                float d=length(toEye);
                half3 v=toEye/max(.001,d);
                half3 n=normalize(i.normal);
                n=dot(n,v)<0 ? -n : n;
                half3 albedo=i.color.rgb*i.color.rgb;
                half3 col;
                if(i.color.a<.1)
                {
                    half rim=1-saturate(dot(n,v));
                    half3 panel=albedo*(.32+.75*saturate(n.y*.65+n.z*.29+n.x*.33));
                    col=Cladding(panel,PanelUV(i.world,n)*.031,rim*rim);
                    if(_Route<3.5 || abs(_Route-19)<.5) col=col*half3(.49,.57,.78)+half3(.013,.024,.057)*rim;
                    if(abs(_Route-21)<.5) col*=half3(.7,.78,1.02);
                    if(abs(_Route-16)<.5 && i.world.y<42 && abs(n.y)<.13)
                    {
                        float2 q=PanelUV(i.world,n);
                        half rib=smoothstep(.18,.42,abs(frac(q.x*.41)-.5));
                        col*=.85+.32*rib*(1-smoothstep(160,560,d));
                    }
                }
                else if(i.color.a<.3) col=glass(i.uv,i.world,albedo,n,v,d);
                else if(i.color.a<.5)
                {
                    col=albedo*1.49;
                    if(abs(_Route-19)<.5)
                    {
                        // Light the lantern ribs and shaded eaves without bleaching the gold trim.
                        half silk=1-smoothstep(.025,.13,albedo.g);
                        half lamp=saturate(.44+.56*dot(n,half3(-.71,.51,.48)));
                        col=albedo*(.58+.66*lamp)+silk*half3(.48,.13,.008)*lamp;
                    }
                }
                else if(i.color.a<.7 && abs(_Route-20)<.5)
                {
                    float2 slab=i.world.xz*float2(.044,.032);
                    float2 slabEdge=abs(frac(slab)-.5);
                    half groove=smoothstep(.478,.5,max(slabEdge.x,slabEdge.y));
                    half grit=SAMPLE_TEXTURE2D(_Gneiss,sampler_Gneiss,i.world.xz*.036).g;
                    half3 sky=VistaStrip(Longitude(-v)*2+.54,.418+.82*v.y,2.8);
                    half shine=pow(1-saturate(v.y),4);
                    col=albedo*(.54+grit*1.67-.26*groove+.31*variation(floor(slab)));
                    col+=half3(.68,.36,.29)*sky*(.06+.51*shine);
                    // Both runways share the placement and spacing used by Airstrip.
                    float x=min(abs(i.world.x),abs(i.world.x-634));
                    float z=i.world.z-480;
                    half tread=exp2(-.23*abs(x-13))*smoothstep(350,1400,abs(z));
                    half lamps=exp2(-.15*abs(x-83)-6*abs(frac(z/87+.5)-.5));
                    half sun=pow(saturate(dot(-v.xz,half2(-.41,.91))),17);
                    col*=1-.52*tread;
                    col+=half3(1,.36,.12)*sun*(.39+grit)*(.14+.71*shine);
                    col+=lerp(half3(.11,.57,1),half3(1,.47,.08),step(1348,abs(z)))*lamps*.65;
                }
                else if(i.color.a<.7) col=stone(i.world,n);
                else if(i.color.a<.9) col=river(i.world,v,n);
                else
                {
                    half grains=SAMPLE_TEXTURE2D(_Gneiss,sampler_Gneiss,PanelUV(i.world,n)*.024).g;
                    col=albedo*(.45+.97*saturate(dot(n,half3(-.53,.52,.67))))*(.53+1.44*grains);
                }
                if(_Route>23.5 && _Route<26.5)
                {
                    if(_Route<24.5 && i.color.a>.5 && i.color.a<.7)
                    {
                        half wet=sin(i.world.y*.075+i.world.x*.055);
                        col=col*half3(.85,1.08,1.04)+half3(.014,.046,.06)*(.9+.23*wet);
                    }
                    if(_Route>24.5 && _Route<25.5 && i.color.a>.5)
                    {
                        float strata=.76+.13*sin(i.world.y*.24+i.world.x*.018)+.1*sin(i.world.z*.06);
                        if(i.color.a>.7)
                        {
                            half dune=sin(i.world.x*.033+sin(i.world.z*.021)*3);
                            col=half3(.55,.15,.037)*(.82+.114*dune+.068*sin(i.world.z*.32+dune*4));
                        }
                        else col=(col.g+.032)*half3(2.4,.64,.27)*strata;
                    }
                    if(_Route>25.5)
                    {
                        half w=saturate(dot(reflect(-v,n),normalize(float3(-.47,.2,.89))));
                        if(i.color.a>.9)
                        {
                            half3 facet=albedo*(.35+.28*n.x+.37*n.z+.24*n.y);
                            half3 glint=.33+.25*cos(6.28*(float3(.24,.51,.83)+dot(n,v)+i.world.y*.001));
                            float3 mirror=reflect(-v,n);
                            half3 ref=VistaStrip(Longitude(mirror)*2+.602,.5+.47*mirror.y,1.08);
                            half veins=ripple(float2(i.world.x+i.world.z,i.world.y*.48)*.041);
                            half edge=pow(1-saturate(dot(n,v)),2);
                            col=facet*(.42+.9*veins)+glint*(.13+.47*edge)+ref*(.18+.46*edge)*half3(1,.47,.88);
                            col+=smoothstep(.66,.91,veins)*ref*glint*.49;
                            col+=half3(1,.64,.45)*(.47*pow(w,6)+1.7*pow(w,26));
                        }
                        else if(i.color.a>.7)
                        {
                            float swell=sin(i.world.x*.044+_Time.y+sin(i.world.z*.073))+sin(i.world.z*.34+_Time.y*2);
                            col=col*half3(.76,.36,1.33)+half3(.1,.024,.17);
                            col+=half3(1,.41,.16)*(.86+.35*swell)*pow(w,13);
                            col+=half3(.15,.087,.27)*smoothstep(.35,.85,ripple(i.world.xz*.009+swell*.025));
                        }
                    }
                }
                if(i.color.a<.1 && (abs(_Route-21)<.5 || abs(_Route-23)<.5 || abs(_Route-25)<.5))
                {
                    half edge=1-saturate(dot(v,n));
                    half sky=saturate(n.y*.62+.42);
                    half3 fill=abs(_Route-25)<.5 ? half3(1,.36,.105) : half3(.14,.43,1);
                    col*=.58+.57*sky;
                    col+=fill*(.052+.21*edge*edge)*(.96-.48*sky);
                }
                if(i.color.a>.5 && i.color.a<.7 && (abs(_Route-4)<.5 || abs(_Route-17)<.5 || abs(_Route-18)<.5 || abs(_Route-24)<.5))
                {
                    half lit=saturate(dot(n,half3(-.51,.55,.65)));
                    half edge=1-saturate(dot(n,v));
                    half snow=1-step(.5,abs(_Route-18));
                    half mist=exp2(-.009*abs(i.world.y+22));
                    half3 bounce=lerp(half3(.023,.27,.24),half3(.26,.63,.96),snow);
                    col=col*(.74+.48*lit)+bounce*(.07+.23*edge)*mist;
                    col+=half3(.93,.86,.69)*edge*edge*lit*.24;
                }
                // 峡谷では手前の岩の陰影を残し、対岸の稜線から青い霞に溶かす。
                float haze=_Route>3.5 ? smoothstep(295,2160,d) : smoothstep(150,2010,d);
                half3 sky=Horizon(_Route);
                half3 atmosphere=lerp(_Route<3.5?half3(.17,.12,.42):half3(.22,.52,.72),sky,haze);
                if(_Route<3.5 || abs(_Route-19)<.5)
                {
                    half mist=saturate(.77+v.y*.92);
                    atmosphere=lerp(half3(.032,.024,.116),sky,mist);
                    haze=lerp(.42*haze,haze,smoothstep(940,1970,d))+.085*smoothstep(65,495,d);
                }
                else if(_Route>20.5) atmosphere=sky;
                if(abs(_Route-6)<.5 || abs(_Route-14)<.5 || abs(_Route-16)<.5)
                    atmosphere=lerp(half3(.092,.332,.534),half3(.42,.698,.857),haze);
                if(abs(_Route-18)<.5) atmosphere=half3(.325,.607,.847);
                if(i.color.a>.5 && i.color.a<.7)
                {
                    // 遠くの稜線を単色にせず、高度の異なる層として残す。
                    half high=smoothstep(29,664,i.world.y);
                    atmosphere*=.97-.24*high;
                    haze*=.87;
                    if(abs(_Route-6)<.5 || abs(_Route-14)<.5 || abs(_Route-16)<.5)
                        haze*=.76;
                }
                return half4(lerp(col,atmosphere,saturate(haze)),1);
            }
            ENDHLSL
        }
    }
}
