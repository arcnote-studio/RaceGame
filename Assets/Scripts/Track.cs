using System.Collections.Generic;
using UnityEngine;

// 仮コース。制御点をなめらかにつないだ周回コースを作り、
// 「スタートから何m地点か（s）」と「中心から左右に何mずれているか（x）」で位置を表す。
public class Track : MonoBehaviour
{
    public float halfWidth = 28f;     // 道幅の半分（m）。射撃を見据えて広め
    public const float GroundY = -60f; // 地面の高さ

    public float Length { get; private set; }

    const float Step = 1f; // コース情報を何mごとに持つか
    Vector3[] pos, fwd, right, up;
    float[] curv;
    int count;

    // トンネル区間（スタートからの距離 m）
    readonly List<Vector2> tunnels = new List<Vector2>();

    // 周回コースの形（x, 高さ, z）。だいたい 5km で 1周 30秒ちょっと。
    static readonly Vector3[] ControlPoints =
    {
        new Vector3(0, 0, -250),
        new Vector3(0, 0, 150),
        new Vector3(0, 0, 600),
        new Vector3(80, 8, 1050),
        new Vector3(350, 25, 1280),
        new Vector3(750, 35, 1250),
        new Vector3(950, 20, 950),
        new Vector3(850, 5, 650),
        new Vector3(1000, 0, 350),
        new Vector3(1350, 15, 150),
        new Vector3(1460, 35, -250),
        // 急カーブ（ドリフト向け）
        new Vector3(1480, 45, -430),
        new Vector3(1390, 55, -480),
        new Vector3(1200, 55, -640),
        new Vector3(750, 45, -820),
        new Vector3(450, 25, -650),
        new Vector3(200, 10, -620),
        new Vector3(40, 2, -480),
    };

    public void Build()
    {
        BuildSamples(ControlPoints);
        tunnels.Clear();
        tunnels.Add(new Vector2(320f, 820f));
        tunnels.Add(new Vector2(Length * 0.62f, Length * 0.70f));
        BuildMeshes();
    }

    // ---------------- コースの形の計算 ----------------

    static Vector3 Centripetal(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t0 = 0f;
        float t1 = t0 + Mathf.Sqrt((p1 - p0).magnitude);
        float t2 = t1 + Mathf.Sqrt((p2 - p1).magnitude);
        float t3 = t2 + Mathf.Sqrt((p3 - p2).magnitude);
        float tt = Mathf.Lerp(t1, t2, t);
        Vector3 a1 = (t1 - tt) / (t1 - t0) * p0 + (tt - t0) / (t1 - t0) * p1;
        Vector3 a2 = (t2 - tt) / (t2 - t1) * p1 + (tt - t1) / (t2 - t1) * p2;
        Vector3 a3 = (t3 - tt) / (t3 - t2) * p2 + (tt - t2) / (t3 - t2) * p3;
        Vector3 b1 = (t2 - tt) / (t2 - t0) * a1 + (tt - t0) / (t2 - t0) * a2;
        Vector3 b2 = (t3 - tt) / (t3 - t1) * a2 + (tt - t1) / (t3 - t1) * a3;
        return (t2 - tt) / (t2 - t1) * b1 + (tt - t1) / (t2 - t1) * b2;
    }

    void BuildSamples(Vector3[] cp)
    {
        // 1) 細かい折れ線にする
        var dense = new List<Vector3>();
        int n = cp.Length;
        const int Sub = 400;
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = cp[(i - 1 + n) % n], p1 = cp[i], p2 = cp[(i + 1) % n], p3 = cp[(i + 2) % n];
            for (int k = 0; k < Sub; k++) dense.Add(Centripetal(p0, p1, p2, p3, k / (float)Sub));
        }
        dense.Add(dense[0]);

