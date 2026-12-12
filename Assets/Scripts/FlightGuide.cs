using UnityEngine;

// 前方だけを描く。中央の光は機首の下からコースへ合流し、左右の光は誘導灯の位置を通る。
// 開けた区間に床や衝突判定は作らない。3本とも同じ動的メッシュで描画する。
public sealed class FlightGuide
{
    const int Samples = 103;
    const float Step = 8f;
    const float Horizon = (Samples - 1) * Step;
    const int Rows = Samples * 3;
    readonly Mesh mesh;
    readonly MeshRenderer renderer;
    readonly Vector3[] centers = new Vector3[Rows];
    readonly Vector3[] vertices = new Vector3[Rows * 2];
    readonly Vector2[] uv = new Vector2[Rows * 2];
    readonly Vector2[] style = new Vector2[Rows * 2];

    public FlightGuide(Track track)
    {
        mesh = RaceArt.Own(new Mesh { name = "Flight guide" });
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        int[] indices = new int[3 * (Samples - 1) * 6];
        int n = 0;
        for (int strip = 0; strip < 3; strip++)
        for (int i = 0; i < Samples - 1; i++)
        {
            int a = (strip * Samples + i) * 2;
            indices[n++] = a; indices[n++] = a+2; indices[n++] = a+1;
            indices[n++] = a+1; indices[n++] = a+2; indices[n++] = a+3;
        }
        mesh.triangles = indices;
        var material = RaceArt.Own(new Material(Resources.Load<Shader>("FlightGuide")));
        renderer = AeroMesh.Put(track.transform, mesh, material);
    }

    // 深いカーブでも矢印や復帰ラインの先端を操縦ボタンと機体の上に収める。
    public static Vector2 LimitCue(Vector2 pt, float width, float height)
    {
        float bottom = Mathf.Lerp(.68f, .49f, Mathf.InverseLerp(width-height*.55f, width-height*.43f, pt.x));
        if (Mathf.Abs(pt.x-width*.5f) < height*.28f) bottom = .566f;
        pt.y = Mathf.Clamp(pt.y, height*.161f, height*bottom);
        return pt;
    }

    public void Draw(Camera cam, HoverShip ship, bool visible)
    {
        renderer.enabled = visible;
        if (!visible) return;

        var t = ship.track;
        var eye = cam.transform.position;
        var forward = cam.transform.forward;
        float height = 2 * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f);
        float join = Mathf.Max(1, t.GuideDistance(ship.Progress, ship.Speed));
        float goalS = ship.Progress + join;
        var goal = t.Point(goalS, 0, -8 * (1 - t.TubeAmount(goalS)));
        var toGoal = goal - eye;
        float goalDepth = Mathf.Max(12, Vector3.Dot(toGoal, forward));
        var launch = forward - cam.transform.up * (height * .096f);
        var goalRay = toGoal / goalDepth;

        // コースを大きく外れたときは、遠方の折り返しを消し、画面端の矢印までを結ぶ。
        var cue = cam.WorldToScreenPoint(t.Point(goalS, 0, 0));
        float w = cam.pixelWidth, h = cam.pixelHeight;
        var center = new Vector2(w*.5f, h*.48f);
        var delta = new Vector2(cue.x, h-cue.y) - center;
        if (cue.z <= 0) delta = -delta.normalized * w;
        float extent = Mathf.Max(Mathf.Abs(delta.x)/(w*.37f), Mathf.Abs(delta.y)/(h*.26f));
        float recovery = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.5f, .84f, extent));
        if (recovery > 0)
        {
            var end = LimitCue(center + delta / Mathf.Max(1, extent), w, h);
            var point = cam.ScreenToWorldPoint(new Vector3(end.x, h-end.y, goalDepth));
            goalRay = Vector3.Lerp(goalRay, (point-eye)/goalDepth, recovery);
        }
        var lateral = Vector3.Project(goalRay, cam.transform.right);
        float entryFade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(30, 107, join));
        for (int i = 0; i < Samples; i++)
        {
            float d = i * Step;
            float s = ship.Progress + d;
            t.Frame(s, out var p, out _, out var right, out var up);
            float tube = t.TubeAmount(s);
            var edge = right * (.9f * Mathf.Lerp(Track.OpenHalfW, Track.TubeR, tube));
            centers[i] = p - edge;
            centers[i + Samples] = p + edge;
            // 手前はカメラから見た方向を補間する。経路の高さが大きく変わっても、
            // 入口より手前で光が矢印を追い越し、折り返して見えることを防ぐ。
            float u = Mathf.Min(1, d / join);
            float blend = Mathf.SmoothStep(0, 1, u);
            var ray = Vector3.Lerp(launch, goalRay, blend) - lateral * (.45f * blend * (1 - blend));
            centers[i + 2 * Samples] = d < join
                ? eye + ray * Mathf.Lerp(8, goalDepth, u)
                : p - up * (8 * (1 - tube));
        }

        // 画面での太さをそろえ、近くの線が照準や敵機を隠さないようにする。
        for (int i = 0; i < Samples; i++)
        {
            float d = i * Step;
            float s = ship.Progress + d;
            float open = t.InTube(s) ? 0 : 1;
            float fade = open * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Horizon, 510, d));
            for (int strip = 0; strip < 3; strip++)
            {
                bool main = strip == 2;
                int row = i + Samples * strip;
                var p = centers[row];
                var tangent = centers[row + (i < Samples-1 ? 1 : 0)] - centers[row - (i > 0 ? 1 : 0)];
                var view = p - eye;
                float depth = Mathf.Max(0, Vector3.Dot(view, forward));
                var cross = Vector3.Cross(view, tangent).normalized;
                float radius = main ? Mathf.Lerp(.0115f, .0052f, d/380f) : .0056f;
                var side = cross * (height * depth * radius);
                int j = row * 2;
                vertices[j] = p - side;
                vertices[j+1] = p + side;
                // 中央の光は常に先へ流す。両端の明滅位置は誘導灯に固定。
                float along = main ? d : t.Wrap(s);
                uv[j] = new Vector2(-1, along);
                uv[j+1] = new Vector2(1, along);
                float a = fade * Mathf.InverseLerp(6, 28, depth);
                if (main)
                {
                    float tail = Mathf.InverseLerp(.79f * join, .97f * join, d);
                    a *= entryFade * Mathf.InverseLerp(8, 34, d) * (1 - recovery * tail);
                }
                style[j] = style[j+1] = new Vector2(a, main ? 1 : 0);
            }
        }
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.uv2 = style;
        mesh.bounds = new Bounds(eye, Vector3.one * 2300f);
    }
}
