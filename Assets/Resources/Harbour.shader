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
            // The mirrored wall and sign quads reuse the real atlas. Distort at the
            // intersection with the water, so ripples stay put when the camera banks.
            half3 HarbourReflection(Varyings i, float3 eye, float d, float2 uv, half3 tint)
            {
                float2 sea=i.world.xz+eye.xz*saturate((-64-i.world.y)/max(.1,eye.y));
                float t=_Time.y;
                float swell=sin(dot(sea,float2(.063,.11))+t*1.4);
                float ripple=sin(dot(sea,float2(.23,-.46))-2.1*t+swell*2);
                float glint=sin(dot(sea,float2(.16,.81))+t*2.3+1.8*ripple);
                float bend=swell*.3+ripple*.48+glint*.22;
                float blur=saturate((d-200)*.0014);
                float2 sampleUV=uv-float2(2,0);
                sampleUV+=float2(.007*bend,.071*bend+.023*glint);
                half3 neon;
                if(i.color.a<.1)
                {
                    neon=SAMPLE_TEXTURE2D_LOD(_Walls,sampler_Walls,sampleUV,2.9+blur*2).rgb;
                    neon=neon*(.32+tint*.81)+tint*(.031+.14*exp2(-abs(i.world.y+84)*.053));
                }
                else if(i.color.a<.55)
                    neon=SAMPLE_TEXTURE2D_LOD(_Signs,sampler_Signs,sampleUV,3.8+blur*1.5).rgb*1.28;
                else
                    neon=tint*SAMPLE_TEXTURE2D_LOD(_Type,sampler_Type,sampleUV,3.3+blur).r*1.32;
                half crest=smoothstep(.39,.91,bend);
                half3 ink=half3(.004,.012,.042)+half3(.018,.039,.07)*crest;
                half3 c=ink+neon*(.23+.21*bend+.41*crest);
                return lerp(c,half3(.023,.016,.062),smoothstep(590,1590,d));
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 eye=_WorldSpaceCameraPos-i.world;
                float d=length(eye);
                float2 uv=i.uv;
                half3 tint=i.color.rgb*i.color.rgb;
                if(uv.x>1.5) return half4(HarbourReflection(i,eye,d,uv,tint),1);
                half3 c;
                if(i.color.a<.1)
                {
                    // 近くの窓は室内の明かりを残す。浅い角度では看板の色をガラスに反射させる。
                    half3 wall=SAMPLE_TEXTURE2D(_Walls,sampler_Walls,uv).rgb;
                    float facing=abs(dot(eye/max(d,.001),i.n));
                    float3 other=reflect(-eye/max(.01,d),i.n);
                    half3 city=VistaStrip(Longitude(other)*2+.29,.39+.62*other.y,1.4);
                    float along=dot(i.world.xz,float2(i.n.z,-i.n.x));
                    float pane=along*.085+other.x*2.4+other.z*2.87;
                    float band=.5+.5*sin(pane+other.y*1.7);
                    half glancing=1-saturate(facing);
                    half3 light=lerp(half3(.003,.51,.93),half3(1,.018,.12),band);
                    // Keep the rooms visible behind the moving streaks on the outer glass.
                    half lit=saturate(dot(wall,half3(1.09,1.82,.44))-.07);
                    c=wall*(.34+.86*lit+tint*.28)+half3(.002,.005,.016);
                    c+=city*(.11+.44*glancing*glancing);
                    half shine=exp2(-8*abs(sin(pane*.58+.28)));
                    half spill=exp2(-abs(i.world.y-125)*.017);
                    c+=light*(.017+.114*glancing*glancing+.16*shine)*(.19+spill);
                    c+=tint*(.003+.027*spill+.16*exp2(-abs(i.world.y+43)*.12));
                    half sill=exp2(-12*frac((i.world.y+64)*.0625));
                    c*=1-.32*sill*(1-smoothstep(290,620,d));
                }
                else if(i.color.a<.55)
                {
                    // 暗い看板の上に白熱した管の芯と拡散した光を重ねる。
                    half3 glass=SAMPLE_TEXTURE2D(_Signs,sampler_Signs,uv).rgb;
                    half3 halo=SAMPLE_TEXTURE2D_LOD(_Signs,sampler_Signs,uv,4).rgb;
                    c=half3(.004,.003,.012)+glass*2.36+halo*.57+tint*.006;
                }
                else
                {
                    half ink=SAMPLE_TEXTURE2D(_Type,sampler_Type,uv).r;
                    half glow=SAMPLE_TEXTURE2D_LOD(_Type,sampler_Type,uv,3).r;
                    c=half3(.003,.003,.012)+tint*(.041+ink*2.53+glow*.63)+.46*ink*ink;
                }
                float haze=smoothstep(305,1880,d);
                half3 mist=lerp(half3(.012,.026,.097),Horizon(19),smoothstep(45,480,i.world.y));
                return half4(lerp(c,mist,haze),1);
            }
            ENDHLSL
        }
    }
}
