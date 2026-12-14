Shader "RaceGame/CalderaPlume"
{
    Properties { _Ash ("Volcanic ash", 2D) = "black" {} }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            ZWrite Off Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Ash); SAMPLER(sampler_Ash);
            struct Input { float4 pos:POSITION; float2 uv:TEXCOORD0; float4 data:COLOR; };
            struct Output { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half4 data:TEXCOORD1; };
            Output vert(Input i)
            {
                Output o;
                o.clip=TransformObjectToHClip(i.pos.xyz);
                o.uv=i.uv;
                o.data=i.data;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half2 p=i.uv*2-1;
                half r2=dot(p,p);
                half radial=saturate(1-r2);
                half hot=i.data.g;
                half gain=i.data.b;
                if(i.data.r<.33)
                {
                    half cloud=SAMPLE_TEXTURE2D(_Ash,sampler_Ash,i.uv).r;
                    half alpha=smoothstep(.02,.215,cloud)*smoothstep(0,.22,radial)*gain;
                    half3 soot=lerp(half3(.015,.011,.022),half3(.181,.132,.145),cloud*cloud);
                    half3 fire=lerp(half3(.84,.062,.003),half3(1.38,.56,.043),hot*cloud);
                    half3 lit=soot+fire*(.29+cloud)*hot*hot;
                    return half4(lit*alpha,alpha);
                }
                // 同じ描画の中で煙は半透明、熱のにじみと火の粉は加算。
                half3 rgb=lerp(half3(1,.053,.001),half3(1.6,.87,.23),hot*hot);
                half strength=i.data.r<.66 ? radial*radial/(1+13*r2) : radial*radial;
                return half4(rgb*strength*gain,0);
            }
            ENDHLSL
        }
    }
}
