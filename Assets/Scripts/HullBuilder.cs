using System.Collections.Generic;
using UnityEngine;
using static AeroMesh;

// 断面・翼・ノズルを機種別に組み上げ、レース開始前にメッシュへまとめる。
// +Z が機首、+Y が上。数値は機体のローカル座標で、飛行性能や接触判定には使わない。
internal sealed class HullBuilder
{
    readonly AeroMesh m = new AeroMesh();
    readonly MeshBuilder plume = new MeshBuilder();
    readonly List<Vector3> nozzles = new List<Vector3>();
    readonly List<Vector3> flow = new List<Vector3>();
    readonly List<Vector3> flare = new List<Vector3>();
    // 外装パネルだけに材質番号40を割り当てる。鋼材・窓・発光部は共通色。
    static readonly Color32 Pearl = new Color32(235,241,250,40);
    static readonly Color32 Ceramic = new Color32(209,222,238,40);
    static readonly Color32 Carbon = new Color32(41,63,89,55);
    static readonly Color Ice = new Color(.025f,.77f,1);
    static readonly Color Amber = new Color(1,.48f,.036f);
    static readonly Color Mint = new Color(.055f,1,.57f);
    static readonly Color Violet = new Color(.68f,.23f,1);

    public static Airframe.Design Build(HullType type)
    {
        var h = new HullBuilder();
        Color color;
        switch (type)
        {
            case HullType.NovaA:  h.NovaA();  color = Ice; break;
            case HullType.NovaB:  h.NovaB();  color = Ice; break;
            case HullType.BoltA:  h.BoltA();  color = Amber; break;
            case HullType.BoltB:  h.BoltB();  color = Ice; break;
            case HullType.WispA:  h.WispA();  color = Mint; break;
            case HullType.WispB:  h.WispB();  color = Amber; break;
            case HullType.TitanA: h.TitanA(); color = Ice; break;
            case HullType.TitanB: h.TitanB(); color = Violet; break;
            default: throw new System.ArgumentOutOfRangeException(nameof(type));
        }
        var jets = RaceArt.Own(h.plume.ToMesh(type + " thrust"));
        jets.SetUVs(1, h.flow);
        jets.SetUVs(2, h.flare);
        // 頂点シェーダーが広げるターボ点火直後の外縁まで描画範囲に含める。
        jets.bounds = new Bounds(new Vector3(0,0,-4), new Vector3(30,8,22));
        return new Airframe.Design(h.m.Bake(type.ToString()), jets, color, h.m.RightTip(), h.nozzles.ToArray());
    }

    // パールの背面とチーム色の側面を分け、下側に濃い影色の外板を回す。
    void Shell(Color32 top, Color32 side, params Section[] body)
    {
        m.Arc(top, 12, 48, 132, body);
        m.Arc(side, 9, -9, 48, body);
        m.Arc(side, 9, 132, 189, body);
        m.Arc(Ink, 16, 189, 351, body);
    }

    void Canopy(float z, float y, float width, float height, float length)
    {
        Section Pane(float d, float w, float h, float lift) =>
            S(z+d*length, w*width, h*height, y+lift*height);
        m.Loft(Ink, 18, Pane(-1.18f,.07f,.04f,-.16f), Pane(-.77f,.88f,.47f,.03f),
            Pane(-.25f,1.09f,.67f,.09f), Pane(.4f,.97f,.54f,.05f), Pane(1.13f,.06f,.04f,-.26f));
        m.Loft(Glass, 26, Pane(-1,.1f,.06f,.05f), Pane(-.76f,.71f,.61f,.1f),
            Pane(-.31f,1,.98f,.09f), Pane(.04f,.97f,.91f,.11f), Pane(.55f,.64f,.56f,.04f),
            Pane(1,.02f,.03f,-.14f));
        m.Arc(Steel, 16, 2, 178, Pane(-.74f,.753f,.66f,.1f), Pane(-.69f,.794f,.7f,.1f));
        m.Loft(Aqua, 8, Pane(-1.13f,.018f,.04f,-.02f), Pane(-.96f,.15f,.052f,.15f));
    }

