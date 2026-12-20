Shader "RaceGame/LaunchShield"
{
    Properties
    {
        _Life ("Rocket life or manual guard",Range(-1,1)) = 1
        _Strike ("Contact direction and age",Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Strike;
                float _Life;
            CBUFFER_END

            struct V
            {
                float4 pos:SV_POSITION;
                float3 local:TEXCOORD0;
                float3 ray:TEXCOORD1;
                float2 cell:TEXCOORD2;
            };
            V vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                float3 scaled=p*lerp(.985,1,smoothstep(0,.08,1-_Life));
                o.pos=TransformObjectToHClip(scaled);
                o.local=p;
                o.ray=TransformWorldToObject(GetCameraPositionWS())-scaled;
                o.cell=uv;
                return o;
            }

            half4 frag(V i):SV_Target
            {
                float3 n=normalize(i.local);
                float facing=saturate(dot(n,normalize(i.ray)));
                float rim=1-facing;
                // 六角形の端は細く発光。正面は透明に、球の縁では青を深くする。
                float width=clamp(fwidth(i.cell.x),.028,.32);
                float seam=1-smoothstep(.016,.047+width,i.cell.x);
                float bevel=1-smoothstep(0,.26,i.cell.x);
                float halo=rim*rim;
                float edge=1-smoothstep(.07,.23,facing);
                float facet=i.cell.y*.047;
                float3 rgb=lerp(float3(.018,.17,.71),float3(.014,.64,1),saturate(.44*bevel+rim+facet));
                rgb=lerp(rgb,float3(.35,.97,1),saturate(seam*.69+edge));
                float alpha=.021+facet+.029*bevel+.36*halo+edge*.48;
                alpha+=seam*(.11+.46*rim);
                // 発進時と再出撃時は機首から尾翼へ光の帯を流す。
                if(_Life>=0)
                {
                    float phase=abs(frac(n.z*1.42+3.2*(1-_Life))-.5);
                    alpha+=.16*(1-smoothstep(.012,.08,phase))+.14*smoothstep(.88,1,_Life);
                }
                if(_Strike.w<1)
                {
                    float age=_Strike.w;
                    float dist=length(n-_Strike.xyz);
                    float wave=1-smoothstep(.018,.21,abs(dist-age*2.15));
                    float blink=(1-smoothstep(.015,.24,age))+.54*(1-smoothstep(.02,.18,abs(age-.42)));
                    float charge=(1-age)*wave;
                    float spark=blink*(.28+.72*saturate(1-dist))+.85*charge;
                    rgb=lerp(rgb,float3(.74,1,1),saturate(spark+.57*blink*seam));
                    alpha+=blink*(.042+.20*seam+.12*halo)+charge*(.14+.59*seam);
                }
                float fade=_Life<0 ? 1 : smoothstep(0,.095,_Life);
                return half4(rgb,saturate(alpha)*fade);
            }
            ENDHLSL
        }
    }
}
