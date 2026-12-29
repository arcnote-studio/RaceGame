using UnityEngine;

// 1機につき外装と噴射を各1回で描く。選択中もレース中も同じメッシュを使う。
public sealed partial class Airframe
{
    public readonly struct Design
    {
        public readonly Mesh body, exhaust;
        public readonly Color glow;
        public readonly Vector3 wingTip;
        public readonly Vector3[] nozzles;
        public Design(Mesh body, Mesh exhaust, Color glow, Vector3 wingTip, Vector3[] nozzles)
        {
            this.body = body;
            this.exhaust = exhaust;
            this.glow = glow;
            this.wingTip = wingTip;
            this.nozzles = nozzles;
        }
    }

    readonly MeshRenderer hull, jets;
    readonly MeshFilter hullFilter, jetFilter;
    internal MeshFilter Body => hullFilter;
    readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
    readonly MaterialPropertyBlock shellPaint = new MaterialPropertyBlock();
    static readonly int Heat = Shader.PropertyToID("_ImpactHeat");
    float heat,cover;
    static readonly int Cover=Shader.PropertyToID("_Cover");

    // 入口と出口で直射光をフェード。壁走行の姿勢に合わせ、機体ごとに更新する。
    internal void SetCover(bool inside,float dt)
    {
        float next=Mathf.MoveTowards(cover,inside ? 1 : 0,dt*5);
        if(cover==next) return;
        cover=next;
        shellPaint.SetFloat(Cover,cover);
        hull.SetPropertyBlock(shellPaint);
    }

    static readonly int Tint = Shader.PropertyToID("_Tint");
    static readonly int PanelTint = Shader.PropertyToID("_PanelTint");
    static readonly int Length = Shader.PropertyToID("_Length");
    static readonly int Turbo = Shader.PropertyToID("_DriftTurbo");
    static readonly int JetBurst = Shader.PropertyToID("_JetBurst");
    static readonly int Reverse = Shader.PropertyToID("_Reverse");
    internal const float RollDuration = .67f;
    internal const float WakeDuration = .15f;
    internal Vector3[] Nozzles { get; private set; }
    internal float Ignition { get; private set; }
    internal Color ExhaustColor { get; private set; }
    internal Vector3 WingTip { get; private set; }
    float rollStart = -1f, turn, lift;
    internal bool Rolling => rollStart >= 0;
    internal float RollAge => Time.time - rollStart;

    public Airframe(Transform ship)
    {
        Design initial = RaceArt.Fleet[ShipSpec.All[0].hull];
        hull = AeroMesh.Put(ship, initial.body, RaceArt.Shell);
        jets = AeroMesh.Put(ship, initial.exhaust, RaceArt.Plume);
        hullFilter = hull.GetComponent<MeshFilter>();
        jetFilter = jets.GetComponent<MeshFilter>();
    }

    // 通常色は従来のまま。ナイトは濃紺に蛍光色、フレアは機種別の主色に濃いライン。
    static readonly Color32[] Night = {
        new(35,234,255,255), new(255,111,52,255), new(205,254,44,255), new(255,71,158,255),
        new(213,138,255,255), new(40,255,200,255), new(255,189,44,255), new(255,71,62,255)
    };
    static readonly Color32[] Flare = {
        new(255,137,36,255), new(55,223,240,255), new(255,68,58,255), new(155,118,255,255),
        new(248,216,48,255), new(255,102,167,255), new(86,227,157,255), new(60,157,255,255)
    };
    // 全実績の記念色。金色のパネルに深い宝石色のライン。
    static readonly Color32[] Crown = {
        new(139,12,45,255), new(28,48,147,255), new(36,29,48,255), new(152,51,14,255),
        new(0,103,75,255), new(106,25,130,255), new(12,71,103,255), new(69,34,129,255)
    };

    internal static (Color panel, Color stripe) Colors(ShipSpec spec,int scheme)
    {
        if (scheme==1) return (new Color(.19f,.25f,.36f),Night[(int)spec.hull]);
        if (scheme==2) return (Flare[(int)spec.hull],new Color(.10f,.12f,.21f));
        if (scheme==3) return (new Color(1,.79f,.31f),Crown[(int)spec.hull]);
        return (Color.white,spec.color);
    }

