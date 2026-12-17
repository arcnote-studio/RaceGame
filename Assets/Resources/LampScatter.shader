Shader "RaceGame/LampScatter"
{
    SubShader
    {
        // 点灯部だけを加算。画面全体のコピーやブルーム用のバッファは不要。
        Tags {"Queue"="Transparent-30" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            ZWrite Off Cull Off Blend One One ColorMask RGB
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 clip:SV_POSITION; float2 offset:TEXCOORD0; half3 tint:COLOR; };
            Varyings vert(float4 p:POSITION,float2 uv:TEXCOORD0,half4 c:COLOR)
            {
                Varyings o;
                float3 view=TransformWorldToView(TransformObjectToWorld(p.xyz));
                float d=-view.z;
                float radius=c.a*52;
                o.offset=2*uv-1;
                view.xy+=radius*o.offset;
                view.z+=radius*.13;
                o.clip=TransformWViewToHClip(view);
                o.tint=c.rgb*c.rgb*(1-smoothstep(420,1490,d))*smoothstep(16,68,d);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                half r=dot(i.offset,i.offset);
                half lobe=exp2(-9*r)*.086+exp2(-69*r)*.29;
                half flare=exp2(-6*r-97*abs(i.offset.y))*.12;
                return half4(i.tint*(lobe+flare),1);
            }
            ENDHLSL
        }
    }
}
