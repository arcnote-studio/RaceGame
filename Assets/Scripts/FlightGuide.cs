using System.Collections.Generic;
using UnityEngine;

// 誘導灯に合わせて空中標識を配置する。全周分を一度だけ組み、前方の標識だけを点灯する。
public sealed class FlightGuide
{
    readonly MeshRenderer renderer;
    readonly Material material;

    public FlightGuide(Track track)
    {
        var mesh = RaceArt.Own(new Mesh { name = "Course signals" });
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var stations = new List<Vector2>();
        var indices = new List<int>();

        // FlightSignals 原画の左下は右折標識（左折は左右反転）、右下は誘導灯の発光部。
        void Sign(float s, Vector3 origin, Vector3 x, Vector3 y, bool turn, bool mirror)
        {
            Rect tile = turn ? new Rect(20, 166, 586, 279) : new Rect(677, 131, 526, 333);
            float l = (mirror ? tile.xMax : tile.xMin) / 1254f;
            float r = (mirror ? tile.xMin : tile.xMax) / 1254f;
            float b = tile.yMin / 1254f, t = tile.yMax / 1254f;
            int j = vertices.Count;
            vertices.Add(origin-x-y); vertices.Add(origin-x+y);
            vertices.Add(origin+x+y); vertices.Add(origin+x-y);
            uv.Add(new Vector2(l,b)); uv.Add(new Vector2(l,t));
            uv.Add(new Vector2(r,t)); uv.Add(new Vector2(r,b));
            for (int k = 0; k < 4; k++) stations.Add(new Vector2(s, turn ? 1 : 0));
            indices.Add(j); indices.Add(j+1); indices.Add(j+2);
            indices.Add(j); indices.Add(j+2); indices.Add(j+3);
        }

        float lastTurnSign = float.NegativeInfinity;
        for (float s = 0; s < track.Length; s += Track.LightSpacing)
        {
            if (track.InTube(s, 65)) continue;
            track.Frame(s, out var p, out var forward, out var right, out var up);
            track.Frame(s-45, out _, out var before, out _, out _);
            track.Frame(s+120, out _, out var after, out _, out _);
            float bend = Vector3.Dot(after - before, right);
            float edge = .9f * track.Bounds2D(s).x;
            if (Mathf.Abs(bend) > .14f)
            {
                // カーブの外側だけに、進入してくる機体へ向けた標識を置く。
                if (s - lastTurnSign < 2 * Track.LightSpacing) continue;
                lastTurnSign = s;
                float side = -Mathf.Sign(bend);
                float size = Mathf.Min(22f, edge * .24f);
                var across = (right - forward * (side * .54f)).normalized;
                var center = p + right * (side * (edge - size - 4)) + up * 4;
                Sign(s, center, across * size, up * (size * .42f), true, bend < 0);
            }
            else
            {
                // 直線では左右一対の光で通過幅と奥行きを示し、中央を空ける。
                for (int side = -1; side <= 1; side += 2)
                {
                    var center = p + right * (side * (edge - 10));
                    Sign(s, center, up * (side * 9), right * (-side * 5.7f), false, false);
                }
            }
        }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, stations);
        mesh.SetTriangles(indices, 0);
        material = RaceArt.Own(new Material(Resources.Load<Shader>("FlightGuide")));
        material.mainTexture = RaceArt.Signals;
        material.SetFloat("_LapLength", track.Length);
        renderer = AeroMesh.Put(track.transform, mesh, material);
    }

    public void Draw(float progress, bool visible)
    {
        renderer.enabled = visible;
        if (visible) material.SetFloat("_Progress", progress);
    }

    // 深いカーブでも進路の矢印を操縦ボタンや機体に重ねない。
    public static Vector2 LimitCue(Vector2 pt, float width, float height)
    {
        float bottom = Mathf.Lerp(.68f, .44f, Mathf.InverseLerp(width-height*.58f, width-height*.47f, pt.x));
        if (Mathf.Abs(pt.x-width*.5f) < height*.28f) bottom = .566f;
        pt.y = Mathf.Clamp(pt.y, height*.161f, height*bottom);
        return pt;
    }
}
