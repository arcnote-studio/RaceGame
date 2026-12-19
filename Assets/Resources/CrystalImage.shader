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
                o.p=TransformWorldToHClip(center+v);
                half3 n=reflect(TransformObjectToWorldNormal(normal),face);
                half3 paint=col.rgb*col.rgb*(col.a<.1 ? _Paint.rgb : col.a<.33 ? _Panel.rgb : half3(1,1,1));
                half brightness=.23+.82*abs(dot(n,half3(.32,.88,.35)));
                half gleam=saturate(1-abs(dot(vertex.xyz,float3(.17,.06,.05))+_Strength*.48-.5)*4);
                o.c=half3(.025,.083,.17)+paint*half3(.62,.89,1)*brightness
                    +half3(.09,.23,.36)*gleam*gleam;
                return o;
            }
            half4 frag(V i):SV_Target { return half4(i.c,_Strength); }
            ENDHLSL
        }
    }
}
