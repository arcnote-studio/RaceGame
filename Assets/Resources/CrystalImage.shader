Shader "RaceGame/CrystalImage"
{
    Properties
    {
        _MirrorPlane("Normal",Vector)=(0,0,1,0)
        _MirrorRange("Haze distance",Float)=550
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
                float4 _MirrorPlane, _Edges[6];
                half4 _Paint,_Panel;
                float _MirrorRange;
            CBUFFER_END
            struct V { float4 p:SV_POSITION; half3 c:COLOR; float3 ray:TEXCOORD0; };
            V vert(float4 vertex:POSITION,float3 normal:NORMAL,half4 col:COLOR)
            {
                V o;
                float3 face=_MirrorPlane.xyz;
                float3 center=TransformObjectToWorld(float3(0,0,0));
                float3 v=reflect(TransformObjectToWorldDir(vertex.xyz,false),face);
                o.p=TransformWorldToHClip(center+v);
                o.ray=(center-_WorldSpaceCameraPos)+v;
                half3 n=reflect(TransformObjectToWorldNormal(normal),face);
                half3 paint=col.rgb*col.rgb*(col.a<.1 ? _Paint.rgb : col.a<.33 ? _Panel.rgb : half3(1,1,1));
                half brightness=.23+.82*abs(dot(n,half3(.32,.88,.35)));
                o.c=half3(.026,.087,.19)+paint*half3(.53,.85,1)*brightness;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                // 実際の結晶面に視線を戻し、面の六辺から出た部分だけを切る。
                float d=dot(_MirrorPlane.xyz,i.ray);
                float t=-dot(_MirrorPlane,float4(_WorldSpaceCameraPos,1))/min(d,-.0001);
                float4 hit=float4(_WorldSpaceCameraPos+t*i.ray,1);
                float edge=dot(_Edges[0],hit);
                [unroll] for(int k=1;k<6;k++) edge=min(edge,dot(_Edges[k],hit));
                clip(edge);
                half3 reflected=reflect(normalize(i.ray),_MirrorPlane.xyz);
                half shard=CrystalSheen(hit.xyz,reflected);
                half3 glint=half3(.05,.18,.32)*pow(saturate(1-shard),25);
                half visibility=1-smoothstep(_MirrorRange*.7,_MirrorRange,length(t*i.ray));
                return half4(i.c+glint,.92*visibility);
            }
            ENDHLSL
        }
    }
}
