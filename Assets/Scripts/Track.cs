using System.Collections.Generic;
using UnityEngine;

// 空中を飛ぶコース。
// 中心線（なめらかな曲線）に沿って「飛べる空間」が続く。位置は
//   s = スタートから何m進んだか, x = 中心から左右のずれ, y = 中心から上下のずれ
// で表す。飛べる空間の断面は楕円で、チューブ区間では円（筒の中）、開けた区間では横長になる。
public class Track : MonoBehaviour
{
    public const float GroundY = -110f; // 地面の高さ

    // 飛べる範囲（楕円の半径）
    public const float OpenHalfW = 170f, OpenHalfH = 95f; // 開けた区間
    public const float TubeR = 49f;                      // チューブ区間（見た目の筒はこれより少し大きい）
    const float TubeVisualR = 50f;
    const float Blend = 400f;                            // 区間の切り替わりの長さ
    const float Funnel = 50f;                            // 入口の何m手前で筒の大きさになるか

    public float Length { get; private set; }
    public const float HScale = 1.28f; // コースの形を水平方向に広げる倍率（1周およそ50秒に）

    const float Step = 1f;
    Vector3[] pos, fwd, right, up;
    float[] curvH, curvV;
    int count;

    readonly List<Vector2> tubes = new List<Vector2>();

    // コースの形（x, 高さ, z）。高低差を大きくして、上下にも飛び回れるように。
    static readonly Vector3[] ControlPoints =
    {
        new Vector3(0, 60, -300),
        new Vector3(0, 62, 200),
        new Vector3(0, 75, 600),
        new Vector3(110, 115, 1000),
        new Vector3(420, 160, 1220),
        new Vector3(820, 150, 1160),
        new Vector3(1020, 95, 900),
        new Vector3(960, 45, 600),
        new Vector3(1110, 35, 300),
        new Vector3(1420, 65, 150),
        new Vector3(1570, 120, -200),
        new Vector3(1420, 170, -620),
        new Vector3(1010, 150, -820),
        new Vector3(610, 90, -760),
        new Vector3(310, 50, -660),
        new Vector3(80, 55, -560),
    };

    public void Build()
    {
        var cp = new Vector3[ControlPoints.Length];
        for (int i = 0; i < cp.Length; i++)
            cp[i] = new Vector3(ControlPoints[i].x * HScale, ControlPoints[i].y, ControlPoints[i].z * HScale);
        BuildSamples(cp);
        tubes.Clear();
        tubes.Add(new Vector2(450f * HScale, 1050f * HScale));
        tubes.Add(new Vector2(Length * 0.42f, Length * 0.52f));
        tubes.Add(new Vector2(Length * 0.76f, Length * 0.84f));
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
        var dense = new List<Vector3>();
        int n = cp.Length;
        const int Sub = 400;
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = cp[(i - 1 + n) % n], p1 = cp[i], p2 = cp[(i + 1) % n], p3 = cp[(i + 2) % n];
            for (int k = 0; k < Sub; k++) dense.Add(Centripetal(p0, p1, p2, p3, k / (float)Sub));
        }
        dense.Add(dense[0]);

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

        fwd = new Vector3[count];
        right = new Vector3[count];
        up = new Vector3[count];
        var heading = new float[count];
        var elev = new float[count];
        for (int i = 0; i < count; i++)
        {
            fwd[i] = (pos[(i + 1) % count] - pos[(i - 1 + count) % count]).normalized;
            heading[i] = Mathf.Atan2(fwd[i].x, fwd[i].z);
            elev[i] = Mathf.Asin(Mathf.Clamp(fwd[i].y, -1f, 1f));
            right[i] = Vector3.Cross(Vector3.up, fwd[i]).normalized;
            up[i] = Vector3.Cross(fwd[i], right[i]).normalized;
        }
        curvH = Smooth(i => Mathf.DeltaAngle(heading[(i - 2 + count) % count] * Mathf.Rad2Deg, heading[(i + 2) % count] * Mathf.Rad2Deg) * Mathf.Deg2Rad / (4f * Step));
        curvV = Smooth(i => (elev[(i + 2) % count] - elev[(i - 2 + count) % count]) / (4f * Step));

