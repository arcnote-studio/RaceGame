Shader "RaceGame/PolarShelf"
{
    Properties { _Grain ("Glacial texture",2D)="gray" {} }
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
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            struct Varyings {float4 pos:SV_POSITION; float3 w:TEXCOORD0; half3 n:TEXCOORD1; half4 c:COLOR;};
            Varyings vert(float4 p:POSITION, float3 n:NORMAL, half4 c:COLOR)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(p.xyz);
                o.w=TransformObjectToWorld(p.xyz);
                o.n=TransformObjectToWorldNormal(n);
                o.c=c;
                return o;
            }

            half4 frag(Varyings i):SV_Target
            {
                float3 w=i.w, delta=w-_WorldSpaceCameraPos;
                float d=length(delta);
                float3 view=delta/max(.01,d);
                half3 n=normalize(i.n);
                half3 rgb;
                if(i.c.a<.5)
                {
                    // 風紋と細かな吹雪の筋。雪面の下を横切る氷の裂け目に空の色を映す。
                    float2 p=float2(.84*w.x-.54*w.z,.54*w.x+.84*w.z);
                    half noise=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p*float2(.0025,.006)).g;
                    float sweep=p.y+.032*p.x+5*sin(.033*p.x+.023*p.y)+1.3*sin(.074*p.x-.052*p.y);
                    half ridge=sin(.48*sweep+noise*1.3)*.5+.5;
                    half veil=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,float2(p.x*.004-_Time.y*.066,sweep*.066)).g;
                    half nl=saturate(.45+1.16*dot(n,half3(-.76,.14,.63))+.21*(noise-.35));
                    half3 snow=lerp(half3(.136,.241,.513),half3(.94,.965,1),nl);
                    snow+=half3(.041,.11,.084)*(.5+.5*sin(.009*p.x+.012*p.y+_Time.y*.13));
                    snow*=.93+.25*noise+.19*(ridge*ridge-.4)*(1-smoothstep(50,300,d));
                    snow+=half3(.12,.145,.17)*veil*(1-smoothstep(80,390,d));
                    float s=p.x*.0057+sin(p.y*.011)+.34*sin(p.y*.027+p.x*.002)+.052*sin(p.y*.081);
                    float channel=abs(sin(s+noise*.065));
                    half span=.024+.14*smoothstep(-.4,.87,sin(.003*p.y+.002*w.x));
                    half lead=(1-smoothstep(span,span+.018,channel))*saturate(n.y*4-2.8);
                    half edge=smoothstep(0,span,channel);
                    half3 frost=lerp(half3(.015,.128,.32),half3(.046,.63,.79),edge);
                    frost+=half3(.29,.39,.42)*noise+half3(.12,.27,.21)*pow(1-saturate(-view.y),4);
                    rgb=lerp(snow,frost,lead*.88);
                    rgb*=lerp(half3(.22,.34,.61),half3(1,1,1),i.c.r);
                }
                else
                {
                    // 青氷の層は横、割れ目は縦。雪庇を白く残し、裾ほど深い藍にする。
                    if(dot(view,n)>0) n=-n;
                    float a=abs(n.x)>abs(n.z) ? w.z : w.x;
                    float y=w.y+4*sin(.036*a)+.043*a;
                    half facets=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,float2(a*.015,y*.006)).g;
                    half stria=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,float2((a+.09*y)*.051,y*.0019)).g;
                    half layer=.5+.5*sin(.24*y+facets*3);
                    half nl=saturate(.41+.59*dot(n,half3(-.68,.44,.57)));
                    half core=saturate(i.c.r*.48+nl*.37+facets*.24+stria*.18-.18);
                    half3 deep=lerp(half3(.016,.04,.146),half3(.024,.128,.262),i.c.b);
                    half3 ice=lerp(deep,half3(.026,.59,.8),core*core);
                    ice*=.77+.34*smoothstep(.12,.56,stria)+.23*facets;
                    ice+=half3(.071,.184,.221)*core*(.6*layer+stria);
                    ice+=half3(.41,.86,.96)*smoothstep(.56,1,i.c.r)*(.21+.36*facets+.22*nl);
                    ice+=half3(.12,.28,.36)*pow(1-saturate(dot(-view,n)),4)*i.c.r;
                    half3 snow=lerp(half3(.34,.55,.86),half3(1,1,.99),nl);
                    rgb=lerp(ice,snow,smoothstep(.31,.79,i.c.g+facets*.19));
                }
                half3 haze=lerp(half3(.35,.47,.76),half3(.069,.144,.355),smoothstep(.0,.37,view.y));
                rgb=lerp(rgb,haze,.68*smoothstep(130,1590,d));
                rgb=lerp(rgb,haze,smoothstep(1360,2110,d));
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
