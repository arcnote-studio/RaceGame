Shader "RaceGame/CrystalImage"
{
    Properties
    {
        _MirrorPlane("Normal",Vector)=(0,0,1,0)
        _Strength("Visibility",Float)=0
        _Paint("Livery",Color)=(1,1,1,1)
        _Panel("Panel",Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _MirrorPlane;
                half4 _Paint,_Panel;
                float _Strength;
            CBUFFER_END
            struct V { float4 p:SV_POSITION; half3 c:COLOR; };
            V vert(float4 vertex:POSITION,float3 normal:NORMAL,half4 col:COLOR)
            {
                V o;
                float3 face=_MirrorPlane.xyz;
                float3 center=TransformObjectToWorld(float3(0,0,0));
                float3 v=reflect(TransformObjectToWorldDir(vertex.xyz,false),face);
                float3 axis=normalize(_WorldSpaceCameraPos.xyz-center);
                // 反射した機影を結晶の面上へ投影し、翼端が面の奥に隠れるのを避ける。
                v-=axis*dot(v,face)/max(.1,dot(axis,face));
                o.p=TransformWorldToHClip(center+v+face*.17);
                half3 n=reflect(TransformObjectToWorldNormal(normal),face);
                half3 paint=col.rgb*col.rgb*(col.a<.1 ? _Paint.rgb : col.a<.33 ? _Panel.rgb : half3(1,1,1));
                half brightness=.41+.8*abs(dot(n,half3(.32,.88,.35)));
                o.c=half3(.08,.19,.34)+paint*half3(.6,.84,1)*brightness;
                return o;
            }
            half4 frag(V i):SV_Target { return half4(i.c,.82h*_Strength); }
            ENDHLSL
        }
    }
}
