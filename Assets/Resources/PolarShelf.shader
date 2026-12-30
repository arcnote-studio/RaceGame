Shader "RaceGame/PolarShelf"
{
    Properties
    {
        _Grain ("Gneiss",2D)="gray" {}
        _Relief ("Terrain samples",2D)="black" {}
        _Grid ("Grid transform",Vector)=(0,0,1,1)
        _PolarRange ("Snow range",2D)="black" {}
        _FlightVista ("Stars",2D)="black" {}
    }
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
            #include "FlightVista.hlsl"
            #include "PolarLight.hlsl"
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            float4 _Grid;
            struct Varyings { float4 pos:SV_POSITION; float3 w:TEXCOORD0; half3 n:TEXCOORD1; half4 c:COLOR; };
            Varyings vert(float4 p:POSITION,float3 n:NORMAL,half4 c:COLOR)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(p.xyz);
                o.w=TransformObjectToWorld(p.xyz);
                o.n=TransformObjectToWorldNormal(n);
                o.c=c;
                return o;
            }

            // 粉雪は拡散光を中心にし、月と向きが合ったときにだけ結晶が光る。
            half3 SnowLight(half3 n,half sun,half valley,half grain)
            {
                half light=saturate(dot(n,half3(-.344,.411,.844))+.09);
                half3 shade=lerp(half3(.065,.122,.31),half3(.333,.504,.748),saturate(n.y*.64+valley*.23+.26*n.x));
                half3 lit=half3(1,.88,.749)*(.13+.79*light);
                return (shade+sun*lit)*(.76+.29*valley+.145*grain);
            }

            // 凍結湖の画素だけで反射方向に標高をたどる。尾根に届かなければ同じ方角の夜空を映す。
            half4 Terrain(float3 p)
            {
                return SAMPLE_TEXTURE2D_LOD(_Relief,sampler_Relief,(p.xz-_Grid.xy)*_Grid.zw,0);
            }
            half3 LakeReflection(float3 origin,float3 ray)
            {
                float distanceToHill=0,prev=0;
                half4 hit=0;
                [loop] for(int stepIndex=0;stepIndex<15;stepIndex++)
                {
                    prev=distanceToHill;
                    distanceToHill+=31+stepIndex*10;
                    float3 q=origin+ray*distanceToHill;
                    hit=Terrain(q);
                    if(hit.r*1250-100>q.y+3)
                    {
                        [unroll] for(int k=0;k<3;k++)
                        {
                            float mid=.5*(prev+distanceToHill);
                            float3 test=origin+ray*mid;
                            if(Terrain(test).r*1250-100>test.y+3) distanceToHill=mid;
                            else prev=mid;
                        }
                        hit=Terrain(origin+ray*distanceToHill);
                        half2 slope=hit.gb*2-1;
                        half3 n=half3(slope.x,sqrt(saturate(1-dot(slope,slope))),slope.y);
                        half3 hillside=SnowLight(n,hit.a,.5,.4)*lerp(.25,.91,smoothstep(.28,.56,n.y));
                        return lerp(hillside,half3(.212,.33,.57),smoothstep(140,1620,distanceToHill)*.78);
                    }
                }
                return PolarSky(ray,Longitude(ray),half3(.044,.083,.24));
            }

            half4 frag(Varyings i):SV_Target
            {
                float3 w=i.w,delta=w-_WorldSpaceCameraPos;
                float d=length(delta);
                float3 ray=delta/max(.01,d);
                half3 n=normalize(i.n);
                if(i.c.a>.5 && dot(ray,n)>0) n=-n;
                float2 p=float2(.84*w.x-.54*w.z,.54*w.x+.84*w.z);
                float2 uv=p*.0042+float2(.0019,-.005)*w.y;
                half broad=sqrt(SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv).g);
                float2 strata=float2(p.x*.012-p.y*.009,w.y*.012+p.y*.005);
                half vein=sqrt(SAMPLE_TEXTURE2D(_Grain,sampler_Grain,strata+float2(.16,-.22)*broad).g);
                float2 facets=p*.029+uv.yx+float2(.009,.014)*w.y;
                half detail=sqrt(SAMPLE_TEXTURE2D(_Grain,sampler_Grain,facets+float2(-.14,.21)*vein).g);
                half sun=i.c.r;
                half crest=i.c.b;
                half lake=i.c.g;
                half3 rgb;
                if(i.c.a<.5)
                {
                    // 風下の吹きだまりと、雪が付きにくい急斜面の岩脈。法線はメートル単位で変化させる。
                    half streak=sqrt(SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p*float2(.008,.084)+.09*detail).g);
                    half micro=(detail-.33)*.23+(vein-.35)*.14;
                    half3 bump=normalize(n+half3(micro,.017,.24*(streak-.34))*(1-smoothstep(180,830,d)));
                    half mantle=smoothstep(.235,.592,n.y+.67*(broad-.38)+.57*(vein-.37)+.32*(detail-.38)
                        +.125*(crest-.5)+.09*smoothstep(132,416,w.y));
                    half3 snow=SnowLight(bump,sun,crest,broad);
                    snow*=.826+.23*detail+.18*streak;
                    // 風で固まったきめの細かい雪と稜線に残る淡い残照。
                    snow+=half3(.29,.127,.059)*smoothstep(196,466,w.y)*saturate(n.x+.47)*(.35+.65*crest);
                    snow*=1+.112*sin(p.y*.74+4*broad+3*sin(.012*p.x))*saturate(1-d*.004)*(.32+streak);
                    half3 halfway=normalize(PolarMoon-ray);
                    half shine=saturate(dot(halfway,bump));
                    half crystal=smoothstep(.48,.75,streak)*smoothstep(.26,.7,detail);
                    half rim=pow(1-saturate(dot(-ray,bump)),4);
                    snow+=half3(.62,.85,1)*((.39*pow(shine,48)+.84*crystal*pow(shine,9))*sun+.078*rim);
                    snow+=half3(.034,.119,.113)*(.5+.5*sin(.0038*p.x+.0051*p.y+_Time.y*.11))*rim;
                    // 明るい斜面でも雪紋が白飛びしないようハイライトだけを圧縮。
                    half3 highlights=max(0,snow-.72);
                    snow=min(snow,.72)+highlights/(1+2.64*highlights);
                    half rockLight=saturate(dot(bump,half3(-.344,.411,.844)));
                    half3 rock=lerp(half3(.021,.047,.097),half3(.266,.393,.555),saturate(vein*1.88+detail*.71-.56));
                    rock*=.56+.91*sun*rockLight+.37*crest;
                    rock+=half3(.48,.59,.76)*smoothstep(.465,.76,vein+.24*detail)*.45;
                    rgb=lerp(rock,snow,mantle);
                    if(lake>.015)
                    {
                        half film=smoothstep(.14,.69,lake+.46*(broad-.35)+.3*(detail-.35));
                        float3 plane=normalize(float3((detail-.33)*.036,1,(vein-.32)*.025));
                        float3 mirror=reflect(ray,plane);
                        half fresnel=pow(1-saturate(dot(-ray,plane)),3);
                        half3 ice=lerp(half3(.034,.167,.245)*(.67+detail),LakeReflection(w,mirror),.48+.42*fresnel);
                        ice+=half3(.28,.39,.44)*smoothstep(.43,.82,vein+.24*streak)*(.65-.4*fresnel);
                        rgb=lerp(rgb,ice,film);
                    }
                }
                else
                {
                    half face=saturate(dot(n,half3(-.344,.411,.844)));
                    half3 ice=lerp(half3(.036,.108,.18),half3(.18,.58,.72),saturate(sun*.65+vein*.69+face*.31-.17));
                    ice+=half3(.32,.59,.62)*smoothstep(.41,.77,detail+.43*vein);
                    half3 refl=reflect(ray,n);
                    ice+=.19*Aurora(refl)+half3(.44,.72,.88)*pow(saturate(dot(refl,PolarMoon)),35);
                    rgb=lerp(ice,SnowLight(n,1,.56,broad),smoothstep(.51,.79,i.c.g+n.y*.62+vein*.23));
                }
                half3 fog=lerp(half3(.272,.404,.635),half3(.106,.19,.375),smoothstep(.0,.39,ray.y));
                rgb=lerp(rgb,fog,.51*smoothstep(80,1550,d));
                if(d>1320)
                    rgb=lerp(rgb,PolarSky(ray,Longitude(ray),half3(.044,.083,.24)),smoothstep(1320,2110,d));
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
