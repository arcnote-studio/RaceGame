Shader "RaceGame/LaunchShield"
{
    Properties
    {
        _Life ("Remaining",Range(0,1)) = 1
        _Rear ("Guard impact (-base, +rear)",Range(-1,2)) = 0
    }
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
                float _Life, _Rear;
            CBUFFER_END

            struct V { float4 pos:SV_POSITION; float3 local:TEXCOORD0; float3 ray:TEXCOORD1; };
            V vert(float3 p:POSITION)
            {
                V o;
                float3 scaled = p * lerp(.92, 1, smoothstep(0, .08, 1-_Life));
                if (_Rear > .5) scaled = float3(p.x*.94, p.y*1.16, p.z*.34-.46);
                o.pos = TransformObjectToHClip(scaled);
                o.local = p;
                o.ray = TransformWorldToObject(GetCameraPositionWS()) - scaled;
                return o;
            }

            // 楕円体の奥行きに沿って光の波が後ろへ抜け、縁だけ白く輝く。
            half4 frag(V i):SV_Target
            {
                float3 n = normalize(i.local);
                if (_Rear < 0)
                {
                    // 対空砲・地対空ミサイルは全方位から来る。防いだ瞬間だけ外周を光らせる。
                    float rim=1-saturate(dot(n,normalize(i.ray)));
                    float hit=-_Rear;
                    float ripple=1-smoothstep(.012,.095,abs(rim-(1-hit)));
                    float light=saturate(1.55*rim*rim+.64*ripple);
                    return half4(lerp(half3(.01,.45,1),half3(.68,1,1),light),hit*(.1+.87*light));
                }
                if (_Rear > .5)
                {
                    // 後方だけに光の膜を残す。衝突の波紋は中央から縁へ抜ける。
                    clip(-.32-n.z);
                    float hit=_Rear-1;
                    float radius=length(n.xy);
                    float edge=smoothstep(.83,.94,radius);
                    float arc=1-smoothstep(.003,.020,abs(radius-.80));
                    float crest=1-smoothstep(.01,.105,abs(radius-(1-hit)));
                    float pulse=hit*(.62+crest);
                    float light=saturate(edge+.53*arc+pulse);
                    half3 tint=lerp(half3(.00,.26,.94),half3(.05,1,1),light);
                    tint=lerp(tint,half3(.88,1,1),smoothstep(.80,1,light));
                    return half4(tint,saturate(.065+.23*radius*radius+.76*light));
                }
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
