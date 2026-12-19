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
                if(i.col.a<.05)
                {
                    // 暗い母岩。鉱脈の端だけ青紫の光を拾う。
                    half vein=saturate(1-abs(rock-.34)*47);
                    rgb=half3(.004,.007,.025)+blue*(.032+.29*rock+.18*vein*wave+.08*rim);
                    rgb*=.52+.56*abs(n.y);
                }
                else
                {
                    half3 tint=i.col.rgb*i.col.rgb;
                    half band=abs(dot(refl,half3(.29,.86,-.42)));
                    half streak=pow(saturate(1-abs(band-.4)),22);
                    half flash=pow(saturate(1-abs(band-.8)),92);
                    half crown=step(.56,i.col.a);
                    half lit=.5+.5*sin(i.w.y*.042+refl.z*8+refl.x*5+rock*.5);
                    rgb=tint*(.048+.29*lit+.53*rim+.26*crown)+blue*(.09+rock*.16);
                    rgb+=tint*(streak*.87+flash*1.46)+half3(.20,.44,.61)*flash*crown;
                    if(i.col.a<.21)
                    {
                        float facet=dot(i.w,float3(.023,.028,.011))+refl.x*5;
                        half shard=abs(frac(facet*.19)-.5);
                        rgb=rgb*.39+blue*(.06+.21*shard)+tint*pow(saturate(1-shard),18)*.27;
                    }
                    if(i.col.a>.94) rgb=half3(.35,.68,.94)*(.32+streak+flash);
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
                half fog=smoothstep(110,1090,d);
                return half4(lerp(rgb,half3(.027,.038,.145),fog*.94),1);
            }
            ENDHLSL
        }
    }
}