    // 各断面を前縁から後縁へたどる。上面、塗り分け、後縁、下面を閉じた翼にする。
    readonly struct Rib
    {
        public readonly float x, y, front, back, height;
        public Rib(float x, float y, float front, float back, float height)
        {
            this.x=x; this.y=y; this.front=front; this.back=back; this.height=height;
        }
        public Vector3 At(float side, float t, float h) =>
            new Vector3(x * side, y + height * h, Mathf.Lerp(front,back,t));
    }

    void Wings(Color32 skin, Color32 band, params Rib[] ribs)
    {
        for (int s=-1; s<=1; s+=2)
        for (int i=1; i<ribs.Length; i++)
        {
            Rib a = ribs[i-1], b = ribs[i];
            void Span(Color32 tint, float t, float h, float t2, float h2)
            {
                m.Face(tint,a.At(s,t,h),b.At(s,t,h),b.At(s,t2,h2),a.At(s,t2,h2));
                if (i == ribs.Length-1)
                    m.Face(Ink,b.At(s,t,h),b.At(s,t2,h2),b.At(s,t2,0),b.At(s,t,0));
            }
            Span(Steel,0,0,.045f,.45f);
            Span(band,.045f,.45f,.24f,.95f);
            Span(Ink,.24f,.95f,.266f,.97f);
            Span(skin,.266f,.97f,.62f,1);
            // 薄い可動翼の継ぎ目と翼端灯。後方から確認できる位置に置く。
            Span(skin,.62f,1,.65f,.955f);
            Span(Steel,.65f,.955f,.673f,.942f);
            Span(skin.Equals(Pearl)?Ceramic:skin,.673f,.942f,.82f,.63f);
            Span(Ink,.82f,.63f,.846f,.56f);
            Span(band,.846f,.56f,.978f,.23f);
            Span(i==ribs.Length-1?Aqua:Steel,.978f,.23f,1,-.14f);
            Span(Ink,1,-.14f,.35f,-.78f);
            Span(Navy,.35f,-.78f,0,0);
        }
    }

    // 斜めに立ち上がるフィン。上端は別色の翼端灯。
    void Fin(float x, float y, float z, float dx, float dy, float sweep, float chord, Color32 color)
    {
        Vector3 P(float u, float v, int face) => new Vector3(
            x + dx*u + face * Mathf.Lerp(.069f,.024f,u), y + dy*u,
            z + sweep*u + chord*Mathf.Lerp(1,.31f,u)*v);
        void Panel(float a, float b, Color32 tint)
        {
            for(int face=-1;face<=1;face+=2)
                m.Face(tint,P(a,-.5f,face),P(b,-.5f,face),P(b,.5f,face),P(a,.5f,face));
            m.Face(Ink,P(a,-.5f,-1),P(a,-.5f,1),P(b,-.5f,1),P(b,-.5f,-1));
            m.Face(Pearl,P(a,.5f,-1),P(a,.5f,1),P(b,.5f,1),P(b,.5f,-1));
        }
        Panel(0,.16f,Ink);
        Panel(.16f,.77f,color);
        Panel(.77f,.87f,Pearl);
        Panel(.87f,1,color);
        m.Face(Aqua,P(1,-.5f,-1),P(1,-.5f,1),P(1,.5f,1),P(1,.5f,-1));
    }

    // 各噴射口の基点と伸長方向を分離。1つのシェーダーで推進・逆噴射を伸縮する。
    void Stream(Vector3 port, Vector3 direction, float rx, float ry)
    {
        if(direction.z<0) nozzles.Add(port);
        for(int i=0; i<2; i++)
        {
            var axis = i==0 ? Vector3.right * rx : Vector3.up * ry;
            float taper = direction.z > 0 ? .12f : .75f;
            plume.AddQuad(port-axis,port-axis*taper,port+axis*taper,port+axis,Vector3.up);
            // xy は各断面の半幅ベクトル、z は噴射口の左右位置。中央の噴射口は真後ろへ。
            for(int j=0;j<4;j++)
            {
                flow.Add(direction);
                var radius = axis * (j==1 || j==2 ? taper : 1);
                flare.Add(new Vector3(radius.x,radius.y,Mathf.Clamp(port.x,-1,1)));
            }
        }
    }

