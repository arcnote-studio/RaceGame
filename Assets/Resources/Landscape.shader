Shader "RaceGame/Landscape"
{
    Properties { _Route ("Route", Float) = 3 }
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
                half3 wall=panel*(.52+band*.52+lit*.38)+neon*lit*bright*.61;
                return lerp(wall,panel+neon*.021,smoothstep(480,1350,d));
            }
            half3 stone(float3 w,half3 albedo,half3 n)
            {
                float2 slope=w.xz*.027;
                float layer=w.y*.206+1.4*sin(slope.x+.33*slope.y)+1.92*sin(slope.y);
                half strata=.91+.083*sin(layer)+.054*sin(layer*2.63);
                half3 col=albedo*strata;
                half ledges=smoothstep(.33,.79,abs(n.y)+.19*sin(layer*.25))*(1-smoothstep(316,550,w.y));
                col*=lerp(half3(1.12,.92,.83),half3(.55,1.21,.82),ledges);
                half snow=smoothstep(581,757,w.y+43*sin(slope.x)+45*sin(slope.y)+abs(n.y)*99);
                col=lerp(col,half3(.86,.94,1),snow);
                half lit=saturate(dot(n,normalize(half3(-.53,.52,.67))));
                half3 skylight=half3(.32,.51,.71)*(.76+.44*n.y);
                col*=skylight+half3(1.19,1.04,.74)*lit;
                col*=.76+.24*smoothstep(-85,182,w.y);
                return col;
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
                half3 sheen=bay ? lerp(half3(.028,.117,.345),half3(.64,.105,.187),smoothstep(.35,.85,reflection))
                    : half3(.019,.56,.418);
                half3 color=lerp(deep,sheen,(swell*.21+wave*.12+.22*reflection)*(.72+.28*reflection));
                color=lerp(color,Horizon(_Route),fresnel*.42);
                half glint=smoothstep(.79,.987,wave*.54+swell*.46);
                return color+glint*half3(.48,.77,.87)*.62;
            }
            half3 falls(float2 uv, float y)
            {
                float stream=uv.y+_Time.y*85;
                half flow=.37+.13*sin(uv.x*1.62+stream*.037)+.23*sin(uv.x*.32+sin(stream*.13))
                          +.18*sin(stream*.42+uv.x*.53);
                return lerp(half3(.065,.42,.64),half3(.94,1,1),saturate(flow+1-smoothstep(-85,-6,y)));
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
                else if(i.color.a<.7) col=stone(i.world,albedo,n);
                else if(i.color.a<.9) col=river(i.world,v);
                else col=falls(i.uv,i.world.y);
                float haze=smoothstep(150,2010,d);
                half3 sky=Horizon(_Route);
                half3 atmosphere=lerp(_Route<3.5?half3(.17,.12,.42):half3(.22,.52,.72),sky,haze);
                return half4(lerp(col,atmosphere,haze),1);
            }
            ENDHLSL
        }
    }
}
