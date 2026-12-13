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
                if(tag>.09 && tag<.3)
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
                    rgb*=.45+.55*smoothstep(65,255,i.w.y);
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
                float haze=city ? smoothstep(130,1390,d)*.95:smoothstep(79,870,d)*.94;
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