    void Engine(float x, float y, float z, float rx, float ry, float length=1f)
    {
        Section Ring(float d, float scale) => S(z+d,rx*scale,ry*scale,y,x);
        m.Loft(Ink, 28, Ring(.02f,.98f), Ring(.13f,1.02f), Ring(.42f,.98f));
        m.Loft(Steel, 28, Ring(0,.93f), Ring(.02f,1), Ring(.065f,1.01f));
        m.Loft(Glass, 28, Ring(-.004f,.55f), Ring(0,.94f));
        for(int j=0;j<14;j++)
        {
            float a=j*360f/14f;
            m.Arc(Steel,2,a,a+12,Ring(-.016f,.65f),Ring(-.012f,.88f));
            m.Arc(Pearl,2,a,a+15,Ring(-.009f,.925f),Ring(-.007f,.98f));
        }
        m.Loft(Aqua, 28, Ring(-.038f,.54f), Ring(-.019f,.64f));
        m.Loft(Ink, 28, Ring(-.055f,.37f), Ring(-.038f,.55f));
        m.Loft(Aqua, 28, Ring(-.069f,.27f), Ring(-.055f,.39f));
        m.Loft(White, 24, Ring(-.084f,0), Ring(-.069f,.28f));
        Stream(new Vector3(x,y,z-.085f),Vector3.back*length,rx*1.44f,ry*1.44f);
    }

    // 肩または翼の前縁に制動用の小さなスリットを組み込む。
    void Reversers(float x, float y, float z, float outward=1.52f)
    {
        for(int s=-1; s<=1; s+=2)
        {
            float a=s*x;
            m.Loft(Ink,12,S(z-.66f,.07f,.04f,y-.06f,a),S(z-.21f,.19f,.106f,y,a),S(z,.168f,.091f,y,a));
            m.Loft(Steel,12,S(z-.09f,.186f,.103f,y,a),S(z,.173f,.095f,y,a),S(z+.023f,.129f,.066f,y,a));
            m.Loft(Red,12,S(z+.018f,.132f,.071f,y,a),S(z+.029f,.002f,.001f,y,a));
            Stream(new Vector3(a,y,z+.03f),new Vector3(s*outward,.83f,3.14f),.498f,.344f);
        }
    }

    // NOVA-A / 低いデルタ翼と1枚の垂直尾翼を持つ双発機。
    void NovaA()
    {
        Wings(Pearl,Team,
            new Rib(.43f,.03f,2.1f,-1.53f,.31f), new Rib(1.4f,.04f,.81f,-1.52f,.23f),
            new Rib(2.88f,.12f,-1.14f,-1.92f,.083f), new Rib(3.14f,.32f,-1.55f,-1.94f,.04f));
        Shell(Pearl,Team,S(-2.35f,.046f,.05f,.09f),S(-1.56f,.49f,.32f,.1f),
            S(-.26f,.85f,.47f,.12f),S(.89f,.76f,.44f,.09f),S(2.23f,.42f,.23f),
            S(3.27f,.017f,.028f,-.038f));
        Canopy(.59f,.46f,.485f,.385f,1.12f);
        Fin(0,.33f,-1.2f,0,1.08f,-.68f,1.63f,Team);
        m.Loft(Aqua,8,S(-2.315f,.019f,.032f,.119f),S(-1.604f,.041f,.05f,.397f));
        for(int s=-1;s<=1;s+=2)
        {
            float x=s*1.02f;
            Shell(Team,Pearl,S(-1.9f,.48f,.46f,0,x),S(-1.4f,.572f,.517f,.038f,x),
                S(-.47f,.56f,.53f,.069f,x),S(.83f,.35f,.29f,.078f,x*.91f),S(1.59f,.05f,.046f,.07f,x*.68f));
            m.Loft(Ink,10,S(-1.74f,.088f,.025f,.48f,x),S(-.74f,.147f,.075f,.56f,x),S(.49f,.018f,.02f,.424f,x));
            m.Loft(Aqua,8,S(-1.67f,.052f,.018f,.515f,x),S(-1.12f,.065f,.028f,.61f,x));
            Fin(s*2.86f,.11f,-1.52f,s*.33f,.58f,-.34f,.83f,Team);
            Engine(x,0,-2.05f,.49f,.48f);
        }
        Reversers(1.8f,.223f,.25f);
    }

