Shader "RaceGame/RaceGem"
{
    Properties { _Gem ("Facet",Color) = (0,1,1,1) }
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
            half4 _Gem;
            struct V { float4 p:SV_POSITION; float3 normal:TEXCOORD0; float3 view:TEXCOORD1; half edge:TEXCOORD2; };
            V vert(float4 v:POSITION,float3 n:NORMAL,half4 c:COLOR)
            {
                V o;
                float d=distance(TransformObjectToWorld(float3(0,0,0)),_WorldSpaceCameraPos.xyz);
                // 射程内の遠近差を抑え、色だけに頼らずシルエットで得点を読めるようにする。
                float3 p=TransformObjectToWorld(v.xyz*clamp(d/186,1,3.8));
                o.p=TransformWorldToHClip(p);
                o.normal=TransformObjectToWorldNormal(n);
                o.view=_WorldSpaceCameraPos.xyz-p;
                o.edge=c.a;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                clip(810-length(i.view));
                float3 v=normalize(i.view), n=normalize(i.normal);
                float rim=pow(1-abs(dot(n,v)),3);
                float gleam=abs(dot(reflect(-v,n),normalize(float3(.32,.89,.25))));
                half3 c=_Gem.rgb*(.46+.65*abs(n.y)+.62*gleam);
                c+=half3(.78,.9,1)*(.36*rim+pow(gleam,14)*1.25);
                c+=_Gem.rgb*pow(1-abs(n.y),5)*.5;
                if(i.edge>.94) c+=.57;
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
