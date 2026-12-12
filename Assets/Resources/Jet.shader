Shader "RaceGame/Jet"
{
    Properties { _Tint ("Exhaust",Color) = (0.1,0.8,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; };
            V vert(float4 v:POSITION, float2 uv:TEXCOORD0)
            {
                V o; o.p=TransformObjectToHClip(v.xyz); o.uv=uv; return o;
            }
            half4 frag(V i):SV_Target
            {
                float x=abs(i.uv.x*2-1), y=i.uv.y;
                float core = saturate(1-x*6-y*1.35);
                half3 col=_Tint.rgb*(pow(saturate(1-x),3)*1.15+core*2);
                return half4((col+core*core)*pow(saturate(1-y),1.3),1);
            }
            ENDHLSL
        }
    }
}
