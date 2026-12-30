using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 空・機体・競技施設で共用する材質。シーンを開き直すときに解放する。
public static class RaceArt
{
    public static Material Shell, Fixtures, Tube, Plume;
    public static Mesh Shield;
    public static Texture2D Icons, Signals, BarrierPad;
    public static readonly Dictionary<HullType, Airframe.Design> Fleet = new Dictionary<HullType, Airframe.Design>();
    static readonly List<Object> generated = new List<Object>();

    public static T Own<T>(T resource) where T : Object
    {
        generated.Add(resource);
        return resource;
    }

    // シーン遷移をまたいでグローバルなテクスチャに依存せず、使う材質が直接参照を保持する。
    static Texture2D vistaMap, panelMap, windowMap;
    public static Material CourseMaterial(string shader)
    {
        var mat=Own(new Material(Resources.Load<Shader>(shader)));
        if(vistaMap && mat.HasProperty("_FlightVista")) mat.SetTexture("_FlightVista",vistaMap);
        if(panelMap && mat.HasProperty("_HullPanels")) mat.SetTexture("_HullPanels",panelMap);
        if(windowMap && mat.HasProperty("_CurtainWall")) mat.SetTexture("_CurtainWall",windowMap);
        return mat;
    }

    // コースの空と地表から受ける光。w はそれぞれ外装の明るさと反射の強さ。
    // シーン作成時に一度だけ決め、機体ごとの塗装や夜間の探照灯と重ねる。
    static (Vector4 sky,Vector4 ground) LightFor(int course) => course switch {
        1 => (new(1,.56f,.28f,.85f),new(.93f,.27f,.15f,.38f)),
        Track.PolarId => (new(.29f,.74f,1,.71f),new(.65f,.88f,1,.54f)),
        Track.NeonBayId => (new(.15f,.67f,1,.74f),new(1,.06f,.45f,.55f)),
        Track.JadeRiftId => (new(.62f,.84f,1,.9f),new(.15f,.89f,.64f,.38f)),
        Track.HelixId => (new(.63f,.55f,1,.78f),new(1,.4f,.13f,.43f)),
        Track.TidalId => (new(.53f,.83f,1,.96f),new(.02f,.79f,1,.56f)),
        Track.CaveId => (new(.49f,.32f,1,.65f),new(.14f,.9f,.95f,.52f)),
        Track.AbyssId => (new(.17f,.87f,1,.7f),new(.08f,.61f,1,.57f)),
        Track.HighriseId => (new(.56f,.84f,1,.9f),new(.18f,.47f,.87f,.36f)),
        Track.FoundryId => (new(.76f,.65f,.61f,.74f),new(1,.19f,.018f,.79f)),
        Track.StardockId => (new(1,.66f,.39f,.76f),new(.12f,.51f,1,.64f)),
        Track.MeteorId => (new(1,.5f,.19f,.74f),new(.43f,.32f,1,.51f)),
        Track.Mirage => (new(1,.75f,.46f,.91f),new(.74f,.89f,1,.48f)),
        Track.Coral => (new(.76f,.94f,1,.91f),new(.03f,1,.83f,.58f)),
        Track.Garden => (new(1,.59f,.73f,.88f),new(.75f,.34f,.92f,.43f)),
        Track.Port => (new(.58f,.83f,1,.9f),new(.17f,.59f,.86f,.52f)),
        Track.Dam => (new(.58f,.86f,.94f,.83f),new(.1f,.69f,.81f,.35f)),
        Track.Glacier => (new(.6f,.83f,1,.88f),new(.7f,.92f,1,.54f)),
        Track.Dragon => (new(.016f,.65f,1,1),new(1,.035f,.103f,.52f)),
        Track.Runway => (new(1,.58f,.34f,.89f),new(.96f,.27f,.11f,.32f)),
        Track.Core => (new(.43f,.72f,1,.73f),new(.089f,.85f,1,.46f)),
        Track.Caldera => (new(1,.51f,.25f,.87f),new(1,.18f,.015f,.36f)),
        Track.Storm => (new(.62f,.63f,1,.68f),new(.36f,.51f,1,.41f)),
        Track.Split => (new(.71f,.96f,1,.87f),new(.11f,.86f,.74f,.41f)),
        Track.Driver => (new(1,.67f,.42f,.89f),new(.97f,.27f,.074f,.52f)),
        Track.Prism => (new(1,.63f,.57f,.87f),new(.8f,.21f,1,.43f)),
        Track.Infinity => (new(.24f,.82f,1,.82f),new(.94f,.12f,.75f,.44f)),
        Track.Dunes => (new(1,.8f,.47f,.92f),new(1,.44f,.14f,.57f)),
        Track.Night => (new(.34f,.64f,1,.93f),new(.19f,.56f,1,.38f)),
        _ => (new(.44f,.73f,1,.94f),new(.65f,.84f,1,.35f))
    };

