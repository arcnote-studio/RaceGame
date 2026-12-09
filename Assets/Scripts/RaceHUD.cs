using UnityEngine;

// 操作の入力値（タッチ・キーボードの両方からここに集める）
public static class ShipInput
{
    public static float Steer;  // -1(左) ～ 1(右)
    public static float Lift;   // -1(下) ～ 1(上)
    public static bool Boost;
    public static bool Brake;
    public static bool Fire;
}

// 画面表示（速度・エネルギー・熱・タイム・照準）と、スマホのタッチ操作。
// 画面の左半分: 指を置いて上下左右にドラッグで操縦（スティック）
// 画面の右下: FIRE（射撃）・BOOST・BRAKE ボタン
public class RaceHUD : MonoBehaviour
{
    public GameBootstrap game;

    int stickId = -1;
    Vector2 stickOrigin;
    Vector2 touchStick, keyStick;
    bool touchBoost, touchBrake, touchFire;
    bool usedTouch;
    Texture2D white, circle, ring;
    GUIStyle style;
    float fps = 60f;
    bool debugInfo;

    float Unit => Mathf.Min(Screen.width, Screen.height);
    Vector2 FireCenter => new Vector2(Screen.width - Unit * 0.19f, Unit * 0.21f);
    float FireR => Unit * 0.14f;
    Vector2 BoostCenter => new Vector2(Screen.width - Unit * 0.5f, Unit * 0.15f);
    float BoostR => Unit * 0.12f;
    Vector2 BrakeCenter => new Vector2(Screen.width - Unit * 0.17f, Unit * 0.52f);
    float BrakeR => Unit * 0.11f;
    float StickRange => Unit * 0.15f;
    const float StickDead = 0.15f;

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RG_InitTouch();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RG_GetTouches(float[] buf, int max);
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RG_TakeEnter();
#endif
    const int MaxTouches = 10;
    readonly float[] touchBuf = new float[MaxTouches * 3];
    System.Collections.Generic.HashSet<int> prevIds = new System.Collections.Generic.HashSet<int>();
    System.Collections.Generic.HashSet<int> curIds = new System.Collections.Generic.HashSet<int>();

    void Awake()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        RG_InitTouch();
        Input.simulateMouseWithTouches = false;
#endif
        white = Texture2D.whiteTexture;
        debugInfo = Application.absoluteURL.Contains("debug");
        circle = Mats.CircleTexture(false);
        ring = Mats.CircleTexture(true);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        fps = Mathf.Lerp(fps, 1f / Mathf.Max(dt, 0.001f), 0.05f);

        touchBoost = touchBrake = touchFire = false;
        bool stickSeen = false;

#if UNITY_WEBGL && !UNITY_EDITOR
        // ブラウザから直接読んだタッチ（複数の指を確実に扱うため）
        int n = RG_GetTouches(touchBuf, MaxTouches);
        curIds.Clear();
        for (int i = 0; i < n; i++)
        {
            int id = (int)touchBuf[i * 3];
            var p = new Vector2(touchBuf[i * 3 + 1] * Screen.width, touchBuf[i * 3 + 2] * Screen.height);
            if (id < 1000000) usedTouch = true; // 1000000 以上はPCのマウス
            curIds.Add(id);
            HandlePointer(id, p, !prevIds.Contains(id), false, ref stickSeen);
        }
        var swap = prevIds; prevIds = curIds; curIds = swap;
#else
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            usedTouch = true;
            HandlePointer(t.fingerId, t.position, t.phase == TouchPhase.Began,
                t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled, ref stickSeen);
        }
        if (Input.touchCount == 0 && !usedTouch)
        {
            if (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0))
                HandlePointer(999, Input.mousePosition, Input.GetMouseButtonDown(0), Input.GetMouseButtonUp(0), ref stickSeen);
        }