        float maxK = 0f;
        for (int i = 0; i < count; i++) maxK = Mathf.Max(maxK, Mathf.Abs(curvH[i]), Mathf.Abs(curvV[i]));
        Debug.Log($"[Track] length={Length:0}m  tightest radius={1f / Mathf.Max(maxK, 1e-5f):0}m");
    }

    float[] Smooth(System.Func<int, float> raw)
    {
        var r = new float[count];
        for (int i = 0; i < count; i++) r[i] = raw(i);
        var o = new float[count];
        const int Win = 25;
        for (int i = 0; i < count; i++)
        {
            float sum = 0f;
            for (int k = -Win; k <= Win; k++) sum += r[(i + k + count) % count];
            o[i] = sum / (2 * Win + 1);
        }
        return o;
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

    // コース上の点 (s, x, y) を世界の座標に
    public Vector3 Point(float s, float x, float y)
    {
        Frame(s, out var p, out _, out var r, out var u);
        return p + r * x + u * y;
    }

    // 左右の曲がり具合（正なら右カーブ）と、上下の曲がり具合（正なら上向きに曲がる）
    public float CurvatureH(float s) => curvH[Mathf.FloorToInt(Wrap(s) / Step) % count];
    public float CurvatureV(float s) => curvV[Mathf.FloorToInt(Wrap(s) / Step) % count];

    // チューブらしさ（1=チューブの中, 0=開けた区間）
    public float TubeAmount(float s)
    {
        s = Wrap(s);
        float best = 0f;
        foreach (var t in tubes)
        {
            float d;
            // チューブの入口の少し手前で、飛べる範囲が筒の大きさまで狭まり終わるようにする（漏斗）
            float a0 = t.x - Funnel, a1 = t.y + Funnel;
            if (s >= a0 && s <= a1) d = 0f;
            else d = Mathf.Min(Mathf.Abs(s - a0), Mathf.Abs(s - a1), Mathf.Abs(s + Length - a0), Mathf.Abs(s - Length - a1));
            best = Mathf.Max(best, 1f - Mathf.Clamp01(d / Blend));
        }
        return Mathf.SmoothStep(0f, 1f, best);
    }

    public bool InTube(float s, float margin = 0f)
    {
        s = Wrap(s);
        foreach (var t in tubes)
            if (s > t.x - margin && s < t.y + margin) return true;
        return false;
    }

    // 飛べる範囲（楕円の半径）
    public Vector2 Bounds2D(float s)
    {
        float t = TubeAmount(s);
        return new Vector2(Mathf.Lerp(OpenHalfW, TubeR, t), Mathf.Lerp(OpenHalfH, TubeR, t));
    }

    // 飛べる範囲の形。開けた区間はほぼ四角（角の丸い長方形）、チューブは円。
    // 返す値が大きいほど四角に近い（2なら楕円）
    public float BoundsPower(float s) => Mathf.Lerp(8f, 2f, TubeAmount(s));

    // 位置 (x, y) が範囲のどれくらい外か（1以下なら内側）
    public static float BoundsRatio(Vector2 p, Vector2 bd, float pw)
    {
        float qx = Mathf.Abs(p.x) / bd.x, qy = Mathf.Abs(p.y) / bd.y;
        return Mathf.Pow(Mathf.Pow(qx, pw) + Mathf.Pow(qy, pw), 1f / pw);
    }

    // 範囲の縁での外向きの向き
    public static Vector2 BoundsNormal(Vector2 p, Vector2 bd, float pw)
    {
        float qx = Mathf.Abs(p.x) / bd.x, qy = Mathf.Abs(p.y) / bd.y;
        return new Vector2(Mathf.Sign(p.x) * Mathf.Pow(qx, pw - 1f) / bd.x, Mathf.Sign(p.y) * Mathf.Pow(qy, pw - 1f) / bd.y).normalized;
    }

    public Bounds GetBounds()
    {
        var b = new Bounds(pos[0], Vector3.zero);
        foreach (var p in pos) b.Encapsulate(p);
        return b;
    }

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
        const float MStep = 2f;

        // 開けた区間の床（目印になる道）。チューブの中には作らない
        float repeat = 20f;
        var floor = new MeshBuilder();
        var skirt = new MeshBuilder();
        var edge = new MeshBuilder();
        int rows = Mathf.CeilToInt(Length / MStep);
        bool prevOn = false;
        for (int i = 0; i <= rows; i++)
        {
            float s = Mathf.Min(i * MStep, Length);
            bool on = !InTube(s, -1f);
            if (on)
            {
                Frame(s, out var p, out _, out var r, out var u);
                var bd = Bounds2D(s);
                float hw = bd.x * 0.85f;
                Vector3 c = p - u * (bd.y + 2f);
                int vi = floor.verts.Count;
                floor.verts.Add(c - r * hw); floor.verts.Add(c + r * hw);
                floor.normals.Add(u); floor.normals.Add(u);
                floor.uvs.Add(new Vector2(0, s / repeat)); floor.uvs.Add(new Vector2(1, s / repeat));
                int si = skirt.verts.Count;
                skirt.verts.Add(c - r * hw); skirt.verts.Add(c - r * hw - u * 1.5f);
                skirt.verts.Add(c + r * hw); skirt.verts.Add(c + r * hw - u * 1.5f);
                for (int k = 0; k < 4; k++) { skirt.normals.Add(u); skirt.uvs.Add(Vector2.zero); }
                int ei = edge.verts.Count;
                edge.verts.Add(c - r * (hw + 0.3f)); edge.verts.Add(c - r * (hw + 0.3f) + u * 0.8f);
                edge.verts.Add(c + r * (hw + 0.3f)); edge.verts.Add(c + r * (hw + 0.3f) + u * 0.8f);
                for (int k = 0; k < 4; k++) { edge.normals.Add(u); edge.uvs.Add(Vector2.zero); }
                if (prevOn)
                {
                    int a = vi - 2, b = vi;
                    floor.tris.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                    for (int side = 0; side < 2; side++)
                    {
                        int o = side * 2;
                        int c0 = si - 4 + o, d0 = si + o;
                        skirt.tris.AddRange(new[] { c0, d0, d0 + 1, c0, d0 + 1, c0 + 1 });
                        int c1 = ei - 4 + o, d1 = ei + o;
                        edge.tris.AddRange(new[] { c1, d1, d1 + 1, c1, d1 + 1, c1 + 1 });
                    }
                }
            }
            prevOn = on;
        }
        floor.ToObject("Floor", Mats.Clone("Road", Mats.RoadTexture()), transform);
        skirt.ToObject("FloorSide", Mats.Get("Dark"), transform);
        edge.ToObject("FloorEdge", Mats.Get("GlowCyan"), transform);

        // チューブ（筒）
        var tube = new MeshBuilder();
        const int Seg = 24;
        float tubeRepeat = 12f;
        foreach (var t in tubes)
        {
            int start = tube.verts.Count;
            int tr = Mathf.CeilToInt((t.y - t.x) / MStep);
            for (int i = 0; i <= tr; i++)
            {
                float s = Mathf.Min(t.x + i * MStep, t.y);
                Frame(s, out var p, out _, out var r, out var u);
                for (int k = 0; k <= Seg; k++)
                {
                    float th = k / (float)Seg * Mathf.PI * 2f;
                    Vector3 dir = r * Mathf.Cos(th) + u * Mathf.Sin(th);
                    tube.verts.Add(p + dir * TubeVisualR);
                    tube.normals.Add(-dir);
                    tube.uvs.Add(new Vector2(k / (float)Seg * 8f, s / tubeRepeat));
                }
                if (i > 0)
                {
                    int a = start + (i - 1) * (Seg + 1), b = start + i * (Seg + 1);
                    for (int k = 0; k < Seg; k++)
                        tube.tris.AddRange(new[] { a + k, b + k, b + k + 1, a + k, b + k + 1, a + k + 1 });
                }
            }
        }
        tube.ToObject("Tubes", Mats.Clone("Tunnel", Mats.TunnelTexture()), transform);

        // 輪はチューブの入口・出口だけに置く（開けた区間には置かない）
        var ringA = new MeshBuilder();
        var ringB = new MeshBuilder();
        foreach (var t in tubes)
        {
            AddRing(ringA, t.x, new Vector2(TubeVisualR + 1f, TubeVisualR + 1f), 3f);
            AddRing(ringA, t.y, new Vector2(TubeVisualR + 1f, TubeVisualR + 1f), 3f);
            // 入口・出口の手前の漏斗を示す輪
            for (int k = 0; k < 1; k++)
            {
                float sa = t.x - Funnel - k * 120f, sb = t.y + Funnel + k * 120f;
                AddRing(ringB, sa, Bounds2D(sa) + new Vector2(2f, 2f), 1.5f);
                AddRing(ringB, sb, Bounds2D(sb) + new Vector2(2f, 2f), 1.5f);
            }
        }
        ringA.ToObject("RingsCyan", Mats.Get("GlowCyan"), transform);
        ringB.ToObject("RingsMagenta", Mats.Get("GlowMagenta"), transform);

        // 床・チューブを支える柱
        var pillars = new MeshBuilder();
        for (float s = 0f; s < Length; s += 70f)
        {
            Frame(s, out var p, out _, out _, out var u);
            float bottomOffset = InTube(s) ? TubeVisualR : Bounds2D(s).y + 3.5f;
            Vector3 top = p - u * bottomOffset;
            float h = top.y - GroundY;
            if (h < 2f) continue;
            pillars.AddBox(new Vector3(top.x, GroundY + h * 0.5f, top.z), Quaternion.identity, new Vector3(5f, h, 5f));
        }
        pillars.ToObject("Pillars", Mats.Get("Building"), transform);

        // スタートゲート
        var startGate = new MeshBuilder();
        AddRing(startGate, 0f, new Vector2(90f, 55f), 3f); // スタート・ゴールの門
        {
            Frame(0f, out var p, out var f, out var r, out var u);
            var rot = Quaternion.LookRotation(f, u);
            var bd = Bounds2D(0f);
            float hw = bd.x * 0.85f;
            Vector3 c = p - u * (bd.y + 2f);
            for (int k = 0; k < 16; k++)
                for (int m = 0; m < 2; m++)
                {
                    if ((k + m) % 2 == 1) continue;
                    float cw = hw * 2f / 16f;
                    startGate.AddBox(c + r * (-hw + cw * (k + 0.5f)) + f * (m - 0.5f) * 2f + u * 0.03f, rot, new Vector3(cw, 0.02f, 2f));
                }
        }
        startGate.ToObject("StartGate", Mats.Get("GlowWhite"), transform);
    }

    // 楕円の輪
    void AddRing(MeshBuilder mb, float s, Vector2 radius, float thick)
    {
        Frame(s, out var p, out var f, out var r, out var u);
        const int Seg = 40;
        for (int k = 0; k < Seg; k++)
        {
            float a0 = k / (float)Seg * Mathf.PI * 2f, a1 = (k + 1) / (float)Seg * Mathf.PI * 2f;
            Vector3 d0 = r * Mathf.Cos(a0) * radius.x + u * Mathf.Sin(a0) * radius.y;
            Vector3 d1 = r * Mathf.Cos(a1) * radius.x + u * Mathf.Sin(a1) * radius.y;
            Vector3 mid = p + (d0 + d1) * 0.5f;
            Vector3 along = d1 - d0;
            var rot = Quaternion.LookRotation(f, Vector3.Cross(along.normalized, f));
            mb.AddBox(mid, rot, new Vector3(along.magnitude + thick * 0.5f, thick, thick));
        }
    }
}
