Shader "RaceGame/DuneStone"
{
    Properties {
        _Rock ("Stratified sandstone",2D)="gray" {}
        _FlightVista ("Desert light",2D)="black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RouteLight.hlsl"
            TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
            struct Varyings { float4 p:SV_POSITION; float3 w:TEXCOORD0; half3 n:TEXCOORD1; half4 c:COLOR; };
            Varyings vert(float4 p:POSITION,float3 n:NORMAL,half4 c:COLOR)
            {
                Varyings o;
                o.p=TransformObjectToHClip(p.xyz);
                o.w=TransformObjectToWorld(p.xyz);
                o.n=TransformObjectToWorldNormal(n);
                o.c=c;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 w=i.w;
                float3 delta=w-_WorldSpaceCameraPos;
                float d=length(delta);
                float3 ray=delta/max(.001,d);
                half3 n=normalize(i.n);
                half3 sun=half3(-.676,.328,.659);
                half3 rgb;
                if(i.c.a<.12)
                {
                    // 風紋の稜線。急な斜面の色と光の当たる砂を分け、遠方の細かい模様は消す。
                    float2 p=w.xz;
                    float s=sin(p.x*.047+p.y*.025)+.83*sin(p.y*.083-p.x*.037);
                    float wave=p.x*.54+p.y*1.18+2.1*s;
                    half detail=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p*.019).g;
                    half ridges=.56*sin(wave)+.31*sin(wave*2-.4)+.13*sin(wave*3+.8);
                    half diffuse=smoothstep(-.29,.88,dot(sun,n)+.1*s);
                    half3 sand=lerp(half3(.214,.04,.024),half3(1.22,.448,.078),diffuse);
                    sand*=1+.065*s+.13*(detail-.26)+.11*ridges*(1-smoothstep(15,165,d));
                    half lee=smoothstep(-.6,.7,sin(p.x*.023+p.y*.034+.67*s));
                    sand*=lerp(half3(.69,.54,.58),half3(1.04,1,.89),lee);
                    sand*=lerp(half3(.34,.32,.48),half3(1,1,1),i.c.r);
                    sand+=half3(.14,.077,.024)*diffuse*max(0,ridges)*(1-smoothstep(33,160,d));
                    rgb=lerp(sand,half3(.15,.23,.046)+.09*saturate(detail*2),i.c.g*.87);
                }
                else if(i.c.a<.65)
                {
                    if(dot(n,ray)>0) n=-n;
                    // ワールド座標で地層を連続させる。岩の向きが変わっても縦方向は共通。
                    float layer=w.y+.9*sin(.09*w.x+.03*w.z)+2*sin(.024*w.z-.013*w.x);
                    float3 p=float3(w.x,layer,w.z)*.012;
                    half3 a=abs(n); a*=a; a*=a; a/=max(.01,a.x+a.y+a.z);
                    half3 rock=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.zy).rgb*a.x
                               +SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xy).rgb*a.z
                               +SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz).rgb*a.y;
                    half3 occluded=rock*half3(.27,.43,.71)+half3(.03,.015,.024);
                    half light=saturate(dot(n,sun)*1.25+.15);
                    rgb=lerp(occluded,rock*half3(1.41,1.26,.92),light);
                    rgb*=i.c.r*(.94+.12*sin(layer*.25)+.061*sin(layer*.88));
                    rgb+=half3(.124,.055,.028)*saturate(n.y)*i.c.r;
                }
                else
                {
                    float2 uv=w.xz*.028;
                    half m=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,uv+_Time.y*float2(.01,.017)).r-.49;
                    float3 surface=normalize(float3(m*.11,1,.037*sin(uv.x*7+uv.y*13+_Time.y)));
                    float3 reflection=reflect(ray,surface);
                    half shine=pow(saturate(1+ray.y),3);
                    rgb=lerp(half3(.006,.36,.39)+m*.32,DesertSky(reflection),shine*.79);
                    rgb+=half3(1,.81,.53)*pow(saturate(dot(reflection,sun)),260)*2;
                }
                half haze=1-exp2(-.00076*d);
                rgb=lerp(rgb,half3(.86,.386,.206),haze*.59);
                if(d>980) rgb=lerp(rgb,DesertSky(ray),smoothstep(980,2060,d));
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
