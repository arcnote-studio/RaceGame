Shader "RaceGame/Jet"
{
    Properties
    {
        _Tint ("Exhaust",Color) = (0.1,0.8,1,1)
        _Length ("Length",Float) = 1
        _Reverse ("Reverse",Float) = 0
        _DriftTurbo ("Drift turbo",Range(0,1)) = 0
        _TurboBurst ("Drift ignition",Range(0,1)) = 0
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
                float _Length, _Reverse, _DriftTurbo, _TurboBurst;
            CBUFFER_END
            struct V { float4 p:SV_POSITION; float3 uv:TEXCOORD0; half reverse:TEXCOORD1; };
            V vert(float4 v:POSITION, float2 uv:TEXCOORD0, float3 flow:TEXCOORD1, float3 flare:TEXCOORD2)
            {
                V o;
                o.reverse = step(0,flow.z);
                float length = lerp(_Length,_Reverse,o.reverse);
                float pulse = 1 + .04 * sin(_Time.y*43 + v.x);
                v.xyz += flow * uv.y * length * pulse;
                // 噴射口は固定。後方へ行くほど中心線を外へ振り、横長の扇状に開く。
                float turbo = _DriftTurbo * (1-o.reverse);
                float distance = turbo * uv.y * length * abs(flow.z);
                float radius = flare.x + flare.y;
                float2 axis = flare.xy / max(radius,.001);
                // 点火の風圧と同時に扇が開き、約0.5秒で巡航時の幅に落ち着く。
                float spread = distance * lerp(.13,.61+.22*_TurboBurst,axis.x);
                float side = uv.x*2-1;
                v.xy += side * axis * spread;
                v.x += flare.z * distance * (.23+.075*_TurboBurst);
                o.p = TransformObjectToHClip(v.xyz);
                // 台形の対角線で光芯が折れないよう、補間後に半幅で割る。
                float width = lerp(1,radius,turbo) + spread;
                o.uv = float3(side*width,uv.y,width);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float x=abs(i.uv.x/i.uv.z), y=saturate(i.uv.y);
                if (i.reverse>.5)
                {
                    // 逆噴射は明るい雲の上でも赤い縁を残す。
                    float a = (1-smoothstep(.15,1,x)) * (1-smoothstep(.55,1,y)) * _Reverse;
                    half3 jet = lerp(half3(1,.012,.064),half3(1,.85,.72),saturate(1.5-4*x-y));
                    return half4(jet*a,a);
                }
                float core = saturate(1-x*6-y*1.35);
                half3 col=_Tint.rgb*(pow(saturate(1-x),3)*1.15+core*2);
                half3 glow=(col+core*core)*pow(1-y,1.3);
                if (_DriftTurbo<=0) return half4(glow,0);

                // 白い光芯の両側に、機体固有の色で噴流と光の筋を重ねる。
                half wave = .5 + .5*sin(26*y - 21*_Time.y - 4*x);
                half ray = saturate(1-abs(x-.47-.045*wave)*14);
                half rim = saturate(1-abs(x-.74+.035*wave)*22);
                half streak = (ray*ray + .68*rim*rim) * (.25+.75*wave) * smoothstep(0,.16,y);
                half band = (1-smoothstep(.12,1,x))*(.78+.16*wave);
                half spark = saturate(1-x*4-y*.4);
                half3 tint = _Tint.rgb;
                half3 fan = tint*band + (tint+.23)*streak + (1.7+.65*_TurboBurst)*spark*spark;
                half4 thrust = half4(fan,saturate(band*.92+streak*.44)) * (1-smoothstep(.46,1,y));
                return lerp(half4(glow,0),thrust,_DriftTurbo);
            }
            ENDHLSL
        }
    }
}
