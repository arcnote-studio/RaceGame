Shader "RaceGame/Jet"
{
    Properties
    {
        _Tint ("Exhaust",Color) = (0.1,0.8,1,1)
        _Length ("Length",Float) = 1
        _Reverse ("Reverse",Float) = 0
        _DriftTurbo ("Drift turbo",Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Length, _Reverse, _DriftTurbo;
            CBUFFER_END
            struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; half reverse:TEXCOORD1; };
            V vert(float4 v:POSITION, float2 uv:TEXCOORD0, float3 flow:TEXCOORD1)
            {
                V o;
                o.reverse = step(0,flow.z);
                float length = lerp(_Length,_Reverse,o.reverse);
                float pulse = 1 + .04 * sin(_Time.y*43 + v.x);
                v.xyz += flow * uv.y * length * pulse;
                o.p = TransformObjectToHClip(v.xyz);
                o.uv = uv;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float x=abs(i.uv.x*2-1), y=saturate(i.uv.y);
                float core = saturate(1-x*6-y*1.35);
                half3 col=_Tint.rgb*(pow(saturate(1-x),3)*1.15+core*2);
                half3 glow=(col+core*core)*pow(1-y,1.3);
                // 逆噴射は明るい雲の上でも赤い縁を残し、中心だけ白く発光させる。
                float a = (1-smoothstep(.15,1,x)) * (1-smoothstep(.55,1,y)) * _Reverse;
                half3 jet = lerp(half3(1,.012,.064),half3(1,.85,.72),saturate(1.5-4*x-y));
                // 空が明るいときも紫の輪郭が見えるよう、ターボ噴射の縁は半透明で描く。
                half band = (1-smoothstep(.22,.89,x))*(1-smoothstep(.46,1,y));
                half3 turbo = lerp(half3(1,.015,.45),half3(.31,.014,1),saturate(y*1.4+x*.47));
                half spark = saturate(1-x*3-y*.68);
                half4 thrust = lerp(half4(glow,0),half4((turbo+half3(.78,1.4,1)*spark*spark)*band,band*.88),_DriftTurbo);
                return lerp(thrust,half4(jet*a,a),i.reverse);
            }
            ENDHLSL
        }
    }
}