    internal void Paint(ShipSpec spec,int scheme)
    {
        var colors=Colors(spec,scheme);
        shellPaint.SetVector(PanelTint,colors.panel);
        shellPaint.SetColor(Tint,colors.stripe);
        hull.SetPropertyBlock(shellPaint);
        ExhaustColor=RaceArt.Fleet[spec.hull].glow;
        paint.SetColor(Tint,ExhaustColor);
    }

    // 塗装と噴射光の設定を残し、被弾した機体の外装だけを発光させる。
    internal void SetHeat(float amount)
    {
        if (heat==amount) return;
        heat=amount;
        shellPaint.SetFloat(Heat,heat);
        hull.SetPropertyBlock(shellPaint);
    }

    public void Select(ShipSpec spec,int scheme)
    {
        Design design = RaceArt.Fleet[spec.hull];
        WingTip = design.wingTip;
        Nozzles = design.nozzles;
        if (hullFilter.sharedMesh != design.body)
        {
            hull.name = design.body.name;
            jets.name = design.exhaust.name;
            hullFilter.sharedMesh = design.body;
            jetFilter.sharedMesh = design.exhaust;
        }
        Paint(spec,scheme);
        jets.SetPropertyBlock(paint);
    }

    public void SetEngines(bool enabled)
    {
        if (!enabled) Ignition=0;
        if (!enabled && Rolling) EndRoll();
        if (enabled && !hull.enabled) hull.enabled=true;
        if (jets.enabled != enabled) jets.enabled = enabled;
    }

    // 赤いゲート専用。親の進行方向、照準、筒の吸着角、カメラは回さない。
    internal void StartRoll(float steer, bool wall)
    {
        rollStart = Time.time;
        turn = steer < -.1f ? 360f : -360f;
        lift = wall ? WingTip.x - .3f : 0;
    }

    // 同じ曲線を翼端の残光にも使い、フレーム間隔が長くても円弧を滑らかに保つ。
    internal void RollPose(float age, out Vector3 offset, out Quaternion rotation)
    {
        float t = Mathf.Clamp01(age / RollDuration);
        float rise = Mathf.SmoothStep(0, lift, Mathf.Min(t, 1-t) / .20f);
        offset = Vector3.up * rise;
        rotation = Quaternion.AngleAxis(turn * (.36f*t + .64f*Mathf.SmoothStep(0,1,t)), Vector3.forward);
    }

    void Pose(Vector3 offset, Quaternion rotation)
    {
        hull.transform.SetLocalPositionAndRotation(offset, rotation);
        jets.transform.SetLocalPositionAndRotation(offset, rotation);
    }

    void EndRoll()
    {
        rollStart = -1f;
        Pose(Vector3.zero, Quaternion.identity);
    }

    public void Drive(float speed, bool boost, bool brake, float surge=0, float turbo=0, float jetAge=-1)
    {
        if (Rolling)
        {
            float age = RollAge;
            if (age >= RollDuration + WakeDuration) EndRoll();
            else if (age >= RollDuration) Pose(Vector3.zero, Quaternion.identity);
            else
            {
                RollPose(age, out var offset, out var rotation);
                Pose(offset, rotation);
            }
        }
        float length = brake ? .36f : 1.42f + speed * 2.08f + (boost ? 1.78f : 0f) + surge*2.2f;
        // 初速やカメラとは独立。点火の放射を開いてから、後方への長い噴流にまとめる。
        Ignition=0;
        if (jetAge>=0 && boost && !brake)
        {
            float gather=Mathf.SmoothStep(0,1,(jetAge-.085f)/.135f);
            Ignition=Mathf.SmoothStep(.22f,1,jetAge/.06f)*(1-gather);
            length=Mathf.Lerp(1.65f,length+1.3f+turbo*1.6f,gather);
        }
        paint.SetFloat(Length,length);
        paint.SetFloat(Turbo,turbo);
        paint.SetFloat(JetBurst,Ignition);
        paint.SetFloat(Reverse, brake ? 1f : 0f);
        jets.SetPropertyBlock(paint);
    }
}
