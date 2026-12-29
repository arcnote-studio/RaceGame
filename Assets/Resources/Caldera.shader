Shader "RaceGame/Caldera"
{
    Properties
    {
        _Crust ("Cooling lava", 2D) = "white" {}
        _Rock ("Cliff", 2D) = "white" {}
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
            TEXTURE2D(_Crust); SAMPLER(sampler_Crust);
            TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
            struct Input { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; float4 info:COLOR; };
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 pos:TEXCOORD1;
                half3 normal:TEXCOORD2;
                half3 axis:TEXCOORD3;
                float2 uv:TEXCOORD4;
                float4 info:TEXCOORD5;
            };
            Varyings vert(Input i)
            {
                Varyings o;
                o.world=TransformObjectToWorld(i.p.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.pos=i.p.xyz;
                o.axis=i.n;
                o.normal=TransformObjectToWorldNormal(i.n);
                o.uv=i.uv;
                o.info=i.info;
                return o;
            }

            half3 heat(float x)
            {
                float v=saturate(x);
                return half3(saturate(v*3.65),v*v*(.19+.65*v),.32*v*v*v*v);
            }

            // 冷えて固まった皮膜はゆっくり動き、隙間に見える融体は別の速さで流れる。
            half3 lake(float2 p,float time,float up)
            {
                float2 q=p*.00335;
                half2 warp=SAMPLE_TEXTURE2D(_Crust,sampler_Crust,q*.41+float2(time*.009,-time*.006)).rg;
                // 大きな対流に沿って冷えた一帯を作り、上空からも流れの方向を見せる。
                float band=.5+.5*sin(q.x*2.3+1.5*sin(q.y*1.63)+q.y*.93+.081*time);
                float2 uv=q+float2(.018,.009)*time+(warp-.31)*.046+float2(.21,.13)*band;
                half3 plate=SAMPLE_TEXTURE2D(_Crust,sampler_Crust,uv).rgb;
                half3 under=SAMPLE_TEXTURE2D(_Crust,sampler_Crust,uv.yx*1.57+float2(.004,-.048)*time).rgb;
                half gap=saturate((plate.r-plate.b)*1.36);
                half3 lava=plate*half3(1.21,1.08,.84)+gap*heat(.34+.54*under.g+.2*plate.g);
                half3 bounce=half3(.15,.009,.004)*warp.r+half3(.075,.044,.074)*(1-up);
                float active=smoothstep(.12,.72,band+.31*warp.r);
                return lava*(.36+.64*active)+bounce*(.27+.61*plate.r)+half3(.011,.006,.013);
            }

            half3 flank(float3 pos,float2 uv,half3 n,float4 info,float t)
            {
                // 岩盤は固定。頂点の谷筋と表面の細かな凹凸で複数の支流に分ける。
                half3 w=n*n;
                w=w*w;
                w/=max(.001,w.x+w.y+w.z);
                float3 p=pos*.0076;
                half3 rock=w.x*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.zy).rgb+
                           w.y*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz).rgb+
                           w.z*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xy).rgb;
                float2 sw=float2(p.x-.73*p.z,p.y+.25*p.z);
                half3 clinker=SAMPLE_TEXTURE2D(_Crust,sampler_Crust,sw*.66).rgb;
                float h=uv.y;
                float bend=.084*sin(11*h+info.z)+.043*sin(26*h+info.z*2);
                float x=frac(uv.x+bend+rock.r*.14+clinker.g*.087)-.5;
                float width=info.r*(.036+.093*h*h+.048*(1-info.g));
                float run=abs(x)-width;
                float branch=abs(x-.148*sin(h*8+info.b)-.07)-.29*width;
                float edge=min(run,branch+.082*(1-h));
                float active=smoothstep(.115,.375,info.r);
                float2 flowUv=float2(uv.x*.79,(h+t*.131)*1.55);
                half3 flow=SAMPLE_TEXTURE2D(_Crust,sampler_Crust,flowUv).rgb;
                float spill=active*(1-smoothstep(-.016,.015,edge+.024*(.4-flow.r)));
                float rim=active*smoothstep(.89,1,h);
                float baseGlow=exp2(-abs(pos.y+64)*.043);
                float reflected=active*exp2(-13*max(0,edge));
                float key=saturate(dot(n,half3(-.54,.59,-.6)));
                half3 stone=rock*(.28+.87*info.g)*(.78+clinker.b);
                half3 c=stone*(half3(.26,.31,.46)+key*half3(.56,.45,.45))+half3(.006,.006,.014);
                c+=half3(.98,.068,.006)*(.08+rock.r*.46+.28*clinker.r)*(baseGlow+rim+reflected*.59);
                float liquid=saturate(spill+rim*clinker.r);
                c+=liquid*(heat(.37+.44*flow.g+.16*flow.r-.19*edge)+flow*half3(.43,.39,.08));
                c+=half3(.8,.055,.002)*clinker.g*active*(.15+rim);
                return c;
            }

            half3 ejecta(float3 p,half3 axis,half3 n,half3 v,float t)
            {
                // 投影は物体空間で固定するので、亀裂は岩と一緒に回転する。
                half3 w=axis*axis;
                w*=w;
                w/=max(.001,w.x+w.y+w.z);
                float3 q=p*.019+.45;
                half3 face=w.x*SAMPLE_TEXTURE2D(_Crust,sampler_Crust,q.zy).rgb+
                           w.y*SAMPLE_TEXTURE2D(_Crust,sampler_Crust,q.xz).rgb+
                           w.z*SAMPLE_TEXTURE2D(_Crust,sampler_Crust,q.xy).rgb;
                half crack=smoothstep(.135,.69,face.r-face.b);
                half rim=1-saturate(dot(n,v));
                half3 rock=face*half3(.85,.78,.69)+half3(.029,.014,.014);
                half3 shine=heat(.67+.26*face.g+.052*sin(t*8));
                return rock+shine*crack+heat(.94)*rim*rim+half3(.3,.025,.002)*saturate(-n.y);
            }

            half4 frag(Varyings i):SV_Target
            {
                float3 toEye=_WorldSpaceCameraPos.xyz-i.world;
                float d=length(toEye);
                half3 v=toEye/max(d,.001);
                half3 n=normalize(i.normal);
                n=dot(n,v)<0?-n:n;
                float t=_Time.y;
                half3 c;
                if(i.info.a<.1) c=lake(i.world.xz,t,abs(v.y));
                else if(i.info.a<.5) c=flank(i.world,i.uv,n,i.info,t);
                else if(i.info.a<.8)
                {
                    half3 melt=lake(i.world.xz*2.8,t*1.8,1);
                    c=lerp(half3(.033,.016,.022),melt+half3(.94,.167,.003),saturate(i.info.r));
                }
                else c=ejecta(i.pos,i.axis,n,v,t);
                float fog=smoothstep(230,2140,d);
                half3 haze=lerp(half3(.16,.039,.058),Horizon(22),.11+.89*fog*fog);
                // 亀裂の周囲を照らす熱と、地表近くで光を拾う火山灰の層。
                float low=exp2(-.006*abs(i.world.y+37));
                if(i.info.a<.8)
                {
                    half ash=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,i.world.xz*.0016+t*float2(.008,.003)).g;
                    half glow=saturate(c.r-c.b-.08);
                    half fire=.72+.28*sin(i.world.x*.074+i.world.z*.096+t*2.3+ash*5);
                    c+=half3(.52,.135,.016)*glow*glow;
                    if(i.info.a>.1) c+=half3(.61,.082,.006)*fire*low*(.19+.49*saturate(-n.y));
                    c+=half3(.34,.053,.012)*(.28+ash)*low*smoothstep(62,465,d);
                    haze+=half3(.13,.078,.084)*saturate(-v.y*2);
                }
                return half4(lerp(c,haze,fog),1);
            }
            ENDHLSL
        }
    }
}
