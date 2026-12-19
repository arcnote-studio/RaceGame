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
        // 進路標識 (Transparent-40) が反射像の手前に出るようにする。
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CrystalSheen.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _MirrorPlane, _CrystalSweep;
                half4 _Paint,_Panel;
                float _Strength;
            CBUFFER_END
            struct V { float4 p:SV_POSITION; half3 c:COLOR; float3 offset:TEXCOORD0; };
            V vert(float4 vertex:POSITION,float3 normal:NORMAL,half4 col:COLOR)
            {
                V o;
                float3 face=_MirrorPlane.xyz;
                float3 center=TransformObjectToWorld(float3(0,0,0));
                float3 v=reflect(TransformObjectToWorldDir(vertex.xyz,false),face);
                o.p=TransformWorldToHClip(center+v);
                o.offset=v*_MirrorPlane.w;
                half3 n=reflect(TransformObjectToWorldNormal(normal),face);
                half3 paint=col.rgb*col.rgb*(col.a<.1 ? _Paint.rgb : col.a<.33 ? _Panel.rgb : half3(1,1,1));
                half brightness=.23+.82*abs(dot(n,half3(.32,.88,.35)));
                o.c=half3(.026,.087,.19)+paint*half3(.53,.85,1)*brightness;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                return half4(i.c+CrystalSheen(i.offset,_CrystalSweep,1),_Strength*.91);
            }
            ENDHLSL
        }
    }
}