#endif
        if (!stickSeen) { stickId = -1; touchStick = Vector2.zero; }
        CleanupFingers();

        // --- キーボード（PC で試す用） ---
        Vector2 k = Vector2.zero;
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) k.x -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) k.x += 1f;
        if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) k.y += 1f;
        if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) k.y -= 1f;
        keyStick = Vector2.MoveTowards(keyStick, k, 5f * dt);

        ShipInput.Steer = Mathf.Clamp(touchStick.x + keyStick.x, -1f, 1f);
        ShipInput.Lift = Mathf.Clamp(touchStick.y + keyStick.y, -1f, 1f);
        ShipInput.Boost = touchBoost || Input.GetKey(KeyCode.Space);
        ShipInput.Brake = touchBrake || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        ShipInput.Fire = touchFire || Input.GetKey(KeyCode.J) || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.K);

        if (Input.GetKeyDown(KeyCode.R)) game.Restart();
        HandleMenus();
        taps.Clear();
    }

    // ---------------- 機体選択・リザルトの画面の操作 ----------------

    Rect CardRect(int i)
    {
        float W = Screen.width, H = Screen.height;
        float gap = W * 0.015f;
        float x0 = W * 0.04f, y0 = H * 0.15f;
        float cw = (W * 0.92f - gap * 3f) / 4f, ch = (H * 0.62f - gap) / 2f;
        return new Rect(x0 + (i % 4) * (cw + gap), y0 + (i / 4) * (ch + gap), cw, ch);
    }
    Rect StartRect => new Rect(Screen.width * 0.35f, Screen.height * 0.81f, Screen.width * 0.3f, Screen.height * 0.13f);
    Rect RetryRect => new Rect(Screen.width * 0.38f, Screen.height * 0.83f, Screen.width * 0.24f, Screen.height * 0.12f);

    // Enter（テンキーのEnter、日本語入力オンのときの Enter も含む）
    bool EnterPressed()
    {
        bool k = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#if UNITY_WEBGL && !UNITY_EDITOR
        if (RG_TakeEnter() != 0) k = true;
#endif
        return k;
    }

    void HandleMenus()
    {
        bool enter = EnterPressed(); // 毎フレーム読んで、古い押下が残らないようにする
        if (game.phase == GameBootstrap.Phase.Select)
        {
            int n = ShipSpec.All.Length;
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) game.SelectShip(game.selected + 1);
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) game.SelectShip(game.selected - 1);
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) game.SelectShip((game.selected + 4) % n);
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) game.SelectShip((game.selected + 4) % n);
            if (enter || Input.GetKeyDown(KeyCode.Space)) { game.StartRace(); return; }
            foreach (var t in taps)
            {
                for (int i = 0; i < n; i++)
                    if (CardRect(i).Contains(t))
                    {
                        // 選んでいる機体をもう一度タップしてもスタート
                        if (i == game.selected) { game.StartRace(); return; }
                        game.SelectShip(i);
                    }
                if (StartRect.Contains(t)) { game.StartRace(); return; }
            }
        }
        else if (game.phase == GameBootstrap.Phase.Results)
        {
            foreach (var t in taps)
                if (RetryRect.Contains(t)) { game.Restart(); return; }
        }
    }

    // 画面をタップした位置（画面左上が原点）。機体選択とリザルトのボタン用
    readonly System.Collections.Generic.List<Vector2> taps = new System.Collections.Generic.List<Vector2>();

    void HandlePointer(int id, Vector2 p, bool began, bool ended, ref bool stickSeen)
    {
        if (began) taps.Add(new Vector2(p.x, Screen.height - p.y));
        if (game.phase == GameBootstrap.Phase.Select || game.phase == GameBootstrap.Phase.Results) return;
        // 画面の左半分はスティック、右半分はボタン（右半分ならどこを押しても、いちばん近いボタンになる）
        if (began && stickId < 0 && p.x < Screen.width * 0.5f)
        {
            stickId = id;
            stickOrigin = p;
        }
        if (id == stickId)
        {
            if (ended) { stickId = -1; touchStick = Vector2.zero; return; }
            stickSeen = true;
            float range = StickRange;
            Vector2 d = p - stickOrigin;
            // 指が範囲の外まで行ったら基準点も一緒に動かす（すぐ反対に切り返せるように）
            if (d.magnitude > range) { stickOrigin = p - d.normalized * range; d = d.normalized * range; }
            // 真ん中付近は遊び（指を置いただけで動かないように）
            Vector2 v = d / range;
            float mag = v.magnitude;
            touchStick = mag < StickDead ? Vector2.zero : v * ((mag - StickDead) / ((1f - StickDead) * mag));
            return;
        }
        if (ended) { fingerButton.Remove(id); return; }
        seenFingers.Add(id);
        // 指が触れたときに押したボタンを覚えておき、指が少しずれても離すまで押しっぱなしにする
        if (!fingerButton.TryGetValue(id, out int btn))
        {
            if (p.x < Screen.width * 0.5f) return; // 左半分の2本目の指は使わない
            float df = (p - FireCenter).magnitude / FireR;
            float db = (p - BoostCenter).magnitude / BoostR;
            float dk = (p - BrakeCenter).magnitude / BrakeR;
            float m = Mathf.Min(df, Mathf.Min(db, dk));
            btn = m == df ? 1 : (m == db ? 2 : 3);
            fingerButton[id] = btn;
        }
        if (btn == 1) touchFire = true;
        else if (btn == 2) touchBoost = true;
        else if (btn == 3) touchBrake = true;
    }

    readonly System.Collections.Generic.Dictionary<int, int> fingerButton = new System.Collections.Generic.Dictionary<int, int>();
    readonly System.Collections.Generic.HashSet<int> seenFingers = new System.Collections.Generic.HashSet<int>();
    readonly System.Collections.Generic.List<int> dropList = new System.Collections.Generic.List<int>();

    // このフレームに見えなかった指のボタン記録を消す
    void CleanupFingers()
    {
        dropList.Clear();
        foreach (var kv in fingerButton) if (!seenFingers.Contains(kv.Key)) dropList.Add(kv.Key);
        foreach (var id in dropList) fingerButton.Remove(id);
        seenFingers.Clear();
    }

    // ---------------- 描画 ----------------

    GUIStyle S(float size, TextAnchor anchor, Color c)
    {
        if (style == null) style = new GUIStyle(GUI.skin.label);
        style.fontSize = Mathf.Max(8, Mathf.RoundToInt(Unit * size));
        style.alignment = anchor;
        style.fontStyle = FontStyle.Bold;
        style.normal.textColor = c;
        style.wordWrap = false;
        return style;
    }

    void Label(Rect r, string text, float size, TextAnchor anchor, Color c)
    {
        var shadow = new Color(0, 0, 0, 0.7f * c.a);
        float o = Mathf.Max(1f, Unit * 0.003f);
        GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, S(size, anchor, shadow));
        GUI.Label(r, text, S(size, anchor, c));
    }

    void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, white);
        GUI.color = old;
    }

    // screenCenter は画面左下が原点の座標
    void Circle(Vector2 screenCenter, float radius, Texture2D tex, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(new Rect(screenCenter.x - radius, Screen.height - screenCenter.y - radius, radius * 2f, radius * 2f), tex);
        GUI.color = old;
    }

    void Button(Vector2 c, float r, string label, Color col, bool pressed, bool enabled, float textSize)
    {
        Circle(c, r, circle, new Color(col.r, col.g, col.b, pressed ? 0.8f : (enabled ? 0.3f : 0.12f)));
        Circle(c, r, ring, new Color(1, 1, 1, 0.55f));
        Label(new Rect(c.x - r, Screen.height - c.y - r, r * 2, r * 2), label, textSize, TextAnchor.MiddleCenter, Color.white);
    }

    static string Time2(float t)
    {
        if (t < 0f) return "--:--.--";
        int m = (int)(t / 60f);
        float s = t - m * 60f;
        return string.Format("{0}:{1:00.00}", m, s);
    }

    void OnGUI()
    {
        if (game == null || game.ship == null) return;
        float W = Screen.width, H = Screen.height, u = Unit;

        if (game.phase == GameBootstrap.Phase.Select) { DrawSelect(); DrawRotateHint(); return; }
        DrawRace();
        if (game.phase == GameBootstrap.Phase.Results) DrawResults();
        DrawRotateHint();
    }

    void DrawRotateHint()
    {
        float W = Screen.width, H = Screen.height;
        if (H > W)
        {
            Fill(new Rect(0, H * 0.42f, W, H * 0.12f), new Color(0, 0, 0, 0.6f));
            Label(new Rect(0, H * 0.42f, W, H * 0.12f), "Rotate your phone (landscape)", 0.06f, TextAnchor.MiddleCenter, Color.white);
        }
    }

    // ---------------- 機体選択 ----------------

    static readonly string[] StatNames = { "SPEED", "ACCEL", "TURN", "ARMOR" };

    void DrawSelect()
    {
        float W = Screen.width, H = Screen.height, u = Unit;
        Fill(new Rect(0, 0, W, H), new Color(0.01f, 0.02f, 0.06f, 0.72f));
        Label(new Rect(0, H * 0.02f, W, H * 0.1f), "SELECT YOUR SHIP", 0.07f, TextAnchor.MiddleCenter, new Color(0.5f, 0.95f, 1f));
        for (int i = 0; i < ShipSpec.All.Length; i++)
        {
            var s = ShipSpec.All[i];
            var r = CardRect(i);
            bool sel = i == game.selected;
            Fill(r, sel ? new Color(s.color.r * 0.35f, s.color.g * 0.35f, s.color.b * 0.35f, 0.92f) : new Color(0.08f, 0.1f, 0.16f, 0.85f));
            if (sel)
            {
                float b = Mathf.Max(2f, u * 0.006f);
                Fill(new Rect(r.x, r.y, r.width, b), s.color); Fill(new Rect(r.x, r.yMax - b, r.width, b), s.color);
                Fill(new Rect(r.x, r.y, b, r.height), s.color); Fill(new Rect(r.xMax - b, r.y, b, r.height), s.color);
            }
            float pad = r.width * 0.06f;
            float y = r.y + r.height * 0.04f;
            Fill(new Rect(r.x + pad, y + r.height * 0.03f, r.height * 0.08f, r.height * 0.08f), s.color);
            Label(new Rect(r.x + pad + r.height * 0.11f, y, r.width, r.height * 0.14f), s.name, 0.045f, TextAnchor.MiddleLeft, Color.white);
            y += r.height * 0.15f;
            Label(new Rect(r.x + pad, y, r.width - pad * 2f, r.height * 0.1f), s.line, 0.028f, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.75f));
            y += r.height * 0.11f;
            int[] v = { s.speed, s.accel, s.handling, s.armor };
            float bh = r.height * 0.065f;
            for (int k = 0; k < 4; k++)
            {
                Label(new Rect(r.x + pad, y, r.width * 0.4f, r.height * 0.11f), StatNames[k], 0.024f, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.8f));
                var bar = new Rect(r.x + r.width * 0.42f, y + r.height * 0.025f, r.width * 0.5f, bh);
                Fill(bar, new Color(0, 0, 0, 0.5f));
                float f = Mathf.Clamp01((v[k] - 75f) / 55f);
                Color bc = v[k] > 100 ? new Color(0.4f, 1f, 0.5f) : (v[k] < 100 ? new Color(1f, 0.55f, 0.35f) : new Color(0.85f, 0.9f, 1f));
                Fill(new Rect(bar.x, bar.y, bar.width * f, bar.height), bc);
                Fill(new Rect(bar.x + bar.width * (25f / 55f), bar.y - 1, 2, bar.height + 2), new Color(1, 1, 1, 0.6f)); // 基準(100)の位置
                y += r.height * 0.12f;
            }
            var w = s.Weapon;
            string wtxt = s.weapon == WeaponType.Rapid ? "GUN: RAPID (fast)" : "GUN: HEAVY (power)";
            Label(new Rect(r.x + pad, y + r.height * 0.01f, r.width - pad, r.height * 0.11f), wtxt, 0.024f, TextAnchor.MiddleLeft,
                s.weapon == WeaponType.Rapid ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.6f, 0.3f));
        }
        var st = StartRect;
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 4f);
        Fill(st, new Color(0.1f, 0.75f * pulse, 1f * pulse, 0.85f));
        Label(st, "START", 0.07f, TextAnchor.MiddleCenter, Color.white);
        Label(new Rect(0, H * 0.94f, W, H * 0.05f), "Tap a ship, then START.   (PC: arrows + Enter)", 0.026f, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.6f));
    }

    // ---------------- リザルト ----------------

    void DrawResults()
    {
        float W = Screen.width, H = Screen.height, u = Unit;
        Fill(new Rect(0, 0, W, H), new Color(0.01f, 0.02f, 0.06f, 0.78f));
        var rank = game.ScoreRanking();
        int myRank = rank.IndexOf(game.player) + 1;
        Label(new Rect(0, H * 0.02f, W, H * 0.1f), "RESULT   YOU: " + GameBootstrap.Ordinal(myRank) + "  (" + game.player.Score + " pts)", 0.06f,
            TextAnchor.MiddleCenter, myRank == 1 ? new Color(1f, 0.9f, 0.3f) : new Color(0.5f, 0.95f, 1f));

        float x0 = W * 0.06f, tw = W * 0.88f;
        float[] cx = { 0f, 0.09f, 0.32f, 0.47f, 0.6f, 0.73f, 0.86f };
        string[] head = { "RANK", "SHIP", "FINISH", "CP", "TARGET", "BONUS", "TOTAL" };
        float y = H * 0.14f, rh = H * 0.075f;
        for (int c = 0; c < head.Length; c++)
            Label(new Rect(x0 + tw * cx[c], y, tw * 0.15f, rh), head[c], 0.028f, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.6f));
        y += rh;
        for (int i = 0; i < rank.Count; i++)
        {
            var r = rank[i];
            if (r.isPlayer) Fill(new Rect(x0 - W * 0.01f, y, tw + W * 0.02f, rh * 0.92f), new Color(0.1f, 0.6f, 0.9f, 0.35f));
            Color col = r.isPlayer ? Color.white : new Color(0.85f, 0.88f, 0.95f);
            Fill(new Rect(x0 + tw * cx[1] - rh * 0.35f, y + rh * 0.3f, rh * 0.25f, rh * 0.3f), r.ship.spec.color);
            string[] cells =
            {
                GameBootstrap.Ordinal(i + 1),
                r.isPlayer ? "YOU (" + r.ship.spec.name + ")" : r.name,
                r.finished ? GameBootstrap.Ordinal(r.finishPos) : "--",
                r.cpScore.ToString(),
                r.targetScore.ToString(),
                r.finishBonus.ToString(),
                r.Score.ToString(),
            };
            for (int c = 0; c < cells.Length; c++)
                Label(new Rect(x0 + tw * cx[c], y, tw * 0.25f, rh), cells[c], c == 6 ? 0.036f : 0.032f, TextAnchor.MiddleLeft,
                    c == 6 ? new Color(1f, 0.85f, 0.4f) : col);
            y += rh;
        }
        var rr = RetryRect;
        Fill(rr, new Color(0.1f, 0.7f, 1f, 0.85f));
        Label(rr, "RETRY", 0.06f, TextAnchor.MiddleCenter, Color.white);
    }

    // ---------------- レース中 ----------------

    void DrawRace()
    {
        var ship = game.ship;
        var gun = game.cannon;
        var me = game.player;
        float W = Screen.width, H = Screen.height, u = Unit;
        var cam = Camera.main;
        bool racing = game.phase != GameBootstrap.Phase.Results;

        // 撃たれたとき、画面の端を赤く光らせる
        if (ship.HitFlash > 0f)
        {
            var hc = new Color(1f, 0.15f, 0.1f, ship.HitFlash * 0.35f);
            float b = u * 0.03f;
            Fill(new Rect(0, 0, W, b), hc); Fill(new Rect(0, H - b, W, b), hc);
            Fill(new Rect(0, 0, b, H), hc); Fill(new Rect(W - b, 0, b, H), hc);
        }

        if (cam != null)
        {
            // --- ほかの機体の目印（色と順位） ---
            foreach (var r in game.racers)
            {
                if (r.isPlayer) continue;
                Vector3 wp = r.ship.transform.position;
                float dist = Vector3.Distance(wp, cam.transform.position);
                if (dist > 1200f || dist < 35f) continue; // 近くの機体は見えるので目印なし
                Vector3 sp = cam.WorldToScreenPoint(wp + r.ship.ShipUp * 2.5f);
                if (sp.z <= 0f) continue;
                // 小さな点と順位の数字を、機体の少し上に出す（機体が隠れないように）
                float sz = u * 0.007f;
                float lift = Mathf.Clamp(u * 6f / Mathf.Max(sp.z, 1f), u * 0.02f, u * 0.06f);
                Circle(new Vector2(sp.x, sp.y + lift), sz, circle, new Color(r.ship.spec.color.r, r.ship.spec.color.g, r.ship.spec.color.b, 0.85f));
                Label(new Rect(sp.x - u * 0.05f, H - sp.y - lift - sz - u * 0.035f, u * 0.1f, u * 0.03f), r.position.ToString(), 0.022f, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.8f));
            }

            // --- 照準（機体の進む先）とロックオン ---
            if (racing)
            {
                Vector3 aimWorld = ship.transform.position + ship.MoveDir * 150f;
                Vector3 sp = cam.WorldToScreenPoint(aimWorld);
                if (sp.z > 0f) Circle(new Vector2(sp.x, sp.y), u * 0.03f, ring, new Color(1f, 1f, 1f, 0.6f));
                if (me.smallPopupTime > 0f && sp.z > 0f)
                    Label(new Rect(sp.x - u * 0.15f, H - sp.y - u * 0.12f - (1.2f - me.smallPopupTime) * u * 0.05f, u * 0.3f, u * 0.06f),
                        "+" + me.smallPopupPoints, 0.045f, TextAnchor.MiddleCenter, new Color(1f, 0.7f, 0.3f, Mathf.Clamp01(me.smallPopupTime * 2f)));
                if (gun != null && gun.HasLock)
                {
                    Vector3 tp = cam.WorldToScreenPoint(gun.LockPos);
                    if (tp.z > 0f)
                    {
                        float size = Mathf.Clamp(u * 8f / tp.z, u * 0.03f, u * 0.07f);
                        float pulse = 1f + Mathf.Sin(Time.time * 12f) * 0.08f;
                        Circle(new Vector2(tp.x, tp.y), size * pulse, ring, new Color(1f, 0.25f, 0.2f, 0.95f));
                        Label(new Rect(tp.x - u * 0.1f, H - tp.y + size, u * 0.2f, u * 0.04f), "LOCK", 0.028f, TextAnchor.MiddleCenter, new Color(1f, 0.35f, 0.3f));
                    }
                }
            }
        }
        if (!racing) return;

        // --- ブースト用と射撃用のエネルギー（上中央に2本） ---
        float bw = W * 0.22f, bh = u * 0.035f, gap = W * 0.02f;
        var bar = new Rect(W / 2f - gap / 2f - bw, u * 0.06f, bw, bh);
        Fill(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), new Color(0, 0, 0, 0.55f));
        float e = ship.Energy / ship.maxEnergy;
        Color ec = ship.Boosting ? new Color(1f, 0.6f, 0.1f) : (e < 0.15f ? new Color(1f, 0.25f, 0.2f) : new Color(0.2f, 0.95f, 1f));
        Fill(new Rect(bar.x, bar.y, bar.width * e, bar.height), ec);
        Label(new Rect(bar.x, bar.y - u * 0.045f, bar.width, u * 0.04f), "BOOST", 0.03f, TextAnchor.LowerCenter, new Color(0.6f, 0.95f, 1f, 0.9f));
        if (gun != null)
        {
            var gb = new Rect(W / 2f + gap / 2f, bar.y, bw, bh);
            Fill(new Rect(gb.x - 3, gb.y - 3, gb.width + 6, gb.height + 6), new Color(0, 0, 0, 0.55f));
            float g = gun.GunEnergy / MainCannon.MaxGunEnergy;
            Color gc = gun.Overheated ? new Color(1f, 0.25f, 0.2f) : new Color(1f, 0.85f, 0.25f);
            Fill(new Rect(gb.x, gb.y, gb.width * g, gb.height), gc);
            bool blink = gun.Overheated && Mathf.Repeat(Time.time, 0.4f) < 0.25f;
            Label(new Rect(gb.x, gb.y - u * 0.045f, gb.width, u * 0.04f), gun.Overheated ? (blink ? "GUN EMPTY" : "") : "GUN", 0.03f, TextAnchor.LowerCenter,
                gun.Overheated ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.9f, 0.5f, 0.9f));
        }

        // --- 速度（右上） ---
        Color sc = ship.Boosting ? new Color(1f, 0.75f, 0.3f) : Color.white;
        Label(new Rect(W - u * 0.62f, u * 0.02f, u * 0.45f, u * 0.13f), ship.KmH.ToString("0"), 0.11f, TextAnchor.MiddleRight, sc);
        Label(new Rect(W - u * 0.165f, u * 0.05f, u * 0.15f, u * 0.09f), "km/h", 0.04f, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.8f));
        Label(new Rect(W - u * 0.3f, u * 0.14f, u * 0.28f, u * 0.04f), "FPS " + fps.ToString("0"), 0.025f, TextAnchor.MiddleRight, new Color(1, 1, 1, 0.45f));
        if (debugInfo) // 確認用（URL に debug を付けたときだけ）
            Label(new Rect(W * 0.3f, H * 0.5f, W * 0.4f, u * 0.05f), string.Format("X {0:0} Y {1:0} ROLL {2:0} TUBE {3:0.00} WALL {4} ST {5:0.00},{6:0.00}", ship.X, ship.Y, ship.ControlRoll * Mathf.Rad2Deg, ship.TubeAmount, ship.OnWall, ShipInput.Steer, ShipInput.Lift), 0.03f, TextAnchor.MiddleCenter, Color.green);
        if (ship.slip > 0.6f)
            Label(new Rect(W - u * 0.6f, u * 0.18f, u * 0.58f, u * 0.05f), "SLIPSTREAM", 0.032f, TextAnchor.MiddleRight, new Color(0.5f, 1f, 1f, 0.6f + 0.4f * ship.slip));

        // --- 順位・周回・点数（左上） ---
        float lx = u * 0.04f, ly = u * 0.02f, lh = u * 0.05f;
        Label(new Rect(lx, ly, u * 0.5f, lh * 1.8f), me.position + "/" + game.racers.Count, 0.085f, TextAnchor.MiddleLeft, Color.white);
        Label(new Rect(lx + u * 0.22f, ly + lh * 0.25f, u * 0.3f, lh * 1.4f), "POS", 0.03f, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.6f));
        ly += lh * 1.7f;
        Label(new Rect(lx, ly, u * 0.6f, lh), "LAP " + Mathf.Clamp(game.lap, 1, GameBootstrap.Laps) + "/" + GameBootstrap.Laps + "   " + Time2(game.CurrentLapTime), 0.036f, TextAnchor.MiddleLeft, Color.white);
        ly += lh * 0.8f;
        Label(new Rect(lx, ly, u * 0.6f, lh), "BEST " + Time2(game.bestLap), 0.027f, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.4f, 0.85f));
        ly += lh * 0.8f;
        var rankList = game.ScoreRanking();
        int scoreRank = rankList.IndexOf(me) + 1;
        Label(new Rect(lx, ly, u * 0.8f, lh), "SCORE " + me.Score + "  (" + GameBootstrap.Ordinal(scoreRank) + ")", 0.038f, TextAnchor.MiddleLeft, new Color(1f, 0.65f, 0.3f));
        ly += lh * 0.85f;
        Label(new Rect(lx, ly, u * 0.8f, lh), "CP " + me.cp + "/" + game.CpTotal, 0.027f, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.7f));

        // --- カウントダウン・CP通過・周回 ---
        if (game.phase == GameBootstrap.Phase.Countdown)
            Label(new Rect(0, H * 0.25f, W, H * 0.3f), Mathf.CeilToInt(game.countdown).ToString(), 0.22f, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.5f));
        else if (game.countdown > -0.8f)
            Label(new Rect(0, H * 0.25f, W, H * 0.3f), "GO!", 0.22f, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.5f));
        if (me.popupTime > 0f)
        {
            float a = Mathf.Clamp01(me.popupTime * 2f);
            Fill(new Rect(0, H * 0.2f, W, H * 0.09f), new Color(0, 0, 0, 0.35f * a));
            Label(new Rect(0, H * 0.2f, W, H * 0.09f), me.popup, 0.06f, TextAnchor.MiddleCenter, new Color(0.5f, 1f, 1f, a));
        }
        if (game.lapFlash > 0f && game.lastLap > 0f && !me.finished)
        {
            bool best = Mathf.Approximately(game.lastLap, game.bestLap);
            string t = (best ? "BEST LAP  " : "LAP  ") + Time2(game.lastLap);
            if (game.lap == GameBootstrap.Laps) t = "FINAL LAP!   " + t;
            Label(new Rect(0, H * 0.3f, W, H * 0.12f), t, 0.065f, TextAnchor.MiddleCenter, best ? new Color(1f, 0.9f, 0.3f) : Color.white);
        }
        if (ship.Drifting)
            Label(new Rect(0, H * 0.55f, W, u * 0.1f), "DRIFT", 0.07f, TextAnchor.MiddleCenter, new Color(0.4f, 1f, 1f, 0.9f));

        // --- 操作説明（最初だけ） ---
        bool touchUI = usedTouch || Input.touchSupported;
        if (game.countdown > -7f)
        {
            string help = touchUI
                ? "LEFT: drag to fly (up/down/left/right)   RIGHT: FIRE / BOOST / BRAKE   BRAKE + left/right = DRIFT"
                : "WASD/arrows: fly   J/Enter: fire   SPACE: boost   SHIFT: brake (+A/D = drift)   R: restart";
            Fill(new Rect(0, H * 0.66f, W, u * 0.065f), new Color(0, 0, 0, 0.45f));
            Label(new Rect(0, H * 0.66f, W, u * 0.065f), help, 0.03f, TextAnchor.MiddleCenter, Color.white);
        }

        // --- タッチ操作の表示 ---
        if ((touchUI || stickId >= 0) && !me.finished)
        {
            if (stickId >= 0)
            {
                Circle(stickOrigin, StickRange * 1.1f, ring, new Color(1, 1, 1, 0.35f));
                Circle(stickOrigin + touchStick * StickRange, u * 0.06f, circle, new Color(0.3f, 0.95f, 1f, 0.6f));
            }
            else
            {
                Label(new Rect(0, H - u * 0.22f, W * 0.45f, u * 0.1f), "DRAG TO FLY", 0.04f, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.35f));
            }
            bool canFire = gun != null && !gun.Overheated && gun.GunEnergy >= gun.shotEnergy;
            Button(FireCenter, FireR, "FIRE", new Color(1f, 0.85f, 0.2f), ShipInput.Fire, canFire, 0.045f);
            Button(BoostCenter, BoostR, "BOOST", new Color(1f, 0.55f, 0.1f), ShipInput.Boost && ship.Boosting, ship.Energy > 1f || ship.Boosting, 0.034f);
            if (ship.BoostDenied && Mathf.Repeat(Time.time, 0.4f) < 0.25f)
                Label(new Rect(BoostCenter.x - BoostR * 1.5f, H - BoostCenter.y - BoostR * 1.6f, BoostR * 3f, u * 0.05f), "NO ENERGY", 0.03f, TextAnchor.MiddleCenter, new Color(1f, 0.3f, 0.2f));
            Button(BrakeCenter, BrakeR, "BRAKE", new Color(1f, 0.25f, 0.25f), ShipInput.Brake, true, 0.028f);
        }
    }
}
