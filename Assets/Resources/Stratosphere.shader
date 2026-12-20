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
                else if(abs(route-2)<.5) outSky=base+StarMist(ray,lon+.59)*.64*smoothstep(-.02,.2,y);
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
                    half3 sky=RouteSky(clouds,n,_Route);
                    half3 nightCloud=VistaStrip(u,.38+n.y*.89,.7);
                    sky=lerp(sky,sky*.52+half3(.036,.048,.118)*nightCloud*nightCloud,
                        1-smoothstep(.17,.62,abs(n.y)));
                    sky=lerp(Horizon(_Route),sky,smoothstep(-.15,.028,n.y));
                    float d=length(n-normalize(float3(.32,.194,1)));
                    half moon=1-smoothstep(.038,.041,d);
                    sky+=half3(.54,.77,.98)*(.3*exp(-d*11)+moon*(.74+.3*clouds.r));
                    float3 cell=floor(n*618);
                    half star=step(.997,frac(sin(dot(cell,float3(67.3,193.9,31.5)))*415.7));
                    return half4(sky+star*smoothstep(.15,.5,n.y)*.48,1);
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
