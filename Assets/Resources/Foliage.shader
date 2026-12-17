Shader "RaceGame/Foliage"
{
    Properties { _MainTex ("Crown",2D)="white" {} _Route ("Course", Float)=3 }
    SubShader
    {
        Tags {"Queue"="AlphaTest" "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Route;
            struct Varyings { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half3 tint:COLOR; float d:TEXCOORD1; };
            Varyings vert(float4 pos:POSITION,float2 uv:TEXCOORD0,half4 c:COLOR)
            {
                Varyings o;
                o.clip=TransformObjectToHClip(pos.xyz);
                o.d=distance(TransformObjectToWorld(pos.xyz),_WorldSpaceCameraPos.xyz);
                o.uv=uv;
                o.tint=c.rgb;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                half4 crown=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                clip(crown.a-.41);
                half3 col=crown.rgb*i.tint;
                half3 fog=half3(.93,.55,.736);
                if(_Route<3.5)
                {
                    fog=half3(.21,.083,.23);
                    col*=half3(1.13,.63,1.09);
                    col+=half3(.22,.019,.076)*crown.r*exp2(-4*abs(i.uv.y-.39));
                }
                else if(_Route<9.5)
                {
                    fog=half3(.47,.72,.96);
                    col=lerp(col*half3(.58,.89,1),crown.grb*half3(.28,.63,.19),.86);
                }
                else if(_Route<14.5)
                {
                    col=crown.rgb*1.28;
                    fog=half3(.31,.86,.99);
                }
                return half4(lerp(col,fog,.87*smoothstep(92,1460,i.d)),1);
            }
            ENDHLSL
        }
    }
}
