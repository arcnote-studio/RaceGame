Shader "RaceGame/Harbour"
{
    Properties
    {
        _Walls ("Facade strips", 2D) = "white" {}
        _Signs ("Neon glass", 2D) = "black" {}
        _Type ("Sign lettering", 2D) = "black" {}
        _FlightVista ("Horizon", 2D)="black" {}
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
            TEXTURE2D(_Walls); SAMPLER(sampler_Walls);
            TEXTURE2D(_Signs); SAMPLER(sampler_Signs);
            TEXTURE2D(_Type); SAMPLER(sampler_Type);
            struct Input { float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half4 color:COLOR;
            };
            Varyings vert(Input v)
            {
                Varyings o;
                o.world=TransformObjectToWorld(v.pos.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.normal);
                o.uv=v.uv;
                o.color=v.color;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 eye=_WorldSpaceCameraPos-i.world;
                float d=length(eye);
                float2 uv=i.uv;
                half3 tint=i.color.rgb*i.color.rgb;
                half3 c;
                if(i.color.a<.1)
                {
                    // 近くの窓は室内の明かりを残す。浅い角度では看板の色をガラスに反射させる。
                    half3 wall=SAMPLE_TEXTURE2D(_Walls,sampler_Walls,uv).rgb;
                    float facing=abs(dot(eye/max(d,.001),i.n));
                    float3 other=reflect(-eye/max(.01,d),i.n);
                    half3 city=VistaStrip(Longitude(other)*2+.29,.39+.62*other.y,1.4);
                    float az=i.world.x*.0075+i.world.z*.013;
                    float band=.5+.5*sin(az+3.8*sin(i.world.y*.008+az));
                    half3 light=lerp(half3(.017,.314,.46),half3(.87,.015,.092),band);
                    c=wall*(.82+tint*.38)+city*(.16+.37*(1-facing))+half3(.003,.007,.023);
                    c+=light*(.016+.095*pow(1-saturate(facing),2))*(.55+wall.g);
                    c+=tint*(.009+.065*exp2(-abs(i.world.y-116)*.017));
                }
                else if(i.color.a<.55)
                {
                    // 暗い看板の上に白熱した管の芯と拡散した光を重ねる。
                    half3 glass=SAMPLE_TEXTURE2D(_Signs,sampler_Signs,uv).rgb;
                    half3 halo=SAMPLE_TEXTURE2D_LOD(_Signs,sampler_Signs,uv,4).rgb;
                    c=half3(.007,.004,.014)+glass*2.9+halo*.48+tint*.011;
                }
                else
                {
                    half ink=SAMPLE_TEXTURE2D(_Type,sampler_Type,uv).r;
                    half glow=SAMPLE_TEXTURE2D_LOD(_Type,sampler_Type,uv,3).r;
                    c=half3(.006,.005,.018)+tint*(.068+ink*2.94+glow*.62)+.42*ink*ink;
                }
                float haze=smoothstep(340,2080,d);
                return half4(lerp(c,Horizon(19),haze),1);
            }
            ENDHLSL
        }
    }
}
