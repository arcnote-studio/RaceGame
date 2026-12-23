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
                // 滝の飛沫。水煙は縁をぼかし、細かな粒には丸い先端と水色の透けを残す。
                if (i.uv.y < -1.5h)
                {
                    bool mist=i.uv.y < -4.5h;
                    half2 p=i.uv+half2(0,mist?6:3);
                    half r2=dot(p,p);
                    half soft=saturate(1-r2);
                    half bead=(1-smoothstep(.36h,1.h,r2))*(.64h+.34h*p.y);
                    half alpha=i.color.a*(mist ? soft*soft : bead);
                    half gleam=smoothstep(.08h,.57h,p.y-.32h*p.x);
                    return half4(lerp(i.color.rgb,half3(1,1,1),gleam)*alpha,alpha);
                }
                // 被弾時の周辺光。四隅を濃く、内側に向かって滑らかに透明にする。
                if (i.uv.y>1.5h)
                {
                    half2 p=abs(i.uv-half2(0,3));
                    half2 side=smoothstep(.65h,1.0h,p);
                    half border=max(p.x,p.y);
                    half core=smoothstep(.938h,1.0h,border);
                    half corners=smoothstep(.49h,1.0h,p.x*p.y);
                    half opacity=i.color.a*(.39h*dot(side,side)+.32h*core+.12h*corners);
                    half3 red=lerp(half3(.68,.005,.018),half3(1,.08,.008),core);
                    opacity=min(.90h,opacity);
                    return half4(red*opacity,opacity);
                }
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
