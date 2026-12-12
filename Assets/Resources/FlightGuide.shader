Shader "RaceGame/FlightGuide"
{
    SubShader
    {
        Tags { "Queue"="Transparent-40" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half2 style:TEXCOORD1; };
            V vert(float4 p:POSITION, float2 uv:TEXCOORD0, float2 style:TEXCOORD1)
            {
                V o;
                o.pos = TransformObjectToHClip(p.xyz);
                o.uv = uv;
                o.style = style;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float across = abs(i.uv.x);
                float guide = i.style.y;
                float beat = lerp(i.uv.y / 105, i.uv.y / 69 - _Time.y * 1.35, guide);
                float pulse = 1 - smoothstep(.064,.16,abs(frac(beat+.5)-.5));
                pulse *= 1 - smoothstep(.16,.48,fwidth(beat));
                float aa = clamp(fwidth(i.uv.x)*.54,.045,.39);
                float core = 1-smoothstep(.38-aa,.38+aa,across);
                float edge = 1-smoothstep(.76-aa,.76+aa,across);
                half3 rim = half3(.005,.066,.165);
                half3 ice = lerp(half3(.025,.66,.98),half3(.01,.9,1),guide);
                half3 light = lerp(ice,half3(.88,1,1),pulse);
                half3 rgb = lerp(rim,light,core);
                float a = (.78*edge+.22*core)*lerp(.86,.98,guide);
                return half4(rgb,a*i.style.x);
            }
            ENDHLSL
        }
    }
}
