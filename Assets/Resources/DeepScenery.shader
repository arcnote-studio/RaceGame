Shader "RaceGame/DeepScenery"
{
    Properties
    {
        _Route ("Route", Float) = 7
        _Stone ("Calcite", 2D) = "white" {}
    }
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
            TEXTURE2D(_Stone);
            SAMPLER(sampler_Stone);
            CBUFFER_START(UnityPerMaterial)
                float _Route;
            CBUFFER_END
            struct Input {float4 p:POSITION; float3 n:NORMAL; half4 color:COLOR;};
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 w:TEXCOORD0;
                half3 n:TEXCOORD1;
                half4 color:COLOR;
            };
            Varyings vert(Input i)
            {
                Varyings o;
                float3 w=TransformObjectToWorld(i.p.xyz);
                float tag=i.color.a;
                if(tag>.96)
                {
                    w.y+=3*sin(_Time.y*1.67+w.z*.045);
                    w.x+=21*sin(_Time.y*.42+w.z*.009);
                    w.z+=12*sin(_Time.y*.73+w.x*.018);
                }
                else if(tag>.74)
                {
                    w.y+=sin(_Time.y*1.09+w.x*.005+w.z*.004)*saturate((tag-.76)*5.5)*19;
                    w.x+=31*sin(_Time.y*.48);w.z+=9*cos(_Time.y*.68);
                }
                else if(tag>.4 && tag<.5) w.x+=1.5*sin(w.y*.17+w.z*.2+_Time.y*1.3);
                o.w=w;
                o.n=TransformObjectToWorldNormal(i.n);
                o.color=i.color;
                o.clip=TransformWorldToHClip(w);
                return o;
            }

            half caustic(float2 uv)
            {
                float t=_Time.y*.62;
                uv+=.44*float2(sin(uv.y*1.37+t),cos(uv.x+t*.8));
                float wave=sin(uv.x*1.8+uv.y+t)+cos(uv.y*2.3-uv.x*.57-t)+.68*cos(uv.y*1.76+uv.x*2.45-t*.71);
                return exp2(-8*abs(wave));
            }

            half3 mineral(float3 w,half3 n)
            {
                float3 p=w/86;
                p.y+=.042*sin(p.x*4.51+p.z*2.74)+.032*sin(p.x*2.84-p.z*5.7);
                half3 weight=n*n;
                weight*=weight;
                weight/=max(.001,dot(weight,half3(1,1,1)));
                half3 stone=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,p.zy).rgb*weight.x
                          + SAMPLE_TEXTURE2D(_Stone,sampler_Stone,p.xz).rgb*weight.y
                          + SAMPLE_TEXTURE2D(_Stone,sampler_Stone,p.xy).rgb*weight.z;
                half fleck=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,p.xz*1.72+p.y*.9).g;
                half flow=.5+.5*sin(34*p.y+4*stone.g+sin(p.x*16)+sin(p.z*9));
                return (.11+stone*1.26)*(.53+fleck*1.21+.17*flow);
            }

            half4 frag(Varyings i):SV_Target
            {
                float3 w=i.w,eye=_WorldSpaceCameraPos.xyz-w;
                float d=length(eye);
                half3 v=eye/max(.001,d);
                half3 n=normalize(i.n);
                if(dot(n,v)<0) n=-n;
                half tag=i.color.a;
                half3 paint=i.color.rgb*i.color.rgb;
                half3 col;
                float2 uv=w.xz*.042;
                half diffuse=saturate(dot(n,normalize(half3(-.49,.8,.33))));
                if(_Route>7.5)
                {
                    if(tag<.1) col=mineral(w,n)*half3(.19,.49,.55)*(.51+.62*diffuse);
                    else if(tag<.35)
                    {
                        half sand=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,w.xz*.009).g;
                        col=half3(.11,.46,.42)*(.54+sand*1.62);
                    }
                    else col=paint*(.47+diffuse*.91);
                    if(tag<.7) col+=half3(.08,.39,.33)*caustic(uv+w.y*.013)*(.4+.6*diffuse);
                    else col+=half3(.08,.36,.53)*pow(1-saturate(dot(n,v)),3)*.62;
                    half3 sea=lerp(half3(.003,.065,.17),half3(.014,.42,.51),smoothstep(-.54,.38,-v.y));
                    half fog=smoothstep(115,tag>.7?891:1280,d);
                    // 斜めに差す日光。水底とサンゴの上で同じ向きの波紋が揺れる。
                    float2 field=w.xz-w.y*float2(-.46,.98);
                    half cloud=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,field*.0024+_Time.y*.002).g;
                    half shaft=smoothstep(.093,.325,cloud);
                    col*=half3(.54,.69,.79)*(.57+.88*shaft);
                    col+=half3(.076,.265,.237)*shaft*caustic(field*.097);
                    half sunbeam=shaft*shaft*pow(saturate(.51-v.y),2);
                    sea=sea*half3(.41,.65,.93)+half3(.031,.19,.18)*shaft;
                    col+=half3(.094,.49,.38)*sunbeam*(.36+.43*diffuse);
                    return half4(lerp(col,sea,fog),1);
                }
                if(tag<.1)
                {
                    half3 rock=mineral(w,n)*paint;
                    half pocket=.5+.5*sin(w.x*.015+w.z*.012+sin(w.y*.015));
                    half drip=caustic(uv+w.y*.006);
                    half shade=saturate(dot(n,normalize(half3(.32,-.81,.46)))*.68+.32);
                    half3 warm=half3(2.19,1.17,.44)*diffuse*(.27+.96*pocket);
                    half3 cold=half3(.14,1.23,1.82)*shade*(1.23-pocket*.92);
                    half3 light=half3(.19,.134,.34)+warm+cold;
                    half shelf=smoothstep(.09,.39,rock.g);
                    half3 edge=half3(.045,.46,.57)*pow(1-saturate(dot(n,v)),3);
                    col=rock*light*(.62+.87*shelf)+edge*(.22+.78*shade);
                    col+=half3(.08,.27,.31)*exp2(-abs(w.y+44)*.019)*(.46+drip)*shade;
                    col+=half3(.065,.39,.46)*drip*(.12+.87*shade)*(1-smoothstep(-15,186,w.y));
                    half wet=pow(saturate(dot(reflect(-v,n),half3(.37,.86,.34))),12);
                    col+=half3(.38,.57,.58)*wet*(.37+.57*drip);
                    half sheen=pow(1-saturate(dot(n,v)),3);
                    col+=half3(.04,.27,.38)*sheen*shade*(.35+.88*drip);
                }
                else if(tag<.4)
                {
                    half c=caustic(uv);
                    half ripple=caustic(uv.yx*2.51);
                    half edge=pow(1-saturate(v.y),3);
                    col=lerp(half3(.003,.145,.205),half3(.015,.48,.57),edge);
                    col+=half3(.23,.61,.73)*(.5*c+.24*ripple);
                }
                else
                {
                    half strata=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,w.xz*.052+w.y*.035).r;
                    col=paint*(.36+diffuse+.91*strata)+half3(.068,.22,.42)*pow(1-dot(n,v),2);
                }
                half3 haze=lerp(half3(.046,.051,.134),half3(.031,.176,.247),.5+.5*sin(w.z*.008));
                return half4(lerp(col,haze,smoothstep(134,885,d)),1);
            }
            ENDHLSL
        }
    }
}
