Shader "RaceGame/FlightTrail"
{
    SubShader
    {
        Tags { "Queue"="Transparent+3" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct V { float4 p:SV_POSITION; half4 color:COLOR; float3 uv:TEXCOORD0; };
            V vert(float4 p:POSITION, half4 color:COLOR, float3 uv:TEXCOORD0)
            {
                V o;
                o.p=TransformObjectToHClip(p.xyz);
                o.color=color;
                o.uv=uv;
                return o;
            }

            float VaporHash(float2 p)
            {
                float3 v=frac(p.xyx*.1031);
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            half VaporNoise(float2 p)
            {
                float2 cell=floor(p);
                half2 f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(VaporHash(cell),VaporHash(cell+float2(1,0)),f.x),
                    lerp(VaporHash(cell+float2(0,1)),VaporHash(cell+1),f.x),f.y);
            }
            half4 frag(V i):SV_Target
            {
                half a=i.color.a;
                half x=abs(i.uv.x);
                half3 tint=i.color.rgb;
                if(i.uv.z>4.5)
                {
                    half radius=i.uv.z>5.5 ? length(i.uv.xy) : x;
                    half beam=1-smoothstep(.35h,1.0h,radius);
                    beam+=.24h*(1-smoothstep(.015h,.092h,abs(radius-.82h)));
                    return half4(tint*a*beam,0);
                }
                if (i.uv.z>3.5)
                {
                    // ミサイルの火球。白熱した中心から外へ炎が広がり、縁から煙に変わる。
                    float2 p=i.uv.xy;
                    float2 q=p*(3.4+a*1.7)+float2(6,9+a*1.35);
                    half billow=.67h*VaporNoise(q)+.33h*VaporNoise(q*2.72);
                    half r=length(p)+(.52h-billow)*.55h;
                    half heat=saturate(1.12h*a-r*.96h+billow*.31h);
                    tint=lerp(half3(.24,.105,.09),half3(1,.19,.012),smoothstep(.05h,.38h,heat));
                    tint=lerp(tint,half3(1,.88,.25),smoothstep(.38h,.82h,heat));
                    tint=lerp(tint,half3(1,1,.98),smoothstep(.82h,1.0h,heat));
                    a*=1-smoothstep(.48h,.86h,r);
                }
                else if (i.uv.z>.5 && (i.uv.z<1.5 || i.uv.z>2.5))
                {
                    bool puff=i.uv.z>2.5;
                    float2 p=puff?i.uv.xy*2:float2(i.uv.x*1.35,i.uv.y*1.52);
                    half cloud=.65h*VaporNoise(p)+.35h*VaporNoise(p*2.45);
                    half edge=(puff?length(i.uv.xy):x)+(.54h-cloud)*.64h;
                    half lit=saturate(.64h+cloud*.58h-edge*.68h+(puff?i.uv.y*.34h:0));
                    tint=lerp(half3(.20,.32,.53),tint,lit);
                    a*=(1-smoothstep(.16h,1.0h,edge))*(.68h+cloud*.54h);
                }
                else
                {
                    if (i.uv.z>1.5) x=length(i.uv.xy);
                    half hot=1-smoothstep(.04h,.31h,x);
                    tint=lerp(tint,half3(1,1,.96),hot)*(1.28h+hot*.38h);
                    a*=1-smoothstep(.13h,1.0h,x);
                }
                return half4(tint*a,a);
            }
            ENDHLSL
        }
    }
}