        // 2) 1m ごとに等間隔で取り直す
        var cum = new float[dense.Count];
        for (int i = 1; i < dense.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(dense[i - 1], dense[i]);
        float total = cum[dense.Count - 1];
        count = Mathf.RoundToInt(total / Step);
        Length = count * Step;
        float scale = total / Length;

        pos = new Vector3[count];
        int j = 0;
        for (int i = 0; i < count; i++)
        {
            float d = i * Step * scale;
            while (j < dense.Count - 2 && cum[j + 1] < d) j++;
            float t = Mathf.InverseLerp(cum[j], cum[j + 1], d);
            pos[i] = Vector3.Lerp(dense[j], dense[j + 1], t);
        }

        // 3) 向き・曲がり具合・バンク（カーブでの傾き）
        fwd = new Vector3[count];
        right = new Vector3[count];
        up = new Vector3[count];
        curv = new float[count];
        var heading = new float[count];
        for (int i = 0; i < count; i++)
        {
            fwd[i] = (pos[(i + 1) % count] - pos[(i - 1 + count) % count]).normalized;
            heading[i] = Mathf.Atan2(fwd[i].x, fwd[i].z);
        }
        var rawK = new float[count];
        for (int i = 0; i < count; i++)
        {
            float a = heading[(i - 2 + count) % count], b = heading[(i + 2) % count];
            rawK[i] = Mathf.DeltaAngle(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg) * Mathf.Deg2Rad / (4f * Step);
        }
        const int Win = 25; // 曲がり具合をなめらかにする幅
        for (int i = 0; i < count; i++)
        {
            float sum = 0f;
            for (int k = -Win; k <= Win; k++) sum += rawK[(i + k + count) % count];
            curv[i] = sum / (2 * Win + 1);
        }
        float maxK = 0f; int maxAt = 0;
        for (int i = 0; i < count; i++) if (Mathf.Abs(curv[i]) > maxK) { maxK = Mathf.Abs(curv[i]); maxAt = i; }
        Debug.Log($"[Track] length={Length:0}m  tightest radius={1f / Mathf.Max(maxK, 1e-5f):0}m at s={maxAt}");
        for (int i = 0; i < count; i++)
        {
            Vector3 f = fwd[i];
            Vector3 rFlat = Vector3.Cross(Vector3.up, f).normalized;
            Vector3 u = Vector3.Cross(f, rFlat).normalized;
            // 右カーブでは右側が低くなるように傾ける
            float bank = Mathf.Clamp(curv[i] * 5000f, -22f, 22f);
            var q = Quaternion.AngleAxis(-bank, f);
            right[i] = q * rFlat;
            up[i] = q * u;
        }
    }

    public float Wrap(float s)
    {
        s %= Length;
        if (s < 0) s += Length;
        return s;
    }

    public void Frame(float s, out Vector3 p, out Vector3 f, out Vector3 r, out Vector3 u)
    {
        s = Wrap(s);
        float fi = s / Step;
        int i = Mathf.FloorToInt(fi) % count;
        int i2 = (i + 1) % count;
        float t = fi - Mathf.Floor(fi);
        p = Vector3.Lerp(pos[i], pos[i2], t);
        f = Vector3.Lerp(fwd[i], fwd[i2], t).normalized;
        r = Vector3.Lerp(right[i], right[i2], t).normalized;
        u = Vector3.Lerp(up[i], up[i2], t).normalized;
    }

    // 曲がり具合（1/半径）。正なら右カーブ。
    public float Curvature(float s)
    {
        s = Wrap(s);
        return curv[Mathf.FloorToInt(s / Step) % count];
    }

    public bool InTunnel(float s, float margin = 0f)
    {
        s = Wrap(s);
        foreach (var t in tunnels)
            if (s > t.x - margin && s < t.y + margin) return true;
        return false;
    }

    public Bounds GetBounds()
    {
        var b = new Bounds(pos[0], Vector3.zero);
        foreach (var p in pos) b.Encapsulate(p);
        return b;
    }

    // 指定した点がコースから水平距離でどれだけ離れているか（大まかな値）
    public float DistanceToTrackXZ(Vector3 q)
    {
        float best = float.MaxValue;
        for (int i = 0; i < count; i += 10)
        {
            float dx = pos[i].x - q.x, dz = pos[i].z - q.z;
            float d = dx * dx + dz * dz;
            if (d < best) best = d;
        }
        return Mathf.Sqrt(best);
    }

    // ---------------- 見た目（メッシュ）作り ----------------