    // NOVA-B / 端がせり上がる一体型の翼と横長の噴射口。垂直尾翼は持たない。
    void NovaB()
    {
        Wings(Team,Pearl,
            new Rib(.1f,.09f,2.52f,-1.94f,.53f),new Rib(1.06f,.07f,2.14f,-1.83f,.48f),
            new Rib(1.82f,.01f,1.53f,-1.21f,.29f),new Rib(2.46f,.08f,.76f,-.98f,.18f),
            new Rib(2.91f,.29f,-.09f,-1.19f,.138f),new Rib(3.13f,.65f,-.94f,-1.67f,.1f),
            new Rib(3.22f,.91f,-1.74f,-1.96f,.042f));
        Shell(Pearl,Team,S(-2.0f,1.12f,.35f,.02f),S(-1.47f,1.35f,.55f,.045f),
            S(-.09f,1.38f,.54f,.139f),S(1.13f,1.05f,.49f,.1f),S(2.34f,.63f,.28f,.045f),
            S(2.78f,.18f,.12f,.01f),S(2.84f,.01f,.025f));
        Canopy(.564f,.58f,.737f,.318f,1.25f);
        for(int s=-1;s<=1;s+=2)
        {
            float a=1.52f*s;
            m.Loft(Ink,12,S(-1.55f,.066f,.052f,.18f,a*.9f),S(-.78f,.23f,.138f,.31f,a),
                S(.6f,.21f,.13f,.325f,a),S(1.22f,.033f,.03f,.21f,a*.9f));
            m.Loft(Aqua,10,S(-1.5f,.042f,.022f,.227f,a*.91f),S(-.69f,.106f,.05f,.44f,a),S(.45f,.044f,.027f,.441f,a));
        }
        m.Loft(Carbon,14,S(-1.95f,.046f,.045f,.4f),S(-1.41f,.269f,.11f,.577f),S(-.47f,.314f,.061f,.637f));
        m.Loft(Aqua,8,S(-1.811f,.013f,.022f,.538f),S(-1.251f,.056f,.03f,.69f),S(-.621f,.051f,.021f,.7f));
        Engine(0,.01f,-2.18f,1.185f,.379f,.97f);
        Reversers(2.13f,.249f,1.18f);
    }

    // BOLT-A / ノーズの長い単発スプリンター。背面からは深いV字に見える。
    void BoltA()
    {
        Shell(Team,Ink,S(-2.14f,.716f,.635f,.076f),S(-1.2f,.876f,.744f,.135f),
            S(-.38f,.736f,.601f,.166f),S(.93f,.565f,.429f,.109f),S(2.3f,.356f,.25f,.065f),
            S(3.78f,.024f,.023f,-.03f));
        Canopy(.78f,.53f,.396f,.35f,1.18f);
        Wings(Team,Ink,new Rib(.43f,.055f,1.59f,-1.39f,.28f),new Rib(1.49f,-.078f,-.62f,-1.77f,.145f),
            new Rib(2.52f,-.314f,-1.97f,-2.26f,.056f));
        Wings(Ink,Team,new Rib(.29f,.079f,2.48f,1.44f,.107f),new Rib(1.17f,.1f,1.48f,1.26f,.038f));
        for(int s=-1; s<=1; s+=2)
        {
            float x=.74f*s;
            Fin(x,.32f,-.94f,s*1.04f,1.175f,-1.19f,2.24f,Team);
            m.Loft(Pearl,14,S(-1.84f,.111f,.169f,.132f,x),S(-1.19f,.216f,.324f,.233f,x),
                S(-.66f,.198f,.282f,.24f,x),S(.98f,.026f,.042f,.19f,x*.7f));
            m.Loft(Ink,10,S(-1.78f,.034f,.022f,.304f,x),S(-1.18f,.116f,.061f,.502f,x),S(.22f,.021f,.016f,.34f,x*.84f));
        }
        m.Loft(Carbon,12,S(-2.16f,.142f,.054f,.694f),S(-1.31f,.306f,.14f,.803f),S(-.369f,.164f,.053f,.74f));
        for(int i=0;i<3;i++)
        {
            float z=-1.93f+.235f*i, y=.821f+.058f*i;
            m.Loft(i==0?Gold:Steel,8,S(z,.105f,.024f,y),S(z+.095f,.148f,.029f,y+.022f));
        }
        Engine(0,.08f,-2.33f,.745f,.659f,1.06f);
        Reversers(1.95f,-.056f,-1.154f,2.07f);
    }

