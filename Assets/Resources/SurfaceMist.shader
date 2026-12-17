Shader "RaceGame/SurfaceMist"
{
    Properties { _MainTex ("Mist",2D)="white" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Varyings { float4 p:SV_POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; };
            Varyings vert(float4 p:POSITION,float4 c:COLOR,float4 uv:TEXCOORD0)
            {
                Varyings o;
                o.p=TransformObjectToHClip(p.xyz);
                o.uv=uv; o.color=c;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                half a=saturate(1-dot(i.uv.xy,i.uv.xy));
                half cloud=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv.xy*.075+i.uv.w).g;
                half grain=i.uv.z;
                half density=lerp(a*a*(.69+.66*cloud),sqrt(a),grain);
                half light=lerp(.61+cloud*.67+.29*i.uv.y,1.64,grain);
                return half4(i.color.rgb*light,i.color.a*density);
            }
            ENDHLSL
        }
    }
}
