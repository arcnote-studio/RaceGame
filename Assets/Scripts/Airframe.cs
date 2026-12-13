using UnityEngine;

// 1機につき外装と噴射を各1回で描く。選択中もレース中も同じメッシュを使う。
public sealed class Airframe
{
    public readonly struct Design
    {
        public readonly Mesh body, exhaust;
        public readonly Color glow;
        public Design(Mesh body, Mesh exhaust, Color glow)
        {
            this.body = body;
            this.exhaust = exhaust;
            this.glow = glow;
        }
    }

    readonly MeshRenderer hull, jets;
    readonly MeshFilter hullFilter, jetFilter;
    readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
    static readonly int Tint = Shader.PropertyToID("_Tint");
    static readonly int Length = Shader.PropertyToID("_Length");
    static readonly int Reverse = Shader.PropertyToID("_Reverse");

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
        if (jets.enabled != enabled) jets.enabled = enabled;
    }

    public void Drive(float speed, bool boost, bool brake, float surge=0)
    {
        float length = brake ? .36f : 1.42f + speed * 2.08f + (boost ? 1.78f : 0f) + surge*2.2f;
        paint.SetFloat(Length, length);
        paint.SetFloat(Reverse, brake ? 1f : 0f);
        jets.SetPropertyBlock(paint);
    }
}
