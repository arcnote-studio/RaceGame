Shader "RaceGame/Quay"
{
    Properties { _Route ("Course",Float)=3
        _HullPanels ("Cladding", 2D)="gray" {}
        _CurtainWall ("Glass", 2D)="black" {}
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RouteLight.hlsl"
            float _Route;
            struct Varyings { float4 p:SV_POSITION; float3 w:TEXCOORD0; half3 n:TEXCOORD1; float2 uv:TEXCOORD2; half4 c:COLOR; };
            Varyings vert(float4 p:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0, half4 c:COLOR)
            {
                Varyings o;
                o.p=TransformObjectToHClip(p.xyz);
                o.w=TransformObjectToWorld(p.xyz);
                o.n=TransformObjectToWorldNormal(n);
                o.uv=uv;
                o.c=c;
                return o;
            }

            half4 frag(Varyings i):SV_Target
            {
                float3 toEye=_WorldSpaceCameraPos-i.w;
                float d=length(toEye);
                half3 v=toEye/max(d,.01);
                half3 n=faceforward(i.n,-v,i.n);
                half3 tint=i.c.rgb*i.c.rgb;
                half3 col;
                if(i.c.a<.1)
                {
                    half edge=1-abs(dot(n,v));
                    col=Cladding(tint*(.39+.18*n.y),PanelUV(i.w,n)*.064,edge);
                    col+=half3(.015,.027,.082)*edge*edge;
                }
                else if(i.c.a<.3)
                {
                    // 連絡通路の窓の列と、上下の間接照明。UV は手すりに沿ったメートル単位。
                    float u=i.uv.x;
                    float y=i.uv.y;
                    float a=abs(y-6);
                    half3 office=SAMPLE_TEXTURE2D(_CurtainWall,sampler_CurtainWall,float2(u*.015,y*.014+.378)).rgb;
                    half3 base=lerp(half3(.013,.022,.043),office*1.37,1-smoothstep(2.18,2.53,a));
                    half bulb=smoothstep(.35,.46,abs(frac(u*.125)-.5));
                    base*=.97-.76*bulb;
                    float band=abs(a-4.42);
                    half core=1-smoothstep(.17,.28+.58*min(1.65,fwidth(y)),band);
                    col=base+tint*(.12*exp2(-1.62*band)+core*.96)+.25*core;
                    col+=half3(.87,.39,.16)*(.39*exp2(-4*abs(y-8))+.41*bulb*exp2(-.52*abs(y-8)));
                }
                else col=tint*1.53+.19;
                half3 fog=Horizon(_Route)*.67;
                return half4(lerp(col,fog,smoothstep(146,1540,d)),1);
            }
            ENDHLSL
        }
    }
}
