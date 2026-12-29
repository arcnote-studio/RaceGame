Shader "RaceGame/NightBase"
{
    Properties
    {
        _HullPanels ("Metal",2D)="gray"{}
        _FlightVista ("Airfield",2D)="black"{}
        _BlastDoor ("Hangar",2D)="gray"{}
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
            #include "FlightVista.hlsl"
            TEXTURE2D(_BlastDoor); SAMPLER(sampler_BlastDoor);
            struct V { float4 p:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; half4 tint:COLOR; float2 uv:TEXCOORD2; };
            V vert(float4 p:POSITION,half3 n:NORMAL,half4 tint:COLOR,float2 uv:TEXCOORD0)
            {
                V o;
                o.world=TransformObjectToWorld(p.xyz);
                o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(n);
                o.tint=tint;
                o.uv=uv;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float3 eye=_WorldSpaceCameraPos.xyz-i.world;
                float d=length(eye);
                float3 v=eye/max(.001,d);
                half3 n=i.n;
                half kind=i.tint.a;
                float2 uv=PanelUV(i.world,n);
                half3 panel=SAMPLE_TEXTURE2D(_HullPanels,sampler_HullPanels,uv*.019).rgb;
                half3 color=i.tint.rgb;
                half key=saturate(dot(n,normalize(half3(.32,.64,.52))));
                half edge=1-saturate(abs(dot(v,n)));
                half3 light=half3(.28,.35,.56)+key*half3(.41,.54,.69);
                half3 reflected=reflect(-v,n);
                half gleam=pow(saturate(dot(reflected,normalize(half3(.32,.194,1)))),58);
                half3 rgb=color*light*(.54+.87*panel)+half3(.17,.39,.63)*gleam;
                rgb+=half3(.025,.059,.108)*edge*edge;
                if(kind>.9)
                {
                    rgb=color*color*1.52;
                }
                else if(kind>.6)
                {
                    float2 cell=float2((i.world.x+i.world.z)*.16,i.world.y*.24);
                    half glass=step(.097,frac(cell.x))*step(.12,frac(cell.y));
                    half lit=frac(sin(dot(floor(cell),float2(13.45,31.17)))*1421.52);
                    rgb=half3(.004,.01,.026)+color*(.06+.53*lit)*glass+edge*.028;
                }
                else if(kind>.34)
                {
                    // 濡れた駐機場。遠景の映り込みと滑走路の灯列は別々に路面の凹凸で崩す。
                    float2 grid=abs(frac((i.world.xz+float2(8,2))*.041)-.5);
                    half seam=smoothstep(.002,.009,min(grid.x,grid.y));
                    half ripple=SAMPLE_TEXTURE2D(_HullPanels,sampler_HullPanels,i.world.xz*float2(.056,.14)).r;
                    half water=saturate(.21+panel.r*.74+ripple*.6);
                    float y=.275+abs(v.y)*.68+(ripple-.2)*.12;
                    half3 sky=VistaStrip(Longitude(-v)*2+.106,y,2.3);
                    rgb=rgb*(.54+.46*seam)*half3(.074,.112,.155);
                    rgb+=sky*water*(.01+.45*edge*edge);
                    if(kind<.42)
                    {
                        float x=abs(i.uv.x);
                        float lightDistance=abs(x-89+(ripple-.2)*6);
                        float gap=abs(frac(i.uv.y)-.5);
                        half3 lights=lerp(half3(.015,.47,1),half3(1,.34,.034),step(frac(i.uv.y*.2),.2));
                        half falloff=exp2(-lightDistance*.225-gap*4);
                        half spill=exp2(-abs(x-68)*.11-gap*3);
                        half streak=exp2(-abs(x-89+(ripple-.25)*12)*.47-gap*1.9);
                        rgb+=water*lights*(falloff*1.17+spill*.21+streak*(.23+.77*edge));
                        rgb+=half3(.19,.37,.62)*water*gleam*(.13+.44*ripple);
                        rgb+=half3(.051,.058,.074)*water*exp2(-abs(x-39)*.086-gap);
                    }
                }
                else if(kind>.18)
                {
                    half3 door=SAMPLE_TEXTURE2D(_BlastDoor,sampler_BlastDoor,i.uv).rgb;
                    half sill=exp2(-13*abs(i.uv.y-.94));
                    half frame=exp2(-29*min(abs(i.uv.x),abs(1-i.uv.x)));
                    rgb=door*half3(.62,.81,1.15)+door*door*.63;
                    rgb+=half3(.22,.54,.92)*(sill+.41*frame)*(.21+door);
                }
                else
                {
                    rgb*=half3(.105,.164,.268);
                    rgb+=panel*half3(.013,.024,.036)+half3(.034,.08,.13)*edge*edge*key;
                }
                half fade=smoothstep(185,1840,d);
                half3 fog=half3(.018,.032,.084);
                if(d>760)
                {
                    float y=.292-v.y*1.18+min(.081,_WorldSpaceCameraPos.y*.00021);
                    half3 distant=VistaStrip(Longitude(-v)*2+.106,max(.018,y),.65);
                    fog=lerp(fog,distant*1.1,smoothstep(760,1850,d));
                }
                return half4(lerp(rgb,fog,fade),1);
            }
            ENDHLSL
        }
    }
}
