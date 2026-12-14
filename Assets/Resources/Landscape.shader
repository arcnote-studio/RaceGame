Shader "RaceGame/Landscape"
{
    Properties
    {
        _Route ("Route", Float) = 3
        _Gneiss ("Mountain rock", 2D) = "white" {}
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
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);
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
                float2 grid=uv/float2(6.7,7.8);
                float2 pane=abs(frac(grid)-.5);
                float2 edge=clamp(fwidth(grid)*.55,.018,.31);
                float2 frame=smoothstep(float2(.39,.26)-edge,float2(.39,.26)+edge,pane);
                float seed=variation(floor(grid)+floor(albedo.rg*252));
                float section=variation(floor(grid*float2(.28,.5))+floor(albedo.gb*53));
                half3 neon=lerp(half3(.086,.47,.89),half3(1,.49,.23),step(.76,section));
                half bright=smoothstep(.71,.97,section*.55+seed*.57);
                half3 panel=albedo*(.41+.64*section);
                half3 refl=reflect(-v,n);
                float shine=saturate(dot(refl,normalize(float3(.39,.123,.91))));
                panel+=half3(.94,.34,.22)*pow(shine,12.0)*.44;
                panel+=half3(.23,.25,.44)*pow(1-saturate(dot(v,n)),3)*.54;
                half band=smoothstep(.27,.96,saturate(w.y*.0016+.24));
                half lit=(1-frame.x)*(1-frame.y);
                if(abs(_Route-19)<.5)
                {
                    half3 bulbs=lerp(half3(.08,.71,1),half3(1,.42,.077),step(.51,section));
                    bulbs=lerp(bulbs,half3(1,.056,.27),step(.82,section));
                    return panel*.41+bulbs*(.028+lit*smoothstep(.41,.95,section*.34+seed*.71))*(1-.8*smoothstep(530,1550,d));
                }
                half3 wall=panel*(.52+band*.52+lit*.38)+neon*lit*bright*.61;
                return lerp(wall,panel+neon*.021,smoothstep(480,1350,d));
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
                half3 light=half3(.32,.51,.74)*(.78+.33*n.y)+half3(1.53,1.35,1.01)*sun;
                if(abs(_Route-18)<.5)
                {
                    half shelf=.34*abs(n.y)+.29*veins+.13*fault+.27*detail;
                    half ice=smoothstep(.17,.45,shelf+w.y*.00069+.14*saturate(1-w.y*.013));
                    half3 frost=half3(.79,.943,1)*(.88+detail*.51);
                    half3 rock=cliff*half3(.91,1.69,2.42)+half3(.04,.08,.14);
                    return lerp(rock,frost,ice)*(.61*light+half3(.21,.285,.385));
                }
                if(abs(_Route-22)<.5)
                    return cliff*half3(.59,.29,.32)*light + half3(1,.115,.004)*smoothstep(.73,.99,veins)*saturate(1.3-abs(n.y));
                if(abs(_Route-13)<.5)
                    return (.19+cliff)*(1+.14*sin(35*p.y+detail*2))*half3(1.58,.66,.33)*light;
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
            half3 river(float3 w,half3 v)
            {
                float t=_Time.y;
                float2 drift=float2(.31*t,-.175*t);
                float swell=ripple(w.xz*.046+drift);
                float wave=ripple(w.xz*float2(.12,.26)-drift+swell*.78);
                half fresnel=pow(1-saturate(v.y),3);
                bool bay=_Route<3.5;
                half3 deep=bay ? half3(.012,.023,.084) : half3(.005,.164,.225);
                float reflection=ripple(w.xz*.007+(.045*wave+.089*swell));
                if(abs(_Route-19)<.5)
                {
                    float strand=ripple(w.xz*.017+wave*.085);
                    half3 glow=lerp(half3(.012,.43,.77),half3(.92,.031,.12),smoothstep(.34,.54,reflection));
                    return half3(.007,.012,.056)+glow*(.043+smoothstep(.47,.83,strand)*wave*wave*.87)+Horizon(_Route)*fresnel*.44;
                }
                if(abs(_Route-22)<.5)
                {
                    float hot=abs(ripple(w.xz*.016+.12*swell+.006*t)-.53);
                    half3 slag=half3(.19,.025,.013)*(.33+reflection+swell*.43);
                    float fissure=1-smoothstep(.008,.035,abs(swell-.48));
                    return slag+half3(1.31,.12+.37*wave,.008)*(1-smoothstep(.013,.109,hot)+.32*fissure*wave);
                }
                if(abs(_Route-18)<.5) return half3(.65,.85,1)*(.76+.27*reflection);
                if(abs(_Route-13)<.5) return lerp(half3(.34,.56,.71),half3(1,.88,.73),smoothstep(.23,.45,reflection));
                if(abs(_Route-20)<.5) return half3(.13,.104,.15)*(.67+.42*reflection);
                if(_Route>15.5) return half3(.036,.17,.236)*(.54+.61*wave)+Horizon(_Route)*fresnel*.48;
                if(_Route>5.5)
                {
                    float reef=ripple(w.xz*.00191+.12*reflection);
                    half3 lagoon=lerp(half3(.003,.108,.28),half3(.009,.689,.637),smoothstep(.14,.9,reef));
                    float shine=dot(v,normalize(float3(.53,.52,-.67)));
                    float glitter=smoothstep(.64,.93,wave*.52+swell*.48);
                    float foam=smoothstep(.742,.91,swell*.37+wave*.3+reflection*.33);
                    half3 sea=lagoon*(.7+.28*wave+.19*swell)+half3(.58,.93,1)*foam;
                    sea+=half3(1,.91,.73)*glitter*(.21+3.5*pow(saturate(shine),12));
                    return lerp(sea,Horizon(_Route),fresnel*.54);
                }
                half3 sheen=bay ? lerp(half3(.028,.117,.345),half3(.64,.105,.187),smoothstep(.35,.85,reflection))
                    : half3(.019,.56,.418);
                half3 color=lerp(deep,sheen,(swell*.21+wave*.12+.22*reflection)*(.72+.28*reflection));
                color=lerp(color,Horizon(_Route),fresnel*.42);
                half glint=smoothstep(.79,.987,wave*.54+swell*.46);
                return color+glint*half3(.48,.77,.87)*.62;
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
                if(i.color.a<.1) col=albedo*(.41+.64*saturate(n.y*.65+n.z*.29+n.x*.33));
                else if(i.color.a<.3) col=glass(i.uv,i.world,albedo,n,v,d);
                else if(i.color.a<.5) col=albedo*1.49;
                else if(i.color.a<.7) col=stone(i.world,n);
                else if(i.color.a<.9) col=river(i.world,v);
                else col=albedo*(.71+.82*saturate(dot(n,half3(-.53,.52,.67))));
                // 峡谷では手前の岩の陰影を残し、対岸の稜線から青い霞に溶かす。
                float haze=_Route>3.5 ? smoothstep(295,2160,d) : smoothstep(150,2010,d);
                half3 sky=Horizon(_Route);
                half3 atmosphere=lerp(_Route<3.5?half3(.17,.12,.42):half3(.22,.52,.72),sky,haze);
                if(abs(_Route-19)<.5 || _Route>20.5) atmosphere=sky;
                return half4(lerp(col,atmosphere,haze),1);
            }
            ENDHLSL
        }
    }
}
