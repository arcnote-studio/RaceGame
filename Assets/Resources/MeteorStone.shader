Shader "RaceGame/MeteorStone"
{
    Properties { _MainTex ("Stone",2D)="white" {} _Hot ("In flight path",Float)=0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Hot;
            CBUFFER_END
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 pos:TEXCOORD0;
                float3 tex:TEXCOORD1;
                half3 normal:TEXCOORD2;
                half3 weight:TEXCOORD3;
            };
            Varyings vert(float3 p:POSITION, float3 n:NORMAL)
            {
                Varyings o;
                o.pos=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.pos);
                o.normal=TransformObjectToWorldNormal(n);
                o.tex=p*lerp(.008,.026,_Hot)+.5;
                o.weight=n*n;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 ray=_WorldSpaceCameraPos.xyz-i.pos;
                float dist=length(ray);
                half3 n=normalize(i.normal);
                half3 w=i.weight*i.weight;
                w/=max(.001,w.x+w.y+w.z);
                half grain=dot(half3(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.tex.yz).g,
                    SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.tex.zx).g,
                    SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.tex.xy).g),w);
                half edge=1-saturate(dot(ray/max(.001,dist),n));
                half key=dot(n,normalize(float3(.66,.43,.63)));
                half bounce=saturate(dot(n,normalize(float3(-.6,-.12,-.82))));
                half3 light=half3(.035,.041,.10)+half3(1.26,.80,.54)*max(0,key)
                    +half3(.08,.35,.55)*bounce*bounce;
                half3 rgb=light*(.061+1.58*grain);
                rgb+=lerp(half3(.068,.29,.51),half3(.65,.45,.57),saturate(key))*edge*edge*edge;
                // Hard grazing sunlight on fractured facets. Warning red stays exclusive to hot rocks.
                half facet=smoothstep(.17,.61,grain);
                rgb=rgb*(.73+.51*facet)+half3(.21,.35,.73)*bounce*edge*edge*.57;
                if(_Hot>.5)
                {
                    // 低い入射角の赤い縁と発光する割れ目だけを危険色にする。
                    float3 p=i.tex;
                    float field=sin(p.x*17+p.z*9+sin(p.y*14))+cos(p.z*23-p.y*15)+grain*3-.46;
                    float cracks=1-smoothstep(.025,.118+dist*.00021,abs(field));
                    half pulse=.85+.15*sin(_Time.y*7);
                    rgb*=half3(.93,.45,.47);
                    rgb+=half3(1,.067,.012)*(.34+2.12*edge*edge+cracks*pulse);
                    rgb+=half3(1,.39,.053)*cracks*cracks*pulse;
                }
                rgb=lerp(rgb,half3(.015,.013,.049),smoothstep(410,1850,dist)*.88);
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