    // BOLT-B / コックピットを短い連結翼で吊った双胴。左右の艇首が先行する。
    void BoltB()
    {
        Wings(Ink,Steel,new Rib(.29f,.09f,.43f,-1.48f,.18f),new Rib(1.86f,.14f,.92f,-.9f,.14f));
        Shell(Pearl,Team,S(-2.44f,.044f,.035f,.48f),S(-1.56f,.36f,.27f,.42f),
            S(-.45f,.663f,.49f,.27f),S(.38f,.592f,.387f,.185f),S(1.66f,.024f,.03f));
        Canopy(-.11f,.662f,.475f,.402f,1.01f);
        for(int s=-1; s<=1; s+=2)
        {
            float x=1.764f*s;
            Shell(Team,Pearl,S(-1.875f,.604f,.543f,0,x),S(-1.27f,.669f,.581f,.044f,x),
                S(-.39f,.608f,.596f,.089f,x),S(.77f,.536f,.47f,.055f,x),
                S(2.26f,.365f,.282f,.046f,x*.958f),S(3.49f,.023f,.032f,0,x*.81f));
            m.Loft(Ink,12,S(-1.84f,.285f,.074f,.479f,x),S(-.51f,.297f,.102f,.648f,x),
                S(.54f,.126f,.12f,.49f,x),S(2.52f,.036f,.045f,.23f,x*.93f));
            m.Loft(Aqua,10,S(-1.91f,.067f,.025f,.51f,x),S(-1.06f,.091f,.05f,.694f,x),S(.47f,.021f,.03f,.624f,x));
            Fin(x+s*.46f,.25f,-.68f,s*.61f,.47f,-1.22f,1.96f,Team);
            Engine(x,0,-2.054f,.61f,.567f,1.04f);
        }
        Reversers(1.69f,.325f,2.26f);
    }

    // WISP-A / 前に回り込む鎌形の翼。縦に重ねた推進器で左右を軽く見せる。
    void WispA()
    {
        Wings(Pearl,Team,new Rib(.26f,.08f,.99f,-2.07f,.31f),
            new Rib(1.23f,.03f,.47f,-1.88f,.23f),new Rib(2.09f,-.054f,.89f,-1.43f,.17f),
            new Rib(2.73f,.02f,1.52f,-.62f,.153f),new Rib(3.05f,.28f,2.28f,.48f,.109f),
            new Rib(3.13f,.47f,2.77f,1.91f,.046f),new Rib(3.07f,.57f,2.97f,2.85f,.024f));
        Shell(Team,Ink,S(-2.12f,.47f,.49f,.041f),S(-1.46f,.671f,.58f,.09f),
            S(-.58f,.879f,.595f,.1f),S(.62f,.731f,.468f,.08f),S(1.65f,.39f,.212f,.047f),
            S(2.33f,.023f,.053f,.135f));
        Shell(Ink,Team,S(-1.88f,.398f,.369f,.84f),S(-1.53f,.46f,.43f,.79f),
            S(-.83f,.376f,.356f,.743f),S(-.18f,.267f,.17f,.62f),S(.44f,.013f,.02f,.49f));
        Canopy(.6f,.51f,.511f,.395f,1.02f);
        for(int s=-1;s<=1;s+=2)
        {
            float x=s*1.24f;
            m.Loft(Team,12,S(-2.18f,.016f,.043f,.147f,x*.9f),S(-1.35f,.237f,.16f,.159f,x),
                S(-.45f,.211f,.193f,.203f,x),S(.63f,.014f,.053f,.079f,x*1.36f));
            m.Loft(Aqua,8,S(-2.13f,.014f,.025f,.166f,x*.9f),S(-1.24f,.044f,.047f,.321f,x),S(-.33f,.029f,.024f,.383f,x));
        }
        Engine(0,.03f,-2.258f,.475f,.43f,.95f);
        Engine(0,.84f,-2.014f,.386f,.365f,.89f);
        Reversers(2.69f,.164f,1.53f);
    }

