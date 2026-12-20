Shader "RaceGame/NightBase"
{
    Properties { _HullPanels ("Metal",2D)="gray"{} }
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
            struct V { float4 p:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; half4 tint:COLOR; };
            V vert(float4 p:POSITION,half3 n:NORMAL,half4 tint:COLOR)
            {
                V o;
                o.world=TransformObjectToWorld(p.xyz);
                o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(n);
                o.tint=tint;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float3 eye=_WorldSpaceCameraPos.xyz-i.world;
                float d=length(eye);
                half3 v=eye/max(.001,d);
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
                    // 灯火管制中の管制室。横一列のガラスに細い縦桟を落とす。
                    float2 cell=float2((i.world.x+i.world.z)*.16,i.world.y*.24);
                    half glass=step(.097,frac(cell.x))*step(.12,frac(cell.y));
                    half lit=frac(sin(dot(floor(cell),float2(13.45,31.17)))*1421.52);
                    rgb=half3(.004,.01,.026)+color*(.05+.46*lit)*glass+edge*.028;
                }
                else if(kind>.34)
                {
                    // 駐機場の継ぎ目、横風に流れた雨の濡れ色。
                    float2 grid=abs(frac((i.world.xz+float2(8,2))*.041)-.5);
                    half seam=smoothstep(.002,.009,min(grid.x,grid.y));
                    rgb=rgb*(.6+.4*seam)+half3(.05,.079,.13)*edge*edge*(.2+panel.b);
                }
                if(kind<.6) rgb*=half3(.115,.148,.218);
                half fade=smoothstep(201,1910,d);
                return half4(lerp(rgb,half3(.018,.032,.084),fade),1);
            }
            ENDHLSL
        }
    }
}
