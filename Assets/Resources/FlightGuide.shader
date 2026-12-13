Shader "RaceGame/FlightGuide"
{
    Properties
    {
        _MainTex ("Course atlas",2D)="white" {}
        _LapLength ("Lap length",Float)=1
        _Progress ("Progress",Float)=0
    }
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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _LapLength, _Progress;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half fade:TEXCOORD1; };
            V vert(float4 p:POSITION, float2 uv:TEXCOORD0, float2 station:TEXCOORD1)
            {
                V o;
                // 周回境界をまたいでも、自機からの距離で同じように明滅する。
                float ahead = frac((station.x - _Progress) / _LapLength) * _LapLength;
                float visible = smoothstep(44,126,ahead) * (1-smoothstep(324,540,ahead));
                float pulse = 1-smoothstep(.08,.42,abs(frac(station.x/420 - _Time.y*.85)-.5));
                o.pos = visible > 0 ? TransformObjectToHClip(p.xyz) : float4(0,0,0,1);
                o.uv = uv;
                o.fade = visible * lerp(.56+.42*pulse,1,station.y);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                c.a *= i.fade;
                return c;
            }
            ENDHLSL
        }
    }
}
