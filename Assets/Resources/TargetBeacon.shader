Shader "RaceGame/TargetBeacon"
{
    Properties
    {
        _MainTex ("Pilot atlas",2D)="white" {}
        _Flash ("Flash",Float)=0
        _Gold ("Premium",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Flash, _Gold;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float fade:TEXCOORD1; };
            V vert(float4 p:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                float3 center=TransformObjectToWorld(float3(0,0,0));
                float d=distance(_WorldSpaceCameraPos.xyz,center);
                float3 camera=TransformWorldToView(center);
                camera.xy+=p.xy*length(TransformObjectToWorldDir(float3(1,0,0),false))*clamp(d/200,1,2.0);
                o.pos=mul(UNITY_MATRIX_P,float4(camera,1));
                o.uv=(float2(824,441-390*_Flash)+uv*382)/1254;
                o.fade=1-smoothstep(510,800,d);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                if (_Flash>.5)
                {
                    c.rgb=half3(1,.32+.64*c.r,.1+.68*c.r);
                    c.a*=.8;
                }
                if(_Gold>.5) c.rgb=lerp(half3(1,.36,.003),half3(1,1,.48),max(c.r,c.g));
                c.a*=i.fade;
                return c;
            }
            ENDHLSL
        }
    }
}
