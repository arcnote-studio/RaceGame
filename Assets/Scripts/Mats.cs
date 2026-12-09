using UnityEngine;

// マテリアル（見た目の設定）と、プログラムで作る模様テクスチャをまとめた場所。
// マテリアル本体はエディタの ProjectSetup が Assets/Resources/Materials に作る。
public static class Mats
{
    public static Material Get(string name)
    {
        var m = Resources.Load<Material>("Materials/" + name);
        if (m == null) Debug.LogError("Material not found: " + name);
        return m;
    }

    // 同じマテリアルを色違い・模様付きで使いたいときの複製
    public static Material Clone(string name, Texture2D tex = null, Vector2? tiling = null)
    {
        var m = new Material(Get(name));
        if (tex != null) m.SetTexture("_BaseMap", tex);
        if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value);
        return m;
    }

    static Texture2D NewTex(int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Trilinear;
        t.anisoLevel = 4;
        return t;
    }

    // 路面: 暗いグレーに、横縞（20mごと）・車線の点線・両端の光るライン
    public static Texture2D RoadTexture()
    {
        const int W = 256, H = 256;
        var t = NewTex(W, H);
        var px = new Color32[W * H];
        var rnd = new System.Random(1);
        for (int y = 0; y < H; y++)
        {
            float v = y / (float)H;
            for (int x = 0; x < W; x++)
            {
                float u = x / (float)W;
                float n = (float)rnd.NextDouble() * 0.03f;
                Color c = new Color(0.13f + n, 0.14f + n, 0.18f + n);
                // パネルの継ぎ目
                if (y % 64 < 2) c = new Color(0.08f, 0.08f, 0.11f);
                // 横縞（速度感のため）
                if (v < 0.07f) c = new Color(0.75f, 0.8f, 0.9f);
                // 車線の点線
                bool lane = Mathf.Abs(u - 1f / 3f) < 0.006f || Mathf.Abs(u - 2f / 3f) < 0.006f;
                if (lane && v > 0.25f && v < 0.75f) c = new Color(0.85f, 0.85f, 0.9f);
                // 端の光るライン
                if (u < 0.025f || u > 0.975f) c = new Color(0.1f, 0.9f, 1f);
                else if (u < 0.045f || u > 0.955f) c = new Color(0.95f, 0.3f, 0.1f);
                px[y * W + x] = c;
            }
        }
        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }

    // トンネル内壁: 暗い壁に明るいリング
    public static Texture2D TunnelTexture()
    {
        const int W = 64, H = 64;
        var t = NewTex(W, H);
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = new Color(0.05f, 0.07f, 0.14f);
                if (x % 16 < 1) c = new Color(0.1f, 0.14f, 0.25f);
                if (y < 6) c = new Color(0.4f, 0.95f, 1f);
                else if (y < 9) c = new Color(0.15f, 0.4f, 0.6f);
                px[y * W + x] = c;
            }
        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }

    // 地面: 格子模様
    public static Texture2D GridTexture()
    {
        const int W = 64;
        var t = NewTex(W, W);
        var px = new Color32[W * W];
        for (int y = 0; y < W; y++)
            for (int x = 0; x < W; x++)
            {
                bool line = x < 2 || y < 2;
                px[y * W + x] = line ? new Color(0.1f, 0.25f, 0.45f) : new Color(0.02f, 0.03f, 0.07f);
            }
        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }

    // HUD 用の丸
    public static Texture2D CircleTexture(bool ring)
    {
        const int W = 128;
        var t = new Texture2D(W, W, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[W * W];
        for (int y = 0; y < W; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = (x + 0.5f) / W * 2f - 1f, dy = (y + 0.5f) / W * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a;
                if (ring) a = Mathf.Clamp01((1f - r) * 40f) * Mathf.Clamp01((r - 0.86f) * 40f);
                else a = Mathf.Clamp01((1f - r) * 40f);
                px[y * W + x] = new Color(1, 1, 1, a);
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }
}
