Shader "RaceGame/OceanGlass"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent"}
        Pass
        {
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input {float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0;};
            struct Varyings {float4 clip:SV_POSITION; float3 w:TEXCOORD0; half3 n:TEXCOORD1; float2 uv:TEXCOORD2;};
            Varyings vert(Input i)
            {
                Varyings o;
                o.w=TransformObjectToWorld(i.p.xyz);
                o.n=TransformObjectToWorldNormal(i.n);
                o.uv=i.uv;
                o.clip=TransformWorldToHClip(o.w);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 eye=_WorldSpaceCameraPos.xyz-i.w;
                float dist=length(eye);
                half3 v=eye/max(.001,dist);
                half3 n=normalize(i.n);
                float3 mirror=reflect(-v,n);
                float facing=saturate(dot(v,n));
                half fresnel=pow(1-facing,3);
                float stripe=mirror.y+.082*sin(mirror.z*6+mirror.x*2);
                float2 seams=abs(frac(i.uv*float2(8,2)+.5)-.5);
                half gasket=1-smoothstep(.001,.006,min(seams.x,seams.y));
                half glint=.35*exp2(-83*abs(stripe-.44))+.14*exp2(-33*abs(stripe-.32));
                half flash=pow(saturate(dot(mirror,normalize(float3(-.37,.71,.6)))),26);
                half opacity=.045+.21*fresnel+.49*flash+glint+gasket*.23;
                half3 color=lerp(half3(.16,.56,.78),half3(.74,1,1),saturate(flash+glint*3+gasket));
                return half4(color,saturate(opacity)*(1-smoothstep(310,720,dist)));
            }
            ENDHLSL
        }
    }
}
