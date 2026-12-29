Shader "RaceGame/Stratosphere"
{
    Properties { _MainTex ("Clouds", 2D) = "white" {} _Route ("Route",Float) = 0
        _FlightVista ("Horizon", 2D)="black" {}
    }
    SubShader
    {
        Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
        Pass
        {
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RouteLight.hlsl"
            float _Route;
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            #include "StardockSky.hlsl"
            struct Varyings { float4 clip : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(float4 v : POSITION)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(v.xyz);
                o.dir = v.xyz;
                return o;
            }
            // 天球上の雲海や惑星は残す。地平線付近の雲の立ち上がり、山並み、
            // 水中の光芒を別の距離に置き、上空や真下で投影が伸びる前に元の空に戻す。
            half3 Airscape(half3 base, float3 ray, float lon)
            {
                float y=ray.y;
                float route=_Route;
                half3 outSky=base;
                if(abs(route-3)<.5 || abs(route-19)<.5)
                {
                    float port=step(10,route);
                    float v=.385+.94*y+.00005*(_WorldSpaceCameraPos.y-100);
                    half3 bay=VistaStrip(lon*2+port*.29,v,.42);
                    half3 haze=lerp(half3(.19,.064,.144),half3(.105,.027,.084),port);
                    bay=bay*lerp(half3(.73,.76,.89),half3(.76,.51,.59),port)+haze*exp2(-5*abs(y));
                    half3 zenith=lerp(half3(.027,.016,.094),half3(.017,.006,.049),port);
                    outSky=lerp(bay,zenith,smoothstep(.82,1.02,v));
                }
                else if(abs(route-8)<.5)
                {
                    float v=.486+y*.74+.005*sin(24*ray.x+ray.z*31+_Time.y*.35);
                    half3 reef=VistaStrip(lon*2+.214,v,.5);
                    outSky=lerp(base,reef*half3(.86,.99,1.03)+base*.16,
                        .93*(1-smoothstep(.52,.79,abs(y))));
                }
                else if(abs(route-2)<.5)
                {
                    half3 polar=base*.53+StarMist(ray,lon+.59)*half3(.18,.32,.48);
                    outSky=lerp(half3(.35,.47,.76),polar,smoothstep(-.02,.26,y));
                    float moon=length(ray-normalize(float3(-.41,.265,1)));
                    outSky+=half3(.64,.84,1)*(.27*exp2(-15*moon)+1.34*(1-smoothstep(.046,.048,moon)));
                }
                else if(abs(route-4)<.5 || abs(route-17)<.5 || abs(route-18)<.5 || abs(route-24)<.5)
                {
                    float v=.315+.87*y+min(.085,_WorldSpaceCameraPos.y*.00013);
                    half3 peaks=VistaStrip(lon*2+.017*route,v,.38);
                    half fade=smoothstep(-.2,.03,v)*(1-smoothstep(.79,1.03,v));
                    outSky=lerp(base,peaks,fade*(abs(route-18)<.5?.91:.66));
                }
                else if(abs(route-5)>.5 && abs(route-7)>.5 && abs(route-22)>.5 && route<26.5)
                {
                    bool coast=abs(route-6)<.5 || abs(route-14)<.5 || abs(route-16)<.5;
                    float v=(coast?.37:.413)+y*(coast?1.06:.86);
                    half3 cloud=VistaStrip(lon*2+.177*route,v,.49);
                    half shade=dot(cloud,half3(.44,.42,.14));
                    half mixSky=smoothstep(coast?.26:.356,coast?.34:.436,v)*(1-smoothstep(.86,1,v));
                    bool lowSun=abs(route-1)<.5 || abs(route-13)<.5 || abs(route-15)<.5 || route>19.5;
                    if(abs(route-23)<.5 || abs(route-10)<.5)
                    {
                        half3 storm=lerp(half3(.011,.019,.063),half3(.28,.34,.5),shade*shade);
                        if(route<11) storm=storm*half3(.91,.52,.52)+half3(.096,.03,.014);
                        outSky=lerp(base,storm,.73*mixSky);
                    }
                    else if(lowSun)
                    {
                        // 夕景は空の既存色から雲の暗部と逆光色を作る。太陽の芯を消さない。
                        half pink=(abs(route-15)<.5 || route>25.5)?1:0;
                        half3 top=lerp(half3(.9,.49,.215),half3(.982,.535,.681),pink);
                        half3 sunset=lerp(base*.53+half3(.056,.026,.097),top,shade);
                        outSky=lerp(base,sunset,.88*mixSky)+max(0,base-.75)*mixSky;
                    }
                    else
                    {
                        half sunlight=saturate((base.r-.79)*4);
                        outSky=lerp(base,cloud,lerp(coast?.9:.71,.03,sunlight)*mixSky);
                    }
                }
                if(route<2.5 || abs(route-15)<.5 || abs(route-23)<.5 || abs(route-26)<.5)
                {
                    // Broken sunlight above the cloud bank. Keep changes off the HUD and the gate meshes.
                    half height=smoothstep(-.12,.33,y);
                    half value=dot(outSky,half3(.23,.64,.13));
                    half silver=smoothstep(.4,.91,value)*(1-smoothstep(.9,1.18,value));
                    if(abs(route-2)<.5)
                    {
                        float t=_Time.y*.11;
                        float bend=ray.x*5+t;
                        float band=y-.17-.067*sin(bend)-.053*cos(ray.z*9+.6*t);
                        half veil=smoothstep(-.027,.012,band)*exp2(-9*max(0,band));
                        half curtain=.69+.19*sin(37*ray.x+14*ray.z+t)+.12*cos(116*ray.x-9*ray.z+t);
                        half fold=exp2(-32*abs(band-.07-.055*sin(bend*2)));
                        outSky+=lerp(half3(.014,.89,.52),half3(.31,.076,.69),smoothstep(.01,.19,band))*
                                (veil+.43*fold)*curtain*smoothstep(.03,.18,y);
                    }
                    else if(abs(route-23)<.5)
                    {
                        outSky=outSky*half3(.68,.74,.95)+half3(.14,.21,.42)*silver;
                    }
                    else
                    {
                        half3 tint=route<.5 ? half3(.83,.9,1) : half3(1,.65,.46);
                        outSky*=.82+.19*smoothstep(.08,.77,value);
                        outSky+=tint*(.104*silver+.038*(1-height)*height);
                    }
                }
                return outSky;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.dir);
                if(_Route>27.5 && _Route<28.5) return half4(DesertSky(n),1);
                // 背面の経度境界で雲を短くクロスフェードする
                float u = atan2(n.x, n.z) * 0.15915494 + 0.5;
                float v = asin(clamp(n.y,-1.0,1.0)) * 0.31830989 + 0.53;
                half3 a = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,float2(0.01+u*0.94,v),0).rgb;
                half3 b = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,float2(0.95+u*0.94,v),0).rgb;
                half3 clouds=lerp(b,a,smoothstep(0.0,0.046,u));
                if(_Route>28.5)
                {
                    float y=.292+n.y*1.18+min(.081,_WorldSpaceCameraPos.y*.00021);
                    half3 panorama=VistaStrip(u*2+.106,y,.25);
                    half3 night=lerp(panorama*1.14,half3(.002,.004,.022),smoothstep(.87,1.1,y));
                    float d=length(n-normalize(float3(.32,.194,1)));
                    half moon=1-smoothstep(.034,.036,d);
                    night+=half3(.57,.78,1)*(.18*exp(-d*15)+moon*(.66+.33*clouds.r));
                    return half4(night,1);
                }
                half3 rgb=clouds;
                if(abs(_Route-21)<.5 || abs(_Route-11)<.5) rgb=StardockSky(n,clouds);
                else if(abs(_Route-12)<.5) rgb=MeteorSky(n,clouds);
                else rgb=Airscape(RouteSky(clouds,n,_Route),n,u);
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