    void BuildMeshes()
    {
        float hw = halfWidth;

        // 路面: テクスチャを約20mごとに繰り返す
        float repeat = Length / Mathf.Round(Length / 20f);
        var road = new MeshBuilder();
        var skirt = new MeshBuilder();
        var rail = new MeshBuilder();
        const float MStep = 2f;
        int rows = Mathf.CeilToInt(Length / MStep);
        for (int i = 0; i <= rows; i++)
        {
            float s = Mathf.Min(i * MStep, Length);
            Frame(s, out var p, out _, out var r, out var u);
            road.verts.Add(p - r * hw); road.verts.Add(p + r * hw);
            road.normals.Add(u); road.normals.Add(u);
            road.uvs.Add(new Vector2(0, s / repeat)); road.uvs.Add(new Vector2(1, s / repeat));

            // 路面の厚み（下に向かう側面）
            skirt.verts.Add(p - r * hw); skirt.verts.Add(p - r * hw - u * 1.5f);
            skirt.verts.Add(p + r * hw); skirt.verts.Add(p + r * hw - u * 1.5f);
            for (int k = 0; k < 4; k++) { skirt.normals.Add(u); skirt.uvs.Add(Vector2.zero); }

            // 両端の光るガードレール
            Vector3 lb = p - r * (hw + 0.3f), rb = p + r * (hw + 0.3f);
            rail.verts.Add(lb); rail.verts.Add(lb + u * 0.9f);
            rail.verts.Add(rb); rail.verts.Add(rb + u * 0.9f);
            for (int k = 0; k < 4; k++) { rail.normals.Add(u); rail.uvs.Add(Vector2.zero); }

            if (i > 0)
            {
                int a = (i - 1) * 2, b = i * 2;
                road.tris.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                int c = (i - 1) * 4, d = i * 4;
                for (int side = 0; side < 2; side++)
                {
                    int o = side * 2;
                    skirt.tris.AddRange(new[] { c + o, d + o, d + o + 1, c + o, d + o + 1, c + o + 1 });
                    rail.tris.AddRange(new[] { c + o, d + o, d + o + 1, c + o, d + o + 1, c + o + 1 });
                }
            }
        }
        road.ToObject("Road", Mats.Clone("Road", Mats.RoadTexture()), transform);
        skirt.ToObject("RoadSide", Mats.Get("Dark"), transform);
        rail.ToObject("Rails", Mats.Get("GlowCyan"), transform);

        // トンネル（筒）
        var tube = new MeshBuilder();
        const int Seg = 20;
        const float R = 36f;
        float tubeRepeat = 12f;
        foreach (var t in tunnels)
        {
            int start = tube.verts.Count;
            int tr = Mathf.CeilToInt((t.y - t.x) / MStep);
            for (int i = 0; i <= tr; i++)
            {
                float s = Mathf.Min(t.x + i * MStep, t.y);
                Frame(s, out var p, out _, out var r, out var u);
                Vector3 c = p + u * 8f;
                for (int k = 0; k <= Seg; k++)
                {
                    float th = k / (float)Seg * Mathf.PI * 2f;
                    Vector3 dir = r * Mathf.Cos(th) + u * Mathf.Sin(th);
                    tube.verts.Add(c + dir * R);
                    tube.normals.Add(-dir);
                    tube.uvs.Add(new Vector2(k / (float)Seg * 6f, s / tubeRepeat));
                }
                if (i > 0)
                {
                    int a = start + (i - 1) * (Seg + 1), b = start + i * (Seg + 1);
                    for (int k = 0; k < Seg; k++)
                        tube.tris.AddRange(new[] { a + k, b + k, b + k + 1, a + k, b + k + 1, a + k + 1 });
                }
            }
        }
        tube.ToObject("Tunnels", Mats.Clone("Tunnel", Mats.TunnelTexture()), transform);

        // ゲート（コースをまたぐ門）と、コースを支える柱
        var gateA = new MeshBuilder();
        var gateB = new MeshBuilder();
        var pillars = new MeshBuilder();
        int gi = 0;
        for (float s = 60f; s < Length - 60f; s += 120f)
        {
            if (InTunnel(s, 20f)) continue;
            Frame(s, out var p, out var f, out var r, out var u);
            var rot = Quaternion.LookRotation(f, u);
            var mb = (gi++ % 2 == 0) ? gateA : gateB;
            float px = hw + 2.5f;
            mb.AddBox(p - r * px + u * 7f, rot, new Vector3(1.4f, 14f, 1.4f));
            mb.AddBox(p + r * px + u * 7f, rot, new Vector3(1.4f, 14f, 1.4f));
            mb.AddBox(p + u * 14f, rot, new Vector3(px * 2f + 1.4f, 1.0f, 1.0f));
        }
        for (float s = 0f; s < Length; s += 60f)
        {
            if (InTunnel(s, 10f)) continue;
            Frame(s, out var p, out _, out _, out var u);
            Vector3 top = p - u * 1.5f;
            float h = top.y - GroundY;
            if (h < 2f) continue;
            pillars.AddBox(new Vector3(top.x, GroundY + h * 0.5f, top.z), Quaternion.identity, new Vector3(4f, h, 4f));
        }
        gateA.ToObject("GatesCyan", Mats.Get("GlowCyan"), transform);
        gateB.ToObject("GatesMagenta", Mats.Get("GlowMagenta"), transform);
        pillars.ToObject("Pillars", Mats.Get("Building"), transform);

        // スタートライン
        var startLine = new MeshBuilder();
        {
            Frame(0f, out var p, out var f, out var r, out var u);
            var rot = Quaternion.LookRotation(f, u);
            // 白黒の市松模様
            for (int k = 0; k < 12; k++)
                for (int m = 0; m < 2; m++)
                {
                    if ((k + m) % 2 == 1) continue;
                    float cw = hw * 2f / 12f;
                    Vector3 c = p + r * (-hw + cw * (k + 0.5f)) + f * (m - 0.5f) * 1.5f + u * 0.03f;
                    startLine.AddBox(c, rot, new Vector3(cw, 0.02f, 1.5f));
                }
            startLine.AddBox(p - r * (hw + 3f) + u * 9f, rot, new Vector3(2f, 18f, 2f));
            startLine.AddBox(p + r * (hw + 3f) + u * 9f, rot, new Vector3(2f, 18f, 2f));
            startLine.AddBox(p + u * 18f, rot, new Vector3(hw * 2f + 8f, 3f, 2f));
        }
        startLine.ToObject("StartLine", Mats.Get("GlowWhite"), transform);
    }
}
