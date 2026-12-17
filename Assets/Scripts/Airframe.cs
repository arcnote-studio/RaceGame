using UnityEngine;

// 1機につき外装と噴射を各1回で描く。選択中もレース中も同じメッシュを使う。
public sealed class Airframe
{
    public readonly struct Design
    {
        public readonly Mesh body, exhaust;
        public readonly Color glow;
        public readonly Vector3 wingTip;
        public Design(Mesh body, Mesh exhaust, Color glow, Vector3 wingTip)
        {
            this.body = body;
            this.exhaust = exhaust;
            this.glow = glow;
            this.wingTip = wingTip;
        }
    }

    readonly MeshRenderer hull, jets;
    readonly MeshFilter hullFilter, jetFilter;
    readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
    static readonly int Tint = Shader.PropertyToID("_Tint");
    static readonly int Length = Shader.PropertyToID("_Length");
    static readonly int Reverse = Shader.PropertyToID("_Reverse");
    internal const float RollDuration = .52f;
    internal const float WakeDuration = .15f;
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

    public void Select(ShipSpec spec)
    {
        Design design = RaceArt.Fleet[spec.hull];
        WingTip = design.wingTip;
        if (hullFilter.sharedMesh != design.body)
        {
            hull.name = design.body.name;
            jets.name = design.exhaust.name;
            hullFilter.sharedMesh = design.body;
            jetFilter.sharedMesh = design.exhaust;
        }
        paint.SetColor(Tint, spec.color);
        hull.SetPropertyBlock(paint);
        paint.SetColor(Tint, design.glow);
        jets.SetPropertyBlock(paint);
    }

    public void SetEngines(bool enabled)
    {
        if (!enabled && Rolling) EndRoll();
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

    public void Drive(float speed, bool boost, bool brake, float surge=0)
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
        paint.SetFloat(Length, length);
        paint.SetFloat(Reverse, brake ? 1f : 0f);
        jets.SetPropertyBlock(paint);
    }
}
