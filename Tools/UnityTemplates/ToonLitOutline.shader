// Mobile-friendly URP toon shader: 2-3 flat light bands + rim + inverted-hull outline.
// Copy into Assets/ (e.g. Assets/Shaders/) and make a material with "RaceGame/ToonLitOutline".
// Matches the look of bpy_kit.toon_mat() + add_outline() so Blender previews = in-game look.
Shader "RaceGame/ToonLitOutline"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1,1,1,1)
        _ShadeColor ("Shadow Color", Color) = (0.55,0.6,0.75,1)
        _Threshold ("Light/Shadow Threshold", Range(-1,1)) = 0.0
        _Softness ("Band Softness", Range(0.001,0.5)) = 0.02
        _RimColor ("Rim Color", Color) = (1,1,1,1)
        _RimPower ("Rim Power", Range(0.5,8)) = 4
        _RimStrength ("Rim Strength", Range(0,1)) = 0.25
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
        _OutlineColor ("Outline Color", Color) = (0.06,0.06,0.09,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.1)) = 0.02
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ShadeColor, _RimColor, _EmissionColor, _OutlineColor;
            half _Threshold, _Softness, _RimPower, _RimStrength, _OutlineWidth;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            struct A { float4 pos:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; };
            struct V { float4 cs:SV_POSITION; float2 uv:TEXCOORD0; float3 nw:TEXCOORD1; float3 pw:TEXCOORD2; half fog:TEXCOORD3; };
            V vert(A i)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
                o.cs = p.positionCS; o.pw = p.positionWS;
                o.nw = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 n = normalize(i.nw);
                Light L = GetMainLight(TransformWorldToShadowCoord(i.pw));
                half ndl = dot(n, L.direction) * L.shadowAttenuation;
                half lit = smoothstep(_Threshold - _Softness, _Threshold + _Softness, ndl);
                half3 col = lerp(albedo.rgb * _ShadeColor.rgb, albedo.rgb, lit) * L.color;
                col += SampleSH(n) * albedo.rgb * 0.15;               // a little ambient
                float3 v = normalize(GetWorldSpaceViewDir(i.pw));
                half rim = pow(1 - saturate(dot(n, v)), _RimPower) * _RimStrength;
                col += _RimColor.rgb * rim + _EmissionColor.rgb;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }   // URP draws this pass too
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            struct A { float4 pos:POSITION; float3 n:NORMAL; };
            struct V { float4 cs:SV_POSITION; half fog:TEXCOORD0; };
            V vert(A i)
            {
                V o;
                float3 pw = TransformObjectToWorld(i.pos.xyz);
                pw += TransformObjectToWorldNormal(i.n) * _OutlineWidth;   // push the hull out
                o.cs = TransformWorldToHClip(pw);
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }
            half4 frag(V i) : SV_Target { return half4(MixFog(_OutlineColor.rgb, i.fog), 1); }
            ENDHLSL
        }

        // lets the object cast shadows / write depth like any URP Lit object
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
