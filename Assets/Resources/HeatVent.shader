Shader "RaceGame/HeatVent"
{
    Properties
    {
        _Gap ("Gap height",Float) = 0
        _HalfGap ("Clear half height",Float) = 32
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Gap, _HalfGap;
            CBUFFER_END
            struct Input { float4 p:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float d:TEXCOORD1; };
            Varyings vert(Input v)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(v.p.xyz);
                o.uv=(v.uv-.5)*float2(234,196);
                o.d=o.pos.w;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float y=i.uv.y-_Gap;
                float edge=abs(y)-_HalfGap;
                float t=_Time.y;
                float x=i.uv.x+.78*sin(y*.29+2*t);
                float plume=.5+.24*cos(x*.4833)+.13*sin(.97*x+1.2*sin(.19*abs(y)+5*t))+.12*sin(.5*abs(y)+x+12*t);
                half3 rgb=lerp(half3(.98,.022,.006),half3(1.5,.62,.062),plume);
                half opacity=(.36+.57*plume)*smoothstep(1,7,edge);
                float border=(1-smoothstep(.83,2.3,abs(edge)));
                float beacon=(1-smoothstep(0,9,abs(edge)))*smoothstep(65,99,abs(x));
                float tip=max(border,beacon);
                rgb=lerp(rgb,half3(.08,1,1),tip);
                opacity=max(opacity,tip);
                return half4(rgb,opacity*smoothstep(3,29,i.d)*(1-smoothstep(450,790,i.d)));
            }
            ENDHLSL
        }
    }
}
