Shader "RaceGame/CrystalGrotto"
{
    Properties { _Stone("Strata",2D)="gray" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CrystalSheen.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _CrystalFocus, _CrystalSweep;
            CBUFFER_END
            TEXTURE2D(_Stone); SAMPLER(sampler_Stone);
            struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; half3 n:TEXCOORD1; half4 col:COLOR; };
            V vert(float4 v:POSITION,float3 n:NORMAL,half4 c:COLOR)
            {
                V o;
                o.p=TransformObjectToHClip(v.xyz);
                o.w=TransformObjectToWorld(v.xyz);
                o.n=TransformObjectToWorldNormal(n);
                o.col=c;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float3 ray=_WorldSpaceCameraPos.xyz-i.w;
                float d=length(ray);
                half3 view=ray/max(.01,d);
                half3 n=normalize(i.n);
                half3 refl=reflect(-view,n);
                half rim=1-abs(dot(view,n));
                float2 uv=float2(i.w.x+i.w.z*.64,i.w.y+i.w.z*.32);
                half rock=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,uv*.009).g;
                half wave=.5+.5*sin(i.w.y*.056+i.w.x*.019-i.w.z*.031);
                half3 blue=lerp(half3(.045,.19,.51),half3(.33,.06,.52),wave);
                half3 rgb;
                if(i.col.a>.05 && i.col.a<.11)
                {
                    // 洞口の外側には夕空が反射する。洞内の濃い霞をここには掛けない。
                    half3 outward=dot(n,view)<0 ? -n:n;
                    half sun=saturate(dot(outward,half3(-.52,.76,.39)));
                    half shine=pow(saturate(1-abs(refl.y-.32)),14);
                    half3 tint=i.col.rgb*i.col.rgb;
                    half3 daylight=half3(.38,.31,.75)+sun*half3(1,.72,.55);
                    half crystal=step(.086,i.col.a);
                    rgb=tint*daylight*(.15+.57*rock+.38*crystal);
                    rgb+=half3(.88,.54,.76)*(shine*.51+rim*rim*.35)*(.25+.75*crystal);
                    return half4(lerp(rgb,half3(.61,.32,.64),smoothstep(490,2040,d)),1);
                }
                if(i.col.a<.05)
                {
                    // 暗い母岩。鉱脈の端だけ青紫の光を拾う。
                    half vein=saturate(1-abs(rock-.34)*47);
                    rgb=half3(.001,.002,.006)+blue*(.007+.046*rock+.11*vein*wave+.028*rim);
                    rgb*=.44+.42*abs(n.y);
                }
                else
                {
                    half3 tint=i.col.rgb*i.col.rgb;
                    half band=abs(dot(refl,half3(.29,.86,-.42)));
                    half streak=pow(saturate(1-abs(band-.4)),22);
                    half flash=pow(saturate(1-abs(band-.8)),92);
                    half crown=step(.56,i.col.a);
                    half lit=.5+.5*sin(i.w.y*.042+refl.z*8+refl.x*5+rock*.5);
                    rgb=tint*(.009+.078*lit+.23*rim+.073*crown)+blue*(.018+rock*.04);
                    rgb+=tint*(streak*.47+flash*1.26)+half3(.16,.38,.62)*flash*crown;
                    if(i.col.a<.21)
                    {
                        float facet=dot(i.w,float3(.023,.028,.011))+refl.x*5;
                        half shard=abs(frac(facet*.19)-.5);
                        rgb=rgb*.25+blue*(.01+.057*shard)+tint*pow(saturate(1-shard),25)*.21;
                        rgb+=CrystalSheen(i.w-_CrystalFocus.xyz,_CrystalSweep,_CrystalFocus.w);
                    }
                    if(i.col.a>.94) rgb=half3(.26,.58,1)*(.12+streak+flash);
                    // 反射の鋭い点は視線の移動に追従させる。
                    float2 tile=uv*.077;
                    float3 noise=frac(floor(tile).xyx*float3(.1871,.1317,.2193));
                    noise+=dot(noise,noise.yzx+12.7);
                    noise=frac((noise.xxy+noise.yzz)*noise.zyx);
                    float2 a=abs(frac(tile)-(.32+.36*noise.xy));
                    half pulse=saturate(sin(noise.z*6.28+_Time.y*2.7+refl.x*5)*9-8);
                    half glint=saturate(1-17*min(a.x,a.y))*saturate(1-3.1*max(a.x,a.y));
                    half halo=saturate(1-13*dot(a,a));
                    rgb+=half3(.76,.91,1)*pulse*(glint*glint*1.6+halo*halo*.25);
                }
                half fog=smoothstep(105,845,d);
                return half4(lerp(rgb,half3(.003,.004,.023),fog*.98),1);
            }
            ENDHLSL
        }
    }
}