    // SKYLINE は選択画面とシーンを共用する。再読込の有無によらず出走時に適用。
    internal static void BeginRace(int course)
    {
        var light=LightFor(course);
        Shell.SetVector("_SkyLight",light.sky);
        Shell.SetVector("_GroundLight",light.ground);
    }

    public static void Init(int course = 0)
    {
        // 空、ガラス、水面はコースに対応する同じ遠景を参照する。反射用カメラは作らない。
        string vista = course switch {
            Track.NeonBayId or Track.Dragon => "BayAfterglow",
            Track.AbyssId => "BlueReef",
            Track.Dunes => "DuneHorizon",
            Track.Night => "RaidHorizon",
            Track.JadeRiftId or Track.Glacier or Track.Dam or Track.Split => "IceRange",
            2 or Track.HelixId or Track.StardockId or Track.MeteorId or Track.Core or Track.Infinity => "StellarDust",
            Track.CaveId or Track.Caldera => null,
            _ => "TradeWinds"
        };
        vistaMap=vista!=null ? Resources.Load<Texture2D>(vista) : null;
        panelMap=Resources.Load<Texture2D>("HullPanels");
        bool city = course is Track.NeonBayId or Track.HighriseId or Track.Dragon or Track.Port or Track.FoundryId;
        windowMap=city ? Resources.Load<Texture2D>("CurtainWall") : null;
        var env = Resources.Load<Texture2D>("CloudSea");
        Icons = Resources.Load<Texture2D>("PilotAtlas");
        Signals = Resources.Load<Texture2D>("FlightSignals");
        BarrierPad = Resources.Load<Texture2D>("BarrierPad");
        var sky = CourseMaterial("Stratosphere");
        if(course==Track.PolarId) sky.SetTexture("_PolarRange",Resources.Load<Texture2D>("IceRange"));
        sky.mainTexture = env;
        sky.SetFloat("_Route", course);
        RenderSettings.skybox = sky;
        Shell = CourseMaterial("AeroSurface");
        Shell.SetTexture("_Clouds", env);
        Shell.SetFloat("_Route", course);
        Fixtures = Own(new Material(Shell));
        Fixtures.SetFloat("_Facility",1);
        var light=LightFor(course);
        Tube = CourseMaterial("SlipTube");
        Tube.SetVector("_SkyLight",light.sky);
        Tube.SetVector("_GroundLight",light.ground);
        // 夜の市街と軌道施設だけに流れる照明。隕石帯や昼間の筒には使わない。
        bool neon=course is Track.Dragon or Track.NeonBayId or Track.HelixId
            or Track.StardockId or Track.Core or Track.Infinity;
        Tube.SetFloat("_RunningLights",neon ? 1 : 0);
        if (course != 0) Tube.SetVector("_Rail", course switch {
            1 => new Vector4(1.45f,.52f,.06f,1),
            Track.NeonBayId => new Vector4(1.6f,.11f,.48f,1),
            Track.JadeRiftId => new Vector4(.06f,1.36f,.73f,1),
            Track.HelixId => new Vector4(1.65f,.42f,.12f,1),
            Track.TidalId => new Vector4(.04f,1.21f,1.5f,1),
            Track.CaveId => new Vector4(.78f,.37f,1.64f,1),
            Track.AbyssId => new Vector4(1.64f,.35f,.073f,1),
            Track.HighriseId => new Vector4(.06f,1.24f,1.8f,1),
            Track.Dunes => new Vector4(.04f,1.36f,1.52f,1),
            Track.FoundryId => new Vector4(1.7f,.19f,.025f,1),
            Track.MeteorId => new Vector4(.15f,1.64f,1.12f,1),
            Track.StardockId => new Vector4(.66f,.35f,1.85f,1),
            _ => new Vector4(.61f,.36f,1.6f,1)
        });
        Tube.SetFloat("_Route",course);
        if(course==Track.Infinity) Tube.SetFloat("_Flux",1);
        Plume = Own(new Material(Resources.Load<Shader>("Jet")));
        // Destroy はフレーム末まで遅れる。リトライ時に前のシーンのメッシュを再利用しない。
        foreach (var spec in ShipSpec.All) Fleet.Add(spec.hull, HullBuilder.Build(spec.hull));
    }

