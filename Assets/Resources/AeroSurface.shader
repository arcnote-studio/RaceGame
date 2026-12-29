Shader "RaceGame/AeroSurface"
{
    Properties
    {
        _Route ("Route",Float) = 0
        _Facility ("Course structure",Float) = 0
        _Tint ("Livery",Color) = (1,0.04,0.01,1)
        _PanelTint ("Hull panels",Vector) = (1,1,1,1)
        _Tower ("Searchlight", Vector) = (0,0,0,0)
        _Cone ("Light direction", Vector) = (0,0,0,0)
        _SkyLight ("Sky light",Vector) = (0,0,0,0)
        _GroundLight ("Bounce",Vector) = (0,0,0,0)
        _Cover ("Inside tube",Range(0,1)) = 0
        _ImpactHeat ("Weapon impact", Float) = 0
        _CavernShade ("Crystal cavern", Range(0,1)) = 0
        _Clouds ("Reflections",2D) = "white" {}
        _FlightVista ("Horizon", 2D)="black" {}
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
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _PanelTint, _SkyLight, _GroundLight;
                float _Cover;
                float4 _Tower, _Cone;
                float _Route, _Facility, _ImpactHeat, _CavernShade;
            CBUFFER_END
            struct Input { float4 p:POSITION; float3 n:NORMAL; half4 col:COLOR; };
            struct Varyings { float4 p:SV_POSITION; float3 local:TEXCOORD2; float3 pos:TEXCOORD0; half3 n:TEXCOORD1; half4 col:COLOR; };
            Varyings vert(Input v)
            {
                Varyings o;
                o.local = v.p.xyz;
                o.pos = TransformObjectToWorld(v.p.xyz);
                o.p = TransformWorldToHClip(o.pos);
                o.n = TransformObjectToWorldNormal(v.n);
                o.col = v.col;
                if (v.col.a > .14h && v.col.a < .17h) o.col.rgb *= _PanelTint.rgb;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.n);
                float3 viewVec = _WorldSpaceCameraPos.xyz - i.pos;
                float d = length(viewVec);
                half3 v = viewVec/max(0.001,d);
                n = dot(n,v)<0 ? -n : n;
                half3 l = normalize(half3(-0.67,0.71,0.28));
                half3 h = normalize(v+l);
                half rim = pow(1-saturate(dot(v,n)),3);
                half3 reflection = reflect(-v,n);
                half3 paint = i.col.rgb * i.col.rgb;
                half mode = i.col.a;
                // 頂点のアルファは材質番号。塗装・着色・ガラス・発光を一つのメッシュにまとめる。
                if (mode<0.1) paint *= _Tint.rgb;
                half3 light = lerp(half3(.19,.26,.43),half3(.59,.73,.94),n.y*.5+.5);
                half nl = saturate(dot(n,l));
                half nh = saturate(dot(n,h));
                half3 rgb = paint*(light+nl*half3(.86,.78,.66));
                if (mode<.55)
                {
                    half3 env = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,reflection.xy*half2(.3,.42)+half2(.5,.545)).rgb;
                    half glass = step(.33,mode);
                    rgb = lerp(rgb,env*half3(.30,.42,.69),glass*.21+rim*.43);
                    rgb += half3(1,.95,.84)*pow(nh,100)*1.5 + pow(nh,13)*.085;
                    rgb += rim*half3(.27,.47,.76)+smoothstep(.76,.82,reflection.y)*.09;
                }
                if (_Facility>.5 && mode<.85)
                {
                    // 競技施設だけに塗装の継ぎ目を加える。回転する風車の羽根にも追従。
                    float3 normalOS=TransformWorldToObjectDir(n);
                    float2 coord=PanelUV(i.local,normalOS);
                    half3 clad=Cladding(rgb,coord/24,rim);
                    half shine=pow(saturate(dot(reflection,normalize(float3(-.48,.46,.81)))),28);
                    rgb=lerp(rgb,clad,.81)+half3(.63,.48,.29)*shine+.043*rim;
                    if(abs(_Route-3)<.5 || abs(_Route-19)<.5)
                        rgb=rgb*half3(.54,.53,.78)+half3(.044,.09,.19)*rim;
                    if(_Route<2.5 || abs(_Route-5)<.5 || abs(_Route-11)<.5 ||
                       abs(_Route-12)<.5 || abs(_Route-21)<.5 || abs(_Route-27)<.5)
                    {
                        // A cool shadow side and a narrow glancing reflection on the gantries.
                        half edge=pow(1-saturate(dot(n,v)),2);
                        half3 fill=_Route<1.5 ? half3(.44,.61,.89) : half3(.18,.39,.88);
                        rgb=rgb*(.63+.42*nl)+fill*(.053+.17*edge);
                        rgb+=half3(.89,.55,.33)*saturate(nl-.5)*(.15+.39*edge);
                    }
                    if(_Route<2.5 && i.pos.y<50)
                        rgb*=.82+.18*nl;
                }
                if (mode>.85) rgb = paint*1.65;
                half haze = smoothstep(110.0,1560.0,d);
                half cloud = smoothstep(0.0,195.0,-i.pos.y);
                half3 hazeColor = _Route<.5 ? half3(.34,.59,.89) :
                    (_Route<1.5 ? half3(.84,.38,.22) : half3(.13,.16,.36));
                if(abs(_Route-2)<.5) { cloud=0; hazeColor=half3(.35,.47,.76); }
                if (mode<.85)
                    rgb *= _Route<.5 ? half3(1,1,1) : (_Route<1.5 ? half3(1.08,.81,.71) : half3(.67,.72,1.03));
                if (_Route>2.5)
                {
                    hazeColor=Horizon(_Route);
                    cloud=(_Route>4.5 && _Route<5.5) ? cloud:0;
                    if(mode<.85) rgb*= _Route<3.5 ? half3(1.37,1.12,1) : half3(1.39,1.39,.95);
                }
                if(_Route>6.5 && _Route<8.5)
                {
                    if (mode>.55 && mode<.85) rgb*=_Route>7.5 ? half3(.61,.91,1.04):half3(.79,.64,1.01);
                    haze=smoothstep(113,976,d);
                }
                if (abs(_Route-19)<.5 && _Facility<.5 && mode<.85)
                {
                    // Cool light from the sky, warm signs below. Sweep the highlight
                    // across the canopy and the banks of the wings as the ship rolls.
                    float lane=dot(i.pos.xz,float2(.014,.023))+reflection.z*1.93+reflection.x*.85;
                    float stripe=abs(frac(lane+.5)-.5);
                    half3 sign=lerp(half3(.016,.65,1),half3(1,.035,.103),
                        smoothstep(-.7,.7,sin(lane*2.73+reflection.x*3)));
                    half glass=step(.33,mode)*(1-step(.55,mode));
                    half hot=exp2(-14*stripe);
                    half strength=(.14+.63*rim+.32*glass)*(.35+hot);
                    rgb=rgb*half3(.65,.68,.91)+sign*strength+half3(.13,.21,.34)*rim;
                    rgb+=half3(1,.34,.07)*saturate(-n.y)*.18;
                }
                else if (_SkyLight.w>0 && mode<.85)
                {
                    // A narrow horizon on glass, a broader, softer one on painted metal.
                    half glass=step(.33,mode)*(1-step(.55,mode));
                    half wing=1-saturate(dot(n,v));
                    half sky=smoothstep(-.21,.32,reflection.y);
                    half3 env=lerp(_GroundLight.rgb*_GroundLight.w,_SkyLight.rgb,sky);
                    half horizonBand=exp2(-abs(reflection.y-.06)*(7+17*glass));
                    half3 shade=lerp(half3(1,1,1),_SkyLight.rgb,.24*(1-nl));
                    rgb*=shade*_SkyLight.w;
                    rgb+=env*(.035+.16*rim+.13*glass+.095*wing*wing);
                    rgb+=_SkyLight.rgb*horizonBand*(.061+.25*glass+.14*rim);
                    half underside=saturate(.32-.72*n.y+.29*wing);
                    rgb+=_GroundLight.rgb*_GroundLight.w*underside*(.48+.26*rim);
                    // Light moving over wet hulls, separate from the searchlight and weapon flash.
                    if(abs(_Route-8)<.5 || abs(_Route-7)<.5)
                    {
                        float t=_Time.y;
                        float ripple=dot(i.pos.xz,float2(.081,.154))+.69*sin(i.pos.x*.32+t);
                        half glint=exp2(-6*abs(sin(ripple-t*.52)+.5*cos(i.pos.z*.29+t)));
                        rgb+=_SkyLight.rgb*glint*(.12+.13*saturate(n.y));
                    }
                    if(abs(_Route-3)<.5 || abs(_Route-9)<.5 || abs(_Route-10)<.5 || _Route>28.5)
                    {
                        float pane=dot(i.pos.xz,float2(.017,.013))+reflection.x*1.8+reflection.z*.87;
                        half bar=exp2(-17*abs(frac(pane)-.5));
                        half3 reflected=lerp(_SkyLight.rgb,_GroundLight.rgb,smoothstep(-.6,.6,sin(pane*2.3)));
                        rgb+=reflected*bar*(.21+.46*rim+.35*glass);
                    }
                }
                if (abs(_Route-22)<.5 && mode<.85)
                {
                    half bounce=saturate(.33-.72*n.y);
                    rgb*=half3(1.03,.75,.73);
                    rgb+=half3(.96,.126,.013)*bounce*(.21+.49*rim+.17*saturate(1-i.pos.y*.003));
                }
                if(_Cover>0 && mode<.85)
                {
                    half strip=exp2(-13*abs(abs(reflection.x)-.6));
                    half3 tube=rgb*half3(.58,.66,.78)+_SkyLight.rgb*(.04+strip*(.28+rim*.42));
                    rgb=lerp(rgb,tube,_Cover);
                }
                rgb = lerp(rgb,hazeColor,haze*.91);
                // 雲より下は空の同じ方角をサンプルし、塔の足元を背景へつなぐ。
                if(cloud>0)
                {
                    float3 ray = -viewVec / max(d,0.01);
                    float lon = atan2(ray.x,ray.z)*0.15915494+.5;
                    float lat = asin(clamp(ray.y,-1,1))*.31830989+.53;
                    half3 baseSky = SAMPLE_TEXTURE2D_LOD(_Clouds,sampler_Clouds,float2(.01+lon*.94,lat),0).rgb;
                    half3 wrap = SAMPLE_TEXTURE2D_LOD(_Clouds,sampler_Clouds,float2(.95+lon*.94,lat),0).rgb;
                    rgb = lerp(rgb,RouteSky(lerp(wrap,baseSky,smoothstep(0,.046,lon)),ray,_Route),cloud);
                }
                if (_Route>28.5 && mode<.85)
                {
                    float3 ray=i.pos-_Tower.xyz;
                    float t=dot(ray,_Cone.xyz);
                    half light=(1-smoothstep(.60,1.04,length(ray-_Cone.xyz*t)/max(1,2+t*_Cone.w)))*_Tower.w;
                    rgb=rgb*half3(.43,.55,.83)+half3(1.38,1.02,.48)*light*(.36+.7*saturate(dot(n,-_Cone.xyz))+rim*.35);
                }
                if (_CavernShade>0 && mode<.85)
                {
                    half3 edge=lerp(half3(.03,.45,.92),half3(.53,.1,.95),.5+.5*n.x);
                    rgb=lerp(rgb,rgb*half3(.24,.31,.55)+edge*rim*.85,_CavernShade);
                }
                if (_ImpactHeat>0)
                {
                    // 外装の陰影を残しながら被弾箇所の熱が胴体から翼端へ抜ける。
                    half heat=_ImpactHeat;
                    half band=1-smoothstep(.12h,1.15h,abs(abs(i.local.x)-(1-heat)*4.3h));
                    half glint=saturate(rim*.75h+band*.65h);
                    half3 hot=half3(1,.045,.006)+glint*half3(.65,.57,.18);
                    rgb=rgb*(1-heat*.59h)+hot*heat;
                }
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
