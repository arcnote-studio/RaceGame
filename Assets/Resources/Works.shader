Shader "RaceGame/Works"
{
    Properties { _Route ("Route",Float) = 9 }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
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
                float4 _CityShadows[8];
            CBUFFER_END
            struct Vertex { float4 p:POSITION; float3 n:NORMAL; half4 c:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float3 w:TEXCOORD0;
                half3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half4 c:COLOR;
            };
            Varyings vert(Vertex v)
            {
                Varyings o;
                o.w=TransformObjectToWorld(v.p.xyz);
                o.pos=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(v.n);
                o.c=v.c;
                o.uv=v.uv;
                return o;
            }
            float hash(float2 q)
            {
                float3 a=frac(q.xyx*float3(.1031,.11369,.13787));
                a+=dot(a,a.yzx+31.43);
                return frac((a.x+a.y)*a.z);
            }
            // 通りに沿った座標を使う。遠くの短い白線や横断帯は画素幅に合わせて消す。
            half3 boulevard(float2 p, half shade, float d)
            {
                float x=abs(p.x), s=p.y;
                float2 aa=min(fwidth(p)*.6,3)+.035;
                half detail=1-smoothstep(85,345,d);
                float side=smoothstep(53.7,54.3,x);
                float pad=abs(frac(s/424+.08)-.5)*424;
                half junction=smoothstep(26,27,pad);
                half3 asphalt=lerp(half3(.093,.134,.181),half3(.156,.095,.074),side*detail);
                // 天窓から斜めに差し込む日差し。側道と橋桁の下は冷たい色に落とす。
                float az=s+p.x*.54;
                half sun=smoothstep(.28,.36,abs(frac(az/222.)-.5))*(1-smoothstep(48,72,x));
                float lane=abs(frac(x/7.7+.5)-.5)*7.7;
                float dash=abs(frac(s/19.)-.5);
                half paint=(1-smoothstep(.18-aa.x,.26+aa.x,lane))*(1-smoothstep(.204-aa.y/19,.23+aa.y/19,dash));
                half shoulder=1-smoothstep(.26-aa.x,.32+aa.x,min(abs(x-54),abs(x-70)));
                half curb=1-smoothstep(.16-aa.x,.24+aa.x,abs(x-.55));
                half zebra=(1-smoothstep(2-aa.y,2.3+aa.y,abs(pad-21)))*(1-smoothstep(.25-aa.x*.2,.31+aa.x*.2,abs(frac(p.x*.24)-.5)));
                half3 tint=lerp(half3(.55,.69,.84),half3(1.45,1.20,.91),sun);
                asphalt+=.018*detail*hash(floor(p*2.1));
                asphalt*=1-.22*smoothstep(61,72,x);
                asphalt+=detail*half3(.87,.94,1)*(junction*(paint*.32+shoulder*.48)+zebra*.523);
                asphalt+=detail*half3(.86,.42,.033)*curb*junction;
                return asphalt*tint*shade+half3(.013,.025,.042);
            }
            half4 frag(Varyings i):SV_Target
            {
                bool city=_Route<9.5;
                float3 v=_WorldSpaceCameraPos-i.w;
                float d=length(v);
                v/=max(d,.01);
                half3 n=faceforward(i.n,-v,i.n);
                half rim=1-saturate(dot(n,v));
                half sun=saturate(dot(n,half3(-.38,.75,.54)));
                half3 rgb=i.c.rgb*(.44+.51*sun+.1*n.y);
                half tag=i.c.a;
                float2 q=float2(dot(i.w.xz,normalize(float2(-n.z,n.x+.0001))),i.w.y);
                // 陰側には空の青を残し、張り出しと窓面を分ける。
                if(city && tag<.09)
                {
                    rgb=i.c.rgb*(half3(.26,.356,.5)+sun*half3(.82,.72,.61)+.13*n.y);
                    rgb*=.82+.18*smoothstep(-.17,.41,n.y);
                    rgb+=half3(.055,.072,.114)*rim*rim;
                }
                if(city && tag>.9)
                {
                    // 歩道の平板、目地、店舗寄りの影。交差点もタイルの大きさを固定。
                    float2 slab=i.w.xz/4.9;
                    half2 aa=min(fwidth(slab),.5);
                    half2 gap=smoothstep(.475-aa*.42,.5+aa*.5,abs(frac(slab)-.5));
                    half shade=.7+.22*hash(floor(slab))-.29*max(gap.x,gap.y);
                    shade*=1-.54*smoothstep(.12,.39,i.uv.x);
                    rgb=half3(.206,.262,.328)*lerp(shade,.65,smoothstep(52,208,d));
                }
                else if(city && tag>.69)
                {
                    rgb=boulevard(i.uv,i.c.r,d);
                    if(d<165)
                    {
                        half shade=0;
                        [unroll] for(int k=0;k<8;k++)
                        {
                            float4 s=_CityShadows[k];
                            float2 delta=i.w.xz-s.xy;
                            shade=max(shade,s.w*saturate(1-dot(delta,delta)*s.z));
                        }
                        rgb*=1-shade*(1-smoothstep(114,165,d));
                    }
                }
                else if(city && tag>.5)
                {
                    // 高架車両の白い車体と扉の間に窓を抜く。
                    float2 pane=abs(frac(i.uv*float2(7,1))-.5)*2;
                    half glass=(1-smoothstep(.71,.84,pane.x))*(1-smoothstep(.39,.5,pane.y));
                    rgb=lerp(half3(.76,.84,.89),half3(.013,.106,.158),glass);
                }
                else if(tag>.09 && tag<.3)
                {
                    // 反射する窓の列。遠方で窓枠の密度を落とし、走行時のちらつきを抑える。
                    float3 ray=reflect(-v,n);
                    float2 pane=q/float2(5.3,6.1);
                    float tint=hash(floor(pane));
                    float2 edge=abs(frac(pane)-.5)*2;
                    float2 aa=min(.6,fwidth(pane));
                    float2 seam=smoothstep(float2(.91,.82)-aa,1+aa,edge);
                    float visible=1-smoothstep(.19,.83,max(aa.x,aa.y));
                    half sky=saturate(.43+1.1*ray.y+.25*ray.x);
                    half glint=pow(saturate(dot(ray,float3(-.41,.43,.804))),93);
                    // 反対側のスカイラインと、各階でわずかに角度が違うガラスの反射。
                    float azimuth=(ray.x+ray.z*.61)*6+q.x*.013;
                    float skyline=.03+.39*hash(float2(floor(azimuth),7.0));
                    float reflection=smoothstep(skyline-.04,skyline+.012,ray.y);
                    float band=hash(float2(15.0,floor(pane.y)));
                    rgb=i.c.rgb*i.c.rgb*(.29+.49*sky+.12*tint*visible+.17*band);
                    rgb+=half3(.075,.176,.29)*rim*rim;
                    rgb+=half3(.28,.37,.424)*reflection*(.42+.58*sky)+half3(1,.87,.58)*glint;
                    rgb=lerp(rgb,half3(.015,.047,.085),visible*max(seam.x,seam.y)*.85);
                    rgb+=half3(.65,.41,.16)*step(.98,tint)*visible;
                    if(city)
                    {
                        half low=1-smoothstep(17,38,i.w.y);
                        half shop=step(.74,tint)*low*visible;
                        rgb*=.64+.36*smoothstep(12,165,i.w.y);
                        half trim=1-smoothstep(.32,.47,abs(frac(pane.x*3)-.5));
                        half lighting=.24+.66*smoothstep(.05,.72,frac(pane.y))+.10*trim;
                        rgb+=half3(.87,.41,.104)*shop*lighting*(1-max(seam.x,seam.y));
                    }
                    else rgb*=.45+.55*smoothstep(65,255,i.w.y);
                }
                else if(tag>.3 && tag<.5) rgb=i.c.rgb*1.52;
                else if(tag>.5 && tag<.69)
                {
                    rgb=i.c.rgb*i.c.rgb*(half3(.27,.39,.62)+sun*.81+.12*n.y);
                    float2 e=abs(frac(q*float2(.089,.074))-.5);
                    half rivet=smoothstep(.42,.48,min(e.x,e.y));
                    rgb*=.94+.24*hash(floor(q*.075))-.4*smoothstep(.473,.49,max(e.x,e.y))+rivet*.62;
                    rgb+=half3(.033,.065,.126)*rim*rim;
                }
                else if(tag>.69 && tag<.9)
                {
                    float2 l=i.w.xz*.095;
                    float t=_Time.y*1.7;
                    float fire=.45+.22*sin(l.x*1.7+sin(l.y*2.2+t)+t)+.24*sin(l.y+.8*sin(l.x*4+t)+l.x-t);
                    fire+=.084*sin(4.5*l.y-2.7*t+2*sin(7*l.x+t));
                    rgb=lerp(half3(.36,.016,.004),half3(1.65,.59,.047),smoothstep(.21,.78,fire));
                    rgb+=half3(.6,.64,.36)*smoothstep(.77,.96,fire);
                }
                else if(tag>.9)
                {
                    float stripe=frac((q.x+q.y)*.077);
                    rgb=lerp(half3(.016,.022,.035),i.c.rgb*i.c.rgb,smoothstep(.44,.5,stripe));
                }
                if(!city && (tag<.3 || tag>.5))
                {
                    half heat=pow(saturate(1-i.uv.y),4);
                    rgb+=half3(.097,.016,.002)*(.10+heat+.5*max(-n.y,0));
                }
                float haze=city ? smoothstep(108,1090,d)*.95:smoothstep(79,870,d)*.94;
                half3 fog=Horizon(_Route);
                if(!city)
                {
                    fog+=half3(.29,.045,.008)*saturate(v.y*3.1+.16);
                    fog+=half3(.05,.085,.16)*saturate(-v.y*3);
                }
                return half4(lerp(rgb,fog,haze),1);
            }
            ENDHLSL
        }
    }
}