    public static void Release()
    {
        foreach (var item in generated) if (item != null) Object.Destroy(item);
        generated.Clear();
        vistaMap = panelMap = windowMap = null;
        Icons = Signals = BarrierPad = null;
        Fleet.Clear();
        Shield = null;
        Shell = Fixtures = Tube = Plume = null;
    }
}

// 断面の連続から滑らかな立体を作る。zが機首方向、縦・横は各断面の半径。
public class AeroMesh
{
    public struct Section
    {
        public float z, rx, ry, y, x;
        public Section(float z, float rx, float ry, float y=0, float x=0)
        { this.z=z; this.rx=rx; this.ry=ry; this.y=y; this.x=x; }
    }
    public static Section S(float z, float rx, float ry, float y=0, float x=0)
        => new Section(z,rx,ry,y,x);
    public static Section R(float z, float radius) => S(z,radius,radius);
    public static readonly Color32 Pearl = new Color32(235,241,250,55);
    public static readonly Color32 Team = new Color32(255,255,255,0);
    public static readonly Color32 Steel = new Color32(111,139,165,55);
    public static readonly Color32 Ink = new Color32(23,37,58,55);
    public static readonly Color32 Glass = new Color32(14,25,67,110);
    public static readonly Color32 Ivory = new Color32(236,242,249,180);
    public static readonly Color32 Navy = new Color32(30,60,96,180);
    public static readonly Color32 Orange = new Color32(255,111,29,180);
    public static readonly Color32 Aqua = new Color32(33,208,249,255);
    public static readonly Color32 White = new Color32(206,253,255,255);
    public static readonly Color32 Gold = new Color32(255,159,23,255);
    public static readonly Color32 Red = new Color32(239,36,47,180);

    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<int> indices = new List<int>();
    readonly List<Color32> colors = new List<Color32>();
    public bool Empty => vertices.Count == 0;
    // 組立時に一度だけ、翼や外側のエンジンの最外端から後縁を拾う。
    public Vector3 RightTip()
    {
        var tip = Vector3.zero;
        foreach (var v in vertices)
            if (v.x > tip.x || (v.x == tip.x && v.z < tip.z)) tip = v;
        return tip;
    }
    public Vector3 origin;
    public Quaternion rotation = Quaternion.identity;

    void Add(Vector3 p, Color32 c)
    {
        vertices.Add(origin + rotation * p);
        colors.Add(c);
    }
    void Join(int a,int b,int c,int d)
    {
        indices.Add(a); indices.Add(b); indices.Add(c);
        indices.Add(c); indices.Add(d); indices.Add(a);
    }
    public void Face(Color32 color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int k = vertices.Count;
        Add(a,color); Add(b,color); Add(c,color); Add(d,color);
        Join(k,k+1,k+2,k+3);
    }
    public void Loft(Color32 color, int steps, params Section[] sections)
        => Arc(color,steps,0,360,sections);

    public void Arc(Color32 color, int steps, float from, float to, params Section[] sections)
    {
        bool wrap = to-from >= 359.99f;
        int n = wrap ? steps : steps+1;
        foreach (var e in sections)
        {
            for (int k=0; k<n; k++)
            {
                float a = Mathf.Lerp(from,to,k/(float)steps)*Mathf.Deg2Rad;
                Add(new Vector3(e.x+e.rx*Mathf.Cos(a),e.y+e.ry*Mathf.Sin(a),e.z),color);
            }
        }
        int first = vertices.Count - sections.Length*n;
        for (int j=1; j<sections.Length; j++)
        for (int i=0; i<steps; i++)
        {
            int a=first+(j-1)*n+i, b=first+(j-1)*n+(i+1)%n;
            Join(a,b,b+n,a+n);
        }
    }
    public Mesh Bake(string name)
    {
        var mesh = RaceArt.Own(new Mesh { name=name });
        if (vertices.Count > 65534) mesh.indexFormat=IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
    public static MeshRenderer Put(Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject(mesh.name);
        go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var mr=go.AddComponent<MeshRenderer>();
        mr.sharedMaterial=mat;
        mr.shadowCastingMode=ShadowCastingMode.Off;
        mr.receiveShadows=false;
        return mr;
    }
    public MeshRenderer Attach(string name, Transform parent) => Put(parent,Bake(name),RaceArt.Fixtures);
}
