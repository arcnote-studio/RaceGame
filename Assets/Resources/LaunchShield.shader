Shader "RaceGame/LaunchShield"
{
    Properties { _Life ("Remaining",Range(0,1)) = 1 }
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
                float _Life;
            CBUFFER_END

            struct V { float4 pos:SV_POSITION; float3 local:TEXCOORD0; float3 ray:TEXCOORD1; };
            V vert(float3 p:POSITION)
            {
                V o;
                float3 scaled = p * lerp(.92, 1, smoothstep(0, .08, 1-_Life));
                o.pos = TransformObjectToHClip(scaled);
                o.local = p;
                o.ray = TransformWorldToObject(GetCameraPositionWS()) - scaled;
                return o;
            }

            // 楕円体の奥行きに沿って光の波が後ろへ抜け、縁だけ白く輝く。
            half4 frag(V i):SV_Target
            {
                float3 n = normalize(i.local);
                float rim = 1 - saturate(dot(n, normalize(i.ray)));
                float wave = abs(frac(1.85*n.z + 3.2*(1-_Life)) - .5);
                float band = 1 - smoothstep(.006, .032, wave);
                float glow = pow(rim, 2.6);
                float white = smoothstep(.76, .97, rim);
                half3 c = lerp(half3(.015,.32,.95), half3(.05,1,.97), saturate(1.65*glow+.49*band));
                c = lerp(c, half3(.93,1,1), white);
                float alpha = .065 + glow*.83 + band*(.045+.28*rim) + .21*smoothstep(.89,1,_Life);
                return half4(c, saturate(alpha)*smoothstep(0,.095,_Life));
            }
            ENDHLSL
        }
    }
}
