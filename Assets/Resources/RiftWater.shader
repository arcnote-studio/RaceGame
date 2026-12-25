Shader "RaceGame/RiftWater"
{
    Properties
    {
        _Grain ("Flow detail", 2D) = "white" {}
        _Size ("Width, fall, entrance", Vector) = (50,200,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
                float4 _Size;
            CBUFFER_END
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float2 uv:TEXCOORD0;
                float2 distance:TEXCOORD1;
            };
            Varyings vert(float4 pos:POSITION,float2 uv:TEXCOORD0,float3 normal:NORMAL)
            {
                Varyings o;
                float3 w=TransformObjectToWorld(pos.xyz);
                float3 eye=_WorldSpaceCameraPos-w;
                o.clip=TransformWorldToHClip(w);
                o.uv=uv;
                o.distance=float2(dot(eye,normal),length(eye));
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float t=_Time.y;
                float y=saturate(i.uv.y), x=i.uv.x;
                float2 p=float2(x,y)*_Size.xy;
                float drift=.51*sin(p.y*.072+t*2.3)+.87*sin(p.y*.019+t*.83+p.x*.13);
                // 異なる幅の流れをずらして落とす。水煙は河面で広がってゆっくり立ち上る。
                half broad=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,float2(p.x*.027,p.y*.0026+t*.174)).r;
                half thread=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,float2((p.x+drift)*.095,p.y*.007+t*.576)).g;
                half foam=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,float2(p.x*.011+t*.02,p.y*.015-t*.21)).g;
                half mist=1-smoothstep(.035,.36,y+foam*.22);
                // 落ちる筋と、岩に当たり水面へ広がる白い泡を分離する。
                half streak=smoothstep(.18,.5,thread*.7+broad*.3);
                half froth=mist*smoothstep(.09,.37,foam+.25*thread);
                half flow=saturate(.042+1.39*broad+.84*thread+.24*foam+.57*mist+.34*streak);
                half3 color=lerp(half3(.026,.285,.38),half3(.86,.98,1),flow);
                color=lerp(color,half3(.92,1,1),saturate(.85*froth+.26*streak));
                half edge=1-smoothstep(.77,1.03,abs(x)+.135*(.37-broad-thread));
                half alpha=edge*saturate(.66+.61*flow+.24*mist);
                // 飛び込む直前に水越しの坑口が見える。カメラが幕を横切る間も視界を保つ。
                alpha*=lerp(1,smoothstep(4,115,i.distance.x),_Size.z);
                half haze=smoothstep(295,2160,i.distance.y);
                return half4(lerp(color,half3(.51,.78,.91),haze),alpha);
            }
            ENDHLSL
        }
    }
}
