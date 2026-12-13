using UnityEngine;

// 速度線。コースの周りの空間に細い光の線を置き、機体が追い越したら前方に置き直す。
public class SpeedLines : MonoBehaviour
{
    public HoverShip ship;
    const int Count = 28;
    Transform[] lines;
    float[] sPos;
    Vector2[] offs;

    public void Init(HoverShip s)
    {
        ship = s;
        lines = new Transform[Count];
        sPos = new float[Count];
        offs = new Vector2[Count];
        var mb = new MeshBuilder();
        mb.AddBox(Vector3.zero, Quaternion.identity, Vector3.one);
        var mesh = RaceArt.Own(mb.ToMesh("SpeedLine"));
        var mat = Mats.Get("GlowWhite");
        for (int i = 0; i < Count; i++)
        {
            var go = new GameObject("SpeedLine" + i);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lines[i] = go.transform;
            Respawn(i, Random.Range(20f, 220f));
        }
    }

    void Respawn(int i, float ahead)
    {
        sPos[i] = ship.Progress + ahead;
        // 機体のまわり（少し離れたところ）に置く
        Vector2 bd = ship.track.Bounds2D(sPos[i]);
        float ang = Random.Range(0f, Mathf.PI * 2f);
        float rad = Random.Range(6f, 22f);
        var o = new Vector2(ship.X + Mathf.Cos(ang) * rad, ship.Y + Mathf.Sin(ang) * rad);
        o.x = Mathf.Clamp(o.x, -bd.x, bd.x);
        o.y = Mathf.Clamp(o.y, -bd.y, bd.y);
        offs[i] = o;
    }

    void LateUpdate()
    {
        if (ship == null) return;
        float speed = ship.Speed;
        float sn = Mathf.InverseLerp(90f, 200f, speed);
        bool show = sn > 0.01f;
        for (int i = 0; i < Count; i++)
        {
            if (sPos[i] < ship.Progress - 12f) Respawn(i, Random.Range(120f, 240f));
            var t = lines[i];
            t.gameObject.SetActive(show);
            if (!show) continue;
            ship.track.Frame(sPos[i], out var p, out var f, out var r, out var u);
            t.position = p + r * offs[i].x + u * offs[i].y;
            t.rotation = Quaternion.LookRotation(f, u);
            float thick = 0.04f + sn * 0.05f;
            t.localScale = new Vector3(thick, thick, 2f + sn * 10f + (ship.Boosting ? 6f : 0f));
        }
    }
}