    // WISP-B / 筒の向こうに空が見える環状エンジン。噴流も中央を避けて縁から出す。
    void WispB()
    {
        Wings(Ink,Team,new Rib(.18f,.12f,1.08f,-1.2f,.186f),new Rib(1.18f,.19f,.55f,-1.51f,.126f));
        Shell(Team,Pearl,S(-2.57f,.035f,.037f,.176f),S(-1.26f,.424f,.339f,.085f),
            S(-.22f,.759f,.52f,.134f),S(.96f,.72f,.52f,.184f),S(1.92f,.53f,.298f,.08f),
            S(2.72f,.042f,.041f,.052f));
        Canopy(.7f,.534f,.621f,.548f,1.244f);
        for(int s=-1;s<=1;s+=2)
        {
            float x=s*1.852f, y=.345f;
            m.origin=new Vector3(x,y,0);
            m.Loft(Team,40,R(-1.31f,.888f),R(-1.08f,.979f),R(-.683f,.921f),R(-.2f,.829f));
            m.Loft(Pearl,40,R(-.2f,.829f),S(.03f,.787f,.78f,-.07f),S(.16f,.732f,.722f,-.106f),S(.15f,.633f,.628f,-.137f));
            m.Loft(Ink,40,S(.15f,.633f,.628f,-.137f),S(-.48f,.582f,.575f,-.089f),R(-1.115f,.568f),R(-1.332f,.612f));
            m.Loft(Aqua,40,S(-.448f,.571f,.563f,-.09f),S(-.524f,.571f,.563f,-.082f));
            m.Loft(Steel,40,R(-1.33f,.611f),R(-1.4f,.638f),R(-1.4f,.86f),R(-1.31f,.891f));
            m.Loft(Ink,40,R(-1.402f,.663f),R(-1.413f,.836f));
            m.Loft(Aqua,40,R(-1.419f,.677f),R(-1.425f,.742f));
            for(int i=0; i<12; i++)
            {
                float a=i*30;
                m.Arc(Pearl,3,a,a+13,R(-1.429f,.761f),R(-1.416f,.833f));
                m.Arc(Ink,4,a,a+4,R(-1.302f,.9f),R(-1.08f,.987f),R(-.69f,.931f));
            }
            m.origin=Vector3.zero;
            Stream(new Vector3(x,y-.696f,-1.42f),Vector3.back*.9f,.55f,.364f);
            Stream(new Vector3(x,y+.696f,-1.42f),Vector3.back*.83f,.49f,.31f);
            Fin(x+s*.848f,.44f,-.74f,s*.555f,.51f,-.65f,1.1f,Team);
        }
        Reversers(1.852f,1.064f,.062f);
    }

    // TITAN-A / 厚い左右の装甲ブロックに2基ずつ埋め込む。外縁には直立したラダー。
    void TitanA()
    {
        Wings(Navy,Team,new Rib(.33f,.057f,1.84f,-1.566f,.418f),
            new Rib(2.34f,.066f,.352f,-1.506f,.324f),new Rib(2.92f,.09f,-.25f,-1.31f,.213f));
        Shell(Pearl,Ink,S(-2.319f,.26f,.124f,.04f),S(-1.67f,.592f,.423f,.091f),
            S(-.32f,.94f,.63f,.188f),S(.94f,.965f,.552f,.218f),S(2.28f,.627f,.338f,.054f),
            S(2.74f,.405f,.163f,.019f),S(2.81f,.038f,.026f));
        Canopy(.574f,.69f,.648f,.414f,1.16f);
        for(int s=-1;s<=1;s+=2)
        {
            float x=s*1.562f;
            // 八角断面の左右のブロック。中央に沈み込ませた排熱口を通す。
            m.origin=new Vector3(x,.051f,0);
            m.Loft(Team,8,S(-1.739f,1.186f,.714f),S(-.732f,1.238f,.796f),
                S(.734f,1.094f,.619f),S(1.854f,.664f,.348f,0,-s*.175f),S(2.004f,.052f,.081f,0,-s*.22f));
            m.Loft(Ink,8,S(-1.827f,.01f,.01f),S(-1.817f,1.188f,.769f),S(-1.565f,1.242f,.794f));
            m.Loft(Pearl,8,S(-1.437f,.641f,.19f,.514f),S(-.335f,.799f,.234f,.553f),
                S(.903f,.652f,.271f,.456f),S(1.844f,.231f,.076f,.184f,-s*.142f));
            m.Loft(Ink,8,S(-1.442f,.299f,.066f,.705f),S(-.447f,.445f,.126f,.748f),S(.682f,.189f,.038f,.726f));
            for(int k=0;k<4;k++)
            {
                float z=-1.302f+k*.229f;
                m.Loft(k==0?Aqua:Steel,6,S(z,.233f,.05f,.77f+k*.024f),S(z+.093f,.28f,.03f,.773f+k*.023f));
            }
            m.origin=Vector3.zero;
            Fin(s*2.359f,.287f,-.469f,s*.14f,1.082f,-.529f,1.989f,Team);
            m.Loft(Carbon,8,S(-1.967f,.425f,.063f,.615f,x),S(-1.813f,.53f,.111f,.61f,x));
            m.Loft(Aqua,8,S(-1.974f,.306f,.03f,.614f,x),S(-1.932f,.357f,.044f,.614f,x));
            m.Loft(Steel,8,S(-2.32f,.111f,.028f,.073f,s*.168f),S(-1.53f,.124f,.069f,.53f,s*.168f),S(-.48f,.092f,.061f,.785f,s*.21f));
            Engine(x-s*.474f,.067f,-2.058f,.465f,.454f,.93f);
            Engine(x+s*.437f,.067f,-2.058f,.412f,.413f,.87f);
        }
        Reversers(1.51f,.457f,1.76f);
    }

