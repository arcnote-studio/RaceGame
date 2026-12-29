Shader "RaceGame/SlipTube"
{
    Properties { _Flux ("Spiral", Float) = 0
        _Rail ("Rail",Vector) = (.055,.85,1.25,1)
        _HullPanels ("Cladding", 2D)="gray" {}
    }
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
            #include "RouteLight.hlsl"
            half4 _Rail;
            float _Route;
            float _Flux;
            struct Input { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; half3 n:TEXCOORD2; };
            Varyings vert(Input i)
            {
                Varyings o;
                o.world=TransformObjectToWorld(i.p.xyz);
                o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(i.n);
                o.uv=i.uv;
                return o;
            }
            float seam(float x, float width)
            {
                float dx = clamp(fwidth(x)*.65,.0002,.44);
                return (1-smoothstep(width-dx,width+dx,abs(frac(x+.5)-.5)))*saturate(width*2/dx);
            }
            half4 frag(Varyings i) : SV_Target
            {
                float u=i.uv.x, s=i.uv.y;
                float z=s/36;
                if(_Flux>.5) u+=.058*sin(s*.0037);
                float az = u * 32;
                float2 tile = floor(float2(az,s/9));
                half3 alloy=lerp(half3(.016,.043,.091),half3(.05,.127,.213),.5+.5*cos(6.283*u*4));
                alloy *= .83+.28*frac(tile.x*.726+tile.y*.317);
                alloy *= 1-.64*max(seam(az,.012),seam(s/9,.012));
                alloy += .028*max(seam(az-.02,.006),seam(s/9-.023,.005));
                float3 toEye=_WorldSpaceCameraPos.xyz-i.world;
                float dist=length(toEye);
                half facing=dot(i.n,toEye/max(.01,dist));
                half grazing=1-abs(facing);
                float2 plate=float2(u*12,s/26);
                half3 panels=SAMPLE_TEXTURE2D(_HullPanels,sampler_HullPanels,plate).rgb;
                if(facing<0)
                {
                    // 遠くから見える外側。進入方向を示す内側のレールとは明るさを変える。
                    half3 mist=_Route<.5?half3(.56,.81,.98):(_Route<1.5?half3(.91,.46,.32):
                        (_Route<2.5?half3(.18,.17,.36):Horizon(_Route)));
                    half rim=saturate(.48-.52*i.n.y);
                    half3 skin=(panels+.045)*lerp(half3(.18,.25,.37),mist+.28,rim);
                    half band=seam(z*.25,.041);
                    skin*=1-.67*band;
                    skin+=_Rail.rgb*(.42*seam(z*.25,.006)+.13*seam(az*.25,.008));
                    return half4(lerp(skin,mist,smoothstep(370,2200,dist)),1);
                }
                alloy*=.42+panels*2.68;
                alloy+=max(0,panels-.46)*(.18+.37*grazing);
                half strip = seam(u*8,.013);
                half ribs = seam(z,.028);
                half3 col=alloy*(1-.73*max(ribs,strip));
                float t = abs(frac(z+.5)-.5);
                float r = abs(frac(u*8+.5)-.5);
                col+=half3(.002,.19,.27)*(exp2(-33*t)+exp2(-28*r));
                col+=_Rail.rgb*(seam(z,.009)+seam(u*8,.004)*.8);
                col+=half3(1,.28,.028)*seam(u*8-.5,.022)*seam(z-.075,.028);
                col+=half3(.012,.14,.24)*seam(z+u*4-_Time.y*.44,.006);
                if(_Flux>.5)
                {
                    half phase=.5+.5*sin(s*.0028);
                    half3 spectrum=lerp(half3(.015,.9,1.2),half3(.98,.16,.75),phase);
                    float twist=u*4+.11*sin(s*.0041);
                    col+=spectrum*(seam(twist,.009)+.48*seam(twist+.037,.003))*.77;
                    col+=spectrum*.12*exp2(-15*abs(frac(twist+.5)-.5));
                    col+=spectrum*seam(z/6,.007)*(.18+.41*seam(u*16,.42));
                }
                // 継ぎ目の両側に間接光。長い区間では頭上の照明がまとまって流れる。
                half band=seam(z*.125,.038);
                half flank=seam(u*16-.5,.336);
                half pool=exp2(-26*abs(frac(z*.125+.5)-.5));
                half groove=seam(z*.125,.055);
                col*=1-.51*groove;
                col+=_Rail.rgb*(.135*exp2(-13*r)+.19*exp2(-18*t))*(.52+1.8*panels);
                col+=half3(.61,.845,1)*flank*(band*.7+.16*pool);
                col+=half3(.27,.47,.71)*pool*panels*grazing;
                col+=half3(.98,.48,.09)*seam(z*.125-.045,.004)*seam(u*16,.316);
                if(abs(_Route-19)<.5)
                {
                    // Paired runs of recessed lights curl along the tunnel, leaving
                    // the dark centre clear for the actual boost gates and opponents.
                    float helix=4*u+.18*sin(s*.011);
                    float edge=abs(frac(helix+.5)-.5);
                    float lead=frac(s/144-_Time.y*.39);
                    half pulse=.32+.68*smoothstep(.12,.84,lead)*(1-smoothstep(.84,1,lead));
                    half3 glow=lerp(half3(.012,.63,1),half3(1,.064,.019),.5+.5*cos(3.141593*helix));
                    col=col*half3(.54,.43,.80)+half3(.019,.004,.014);
                    half ledLine=seam(helix,.012)*seam(s/18,.414);
                    col+=glow*(ledLine*(.63+1.7*pulse)+exp2(-11*edge)*(.18+.44*pulse)*(.5+panels*2.9));
                    col+=half3(.97,.29,.072)*seam(z*.25-.032,.006)*seam(az*.5,.27);
                }
                col=lerp(col,half3(.072,.215,.39),smoothstep(330,1340,dist));
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
