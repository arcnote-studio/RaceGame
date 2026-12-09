using UnityEngine;

// 背景: 地面の格子と、遠くのビル群（1つのメッシュにまとめて軽くする）
public static class Scenery
{
    public static void Build(Track track, Transform parent)
    {
        var b = track.GetBounds();
        float margin = 1800f;
        Vector3 c = b.center;
        float sx = b.size.x + margin * 2f, sz = b.size.z + margin * 2f;

        // 地面
        var ground = new MeshBuilder();
        float y = Track.GroundY;
        ground.AddQuad(
            new Vector3(c.x - sx / 2, y, c.z - sz / 2),
            new Vector3(c.x - sx / 2, y, c.z + sz / 2),
            new Vector3(c.x + sx / 2, y, c.z + sz / 2),
            new Vector3(c.x + sx / 2, y, c.z - sz / 2),
            Vector3.up);
        ground.ToObject("Ground", Mats.Clone("Ground", Mats.GridTexture(), new Vector2(sx / 60f, sz / 60f)), parent);

        // ビル群
        var rnd = new System.Random(7);
        float R(float a, float bb) => a + (float)rnd.NextDouble() * (bb - a);
        var towers = new MeshBuilder();
        var caps = new MeshBuilder();
        int placed = 0;
        for (int tries = 0; tries < 2000 && placed < 260; tries++)
        {
            var q = new Vector3(R(b.min.x - 900f, b.max.x + 900f), 0f, R(b.min.z - 900f, b.max.z + 900f));
            float d = track.DistanceToTrackXZ(q);
            if (d < 240f) continue;
            float w = R(20f, 60f), dd = R(20f, 60f);
            // コースの近くは低め、遠くは高め
            float h = d < 380f ? R(20f, 60f) : R(60f, 380f);
            var rot = Quaternion.Euler(0f, R(0f, 90f), 0f);
            towers.AddBox(new Vector3(q.x, y + h / 2f, q.z), rot, new Vector3(w, h, dd));
            if (rnd.NextDouble() < 0.35)
                caps.AddBox(new Vector3(q.x, y + h + 0.6f, q.z), rot, new Vector3(w + 1f, 1.2f, dd + 1f));
            placed++;
        }
        towers.ToObject("Towers", Mats.Get("Building"), parent);
        caps.ToObject("TowerLights", Mats.Get("GlowMagenta"), parent);
    }
}
