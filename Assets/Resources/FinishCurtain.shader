Shader "RaceGame/FinishCurtain"
{
    Properties
    {
        _Opening ("Half size, power and reciprocal",Vector)=(170,95,8,.125)
        _Approach ("Opacity, final lap, distance",Vector)=(1,0,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-2" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Opening, _Approach;
            CBUFFER_END

            struct V { float4 pos:SV_POSITION; float2 xy:TEXCOORD0; };
            V vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.xy=uv*2-1;
                return o;
            }

            half4 frag(V i):SV_Target
            {
                // Match Track.BoundsRatio, including the rounded streets and the oval undersea tunnel.
                float2 q=pow(max(abs(i.xy),.0001),_Opening.zz);
                float r=pow(max(q.x+q.y,1e-20),_Opening.w);
                float aa=max(.001,fwidth(r));
                float mask=1-smoothstep(1-aa,1,r);
                float rim=1-smoothstep(.003,.023+aa,abs(r-.976));
                float border=smoothstep(.65,.90,r);
                float haze=smoothstep(.48,1,r);

                // Square checks stay still while a soft ribbon of light travels across them.
                // Cap the column count on the low, wide HIGHRISE finish.
                float2 tile=i.xy*_Opening.xy*min(7/_Opening.y,18/_Opening.x);
                float2 cell=frac(tile*.5);
                float2 fw=max(.0001,fwidth(tile)*.25);
                float2 alternate=smoothstep(.5-fw,.5+fw,cell)
                    +.5*(1-smoothstep(0,fw,cell))-.5*smoothstep(1-fw,1,cell);
                float check=alternate.x+alternate.y-2*alternate.x*alternate.y;
                float time=_Time.y;
                float sweep=frac(.51*i.xy.x+.13*i.xy.y+.042*sin(6*i.xy.y+time)-time*.34);
                float shimmer=1-smoothstep(.00,.16,abs(sweep-.5));
                float threads=.5+.5*sin(tile.x*4.5+1.3*sin(time+i.xy.y*3)-time*1.7);
                float light=(.45+.55*threads)*(.32+shimmer);

                half3 shade=lerp(half3(.002,.085,.29),half3(.94,.405,.002),_Approach.y);
                half3 glow=lerp(half3(.015,.81,1),half3(1,.62,.012),_Approach.y);
                half3 pearl=lerp(glow,half3(1,1,1),.78);
                half3 tint=lerp(shade,pearl,check);
                float farWeight=.44+.56*_Approach.z;
                float alpha=(.19+.11*haze+(.26+.15*_Approach.y)*border+.08*light)*farWeight;
                float energy=(.035+.12*haze+.11*light+.10*border)*farWeight;
                half3 rgb=tint*alpha+glow*energy;
                rgb=lerp(rgb,glow*1.42+.40,rim*.87*farWeight);
                return half4(rgb,alpha)*(_Approach.x*mask);
            }
            ENDHLSL
        }
    }
}