    // TITAN-B / 背面の主機と低い左右の副機。負の上反角と幅広の機首で重心を低く見せる。
    void TitanB()
    {
        Wings(Team,Ink,new Rib(.36f,.331f,2.344f,-1.595f,.467f),
            new Rib(1.62f,.13f,1.85f,-1.754f,.359f),new Rib(2.384f,-.14f,.862f,-1.47f,.244f),
            new Rib(3.18f,-.467f,-.36f,-1.13f,.123f));
        Shell(Team,Pearl,S(-1.851f,.76f,.468f,.168f),S(-.616f,1.448f,.779f,.228f),
            S(.921f,1.339f,.702f,.243f),S(2.135f,.883f,.414f,.142f),S(2.845f,.384f,.158f,.1f),
            S(2.98f,.027f,.02f,.08f));
        Shell(Team,Ink,S(-2.13f,.642f,.588f,.869f),S(-1.284f,.803f,.649f,.811f),
            S(-.38f,.68f,.473f,.738f),S(.36f,.131f,.101f,.69f));
        Canopy(1.04f,.826f,.744f,.363f,1.036f);
        m.Loft(Carbon,12,S(-2.122f,.011f,.01f,.079f),S(-2.059f,.47f,.202f,.104f),S(-1.837f,.77f,.477f,.168f));
        m.Loft(Aqua,8,S(-2.13f,.289f,.026f,.069f),S(-2.079f,.42f,.044f,.063f));
        Engine(0,.876f,-2.315f,.66f,.591f,1.018f);
        for(int s=-1;s<=1;s+=2)
        {
            float a=s*1.759f;
            Shell(Pearl,Team,S(-1.831f,.583f,.495f,-.122f,a),S(-1.184f,.737f,.515f,-.056f,a),
                S(.02f,.652f,.564f,.016f,a),S(1.16f,.537f,.464f,.103f,a*.92f),
                S(2.231f,.236f,.234f,.158f,a*.856f),S(2.518f,.045f,.023f,.16f,a*.831f));
            m.Loft(Ink,8,S(-1.763f,.126f,.056f,.354f,a),S(-.592f,.318f,.143f,.479f,a),
                S(.78f,.312f,.218f,.474f,a*.93f),S(1.806f,.029f,.018f,.335f,a*.898f));
            m.Loft(Aqua,8,S(-1.767f,.045f,.028f,.419f,a),S(-.299f,.059f,.018f,.66f,a*.977f));
            Fin(s*2.194f,.032f,-.244f,s*.532f,.652f,.729f,1.386f,Team);
            Engine(a,-.122f,-2.035f,.563f,.502f,.974f);
        }
        Reversers(1.584f,.531f,1.65f);
    }
}
