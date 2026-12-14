Shader "RaceGame/Stratosphere"
{
    Properties { _MainTex ("Clouds", 2D) = "white" {} _Route ("Route",Float) = 0 }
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
            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.dir);
                // 背面の経度境界で雲を短くクロスフェードする
                float u = atan2(n.x, n.z) * 0.15915494 + 0.5;
                float v = asin(clamp(n.y,-1.0,1.0)) * 0.31830989 + 0.53;
                half3 a = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,float2(0.01+u*0.94,v),0).rgb;
                half3 b = SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,float2(0.95+u*0.94,v),0).rgb;
                half3 clouds=lerp(b,a,smoothstep(0.0,0.046,u));
                if(_Route>12.5) return half4(abs(_Route-21)<.5?StardockSky(n,clouds):RouteSky(clouds,n,_Route),1);
                if(_Route>11.5) return half4(MeteorSky(n,clouds),1);
                if(_Route>10.5) return half4(StardockSky(n,clouds),1);
                return half4(RouteSky(clouds,n,_Route),1);
            }
            ENDHLSL
        }
    }
}
