Shader "RaceGame/Spark"
{
    SubShader
    {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 p:SV_POSITION; half4 color:COLOR; half2 uv:TEXCOORD0; };
            V vert(float4 p:POSITION, half4 color:COLOR, float2 uv:TEXCOORD0)
            {
                V o;
                o.p=TransformObjectToHClip(p.xyz);
                o.color=color;
                o.uv=uv;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half d=abs(i.uv.x);
                half core=1-smoothstep(.04h,.28h,d);
                half halo=1-smoothstep(.17h,1.0h,d);
                half alpha=halo*i.color.a;
                half3 glow=lerp(i.color.rgb,half3(1,.99,.89),core*.88h)*(1.13h+core*.32h);
                return half4(lerp(glow,i.color.rgb,i.uv.y)*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
