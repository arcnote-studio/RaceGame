using UnityEngine;

// 操作の入力値（タッチ・キーボードの両方からここに集める）
public static class ShipInput
{
    public static float Steer;  // -1(左) ～ 1(右)
    public static bool Boost;
    public static bool Brake;
}

// 画面表示（速度・エネルギー・タイム）と、スマホのタッチ操作。
// 画面の左半分: 指を置いて左右にドラッグでハンドル
// 画面の右下: BOOST ボタンと BRAKE ボタン
public class RaceHUD : MonoBehaviour
{
    public GameBootstrap game;

    int steerId = -1;
    Vector2 steerOrigin, steerPos;
    float touchSteer, keySteer;
    bool touchBoost, touchBrake;
    bool usedTouch;
    Texture2D white, circle, ring;
    GUIStyle style;
    float fps = 60f;

    float Unit => Mathf.Min(Screen.width, Screen.height);
    Vector2 BoostCenter => new Vector2(Screen.width - Unit * 0.2f, Unit * 0.24f);
    float BoostR => Unit * 0.14f;
    Vector2 BrakeCenter => new Vector2(Screen.width - Unit * 0.47f, Unit * 0.14f);
    float BrakeR => Unit * 0.095f;
    float SteerRange => Unit * 0.15f;

    void Awake()
    {
        white = Texture2D.whiteTexture;
        circle = Mats.CircleTexture(false);
        ring = Mats.CircleTexture(true);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        fps = Mathf.Lerp(fps, 1f / Mathf.Max(dt, 0.001f), 0.05f);

        touchBoost = touchBrake = false;
        bool steerSeen = false;

        // --- タッチ ---
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            usedTouch = true;
            HandlePointer(t.fingerId, t.position, t.phase == TouchPhase.Began,
                t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled, ref steerSeen);
        }
        // --- PC でマウスでも試せるように（タッチが無いときだけ） ---
        if (Input.touchCount == 0 && !usedTouch)
        {
            if (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0))
                HandlePointer(999, Input.mousePosition, Input.GetMouseButtonDown(0), Input.GetMouseButtonUp(0), ref steerSeen);
        }
        if (!steerSeen) { steerId = -1; touchSteer = 0f; }

        // --- キーボード ---
        float k = 0f;
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) k -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) k += 1f;
        keySteer = Mathf.MoveTowards(keySteer, k, 5f * dt);

        ShipInput.Steer = Mathf.Clamp(touchSteer + keySteer, -1f, 1f);
        ShipInput.Boost = touchBoost || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        ShipInput.Brake = touchBrake || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);

        if (Input.GetKeyDown(KeyCode.R)) game.Restart();
    }

    void HandlePointer(int id, Vector2 p, bool began, bool ended, ref bool steerSeen)
    {
        // ハンドル用の指
        if (began && steerId < 0 && p.x < Screen.width * 0.45f)
        {
            steerId = id;
            steerOrigin = p;
        }
        if (id == steerId)
        {
            if (ended) { steerId = -1; touchSteer = 0f; return; }
            steerSeen = true;
            float range = SteerRange;
            float dx = p.x - steerOrigin.x;
            // 指が範囲の外まで行ったら基準点も一緒に動かす（すぐ反対に切り返せるように）
            if (Mathf.Abs(dx) > range) { steerOrigin.x = p.x - Mathf.Sign(dx) * range; dx = Mathf.Sign(dx) * range; }
            touchSteer = dx / range;
            steerPos = p;
            return;
        }
        if (ended) return;
        // ボタン（少し大きめに判定）
        if ((p - BoostCenter).magnitude < BoostR * 1.3f) touchBoost = true;
        else if ((p - BrakeCenter).magnitude < BrakeR * 1.35f) touchBrake = true;
    }

    // ---------------- 描画 ----------------

    GUIStyle S(float size, TextAnchor anchor, Color c, bool bold = true)
    {
        if (style == null) style = new GUIStyle(GUI.skin.label);
        style.fontSize = Mathf.Max(8, Mathf.RoundToInt(Unit * size));
        style.alignment = anchor;
        style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        style.normal.textColor = c;
        style.wordWrap = false;
        return style;
    }

    void Label(Rect r, string text, float size, TextAnchor anchor, Color c)
    {
        // 読みやすいよう黒い影をつける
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

    void Circle(Vector2 screenCenter, float radius, Texture2D tex, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(new Rect(screenCenter.x - radius, Screen.height - screenCenter.y - radius, radius * 2f, radius * 2f), tex);
        GUI.color = old;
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
        var ship = game.ship;
        float W = Screen.width, H = Screen.height, u = Unit;

        // 縦向きのときの案内
        if (H > W)
        {
            Fill(new Rect(0, H * 0.42f, W, H * 0.12f), new Color(0, 0, 0, 0.6f));
            Label(new Rect(0, H * 0.42f, W, H * 0.12f), "Rotate your phone (landscape)", 0.06f, TextAnchor.MiddleCenter, Color.white);
        }

        // --- エネルギーゲージ（上中央） ---
        float bw = W * 0.38f, bh = u * 0.035f;
        var bar = new Rect((W - bw) / 2f, u * 0.05f, bw, bh);
        Fill(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), new Color(0, 0, 0, 0.55f));
        float e = ship.Energy / ship.maxEnergy;
        Color ec = ship.Boosting ? new Color(1f, 0.6f, 0.1f) : (e < 0.15f ? new Color(1f, 0.25f, 0.2f) : new Color(0.2f, 0.95f, 1f));
        Fill(new Rect(bar.x, bar.y, bar.width * e, bar.height), ec);
        Label(new Rect(bar.x, bar.y - u * 0.045f, bar.width, u * 0.04f), "ENERGY", 0.03f, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.85f));

        // --- 速度（右上） ---
        Color sc = ship.Boosting ? new Color(1f, 0.75f, 0.3f) : Color.white;
        Label(new Rect(W - u * 0.62f, u * 0.02f, u * 0.45f, u * 0.13f), ship.KmH.ToString("0"), 0.11f, TextAnchor.MiddleRight, sc);
        Label(new Rect(W - u * 0.165f, u * 0.05f, u * 0.15f, u * 0.09f), "km/h", 0.04f, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.8f));
        Label(new Rect(W - u * 0.3f, u * 0.14f, u * 0.28f, u * 0.04f), "FPS " + fps.ToString("0"), 0.025f, TextAnchor.MiddleRight, new Color(1, 1, 1, 0.45f));

        // --- タイム（左上） ---
        float lx = u * 0.04f, ly = u * 0.03f, lh = u * 0.05f;
        Label(new Rect(lx, ly, u * 0.6f, lh), "LAP " + Mathf.Max(1, game.lap), 0.045f, TextAnchor.MiddleLeft, Color.white);
        Label(new Rect(lx, ly + lh, u * 0.6f, lh), "TIME " + Time2(game.CurrentLapTime), 0.04f, TextAnchor.MiddleLeft, Color.white);
        Label(new Rect(lx, ly + lh * 1.8f, u * 0.6f, lh), "LAST " + Time2(game.lastLap), 0.03f, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.75f));
        Label(new Rect(lx, ly + lh * 2.45f, u * 0.6f, lh), "BEST " + Time2(game.bestLap), 0.03f, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.4f, 0.9f));

        // --- カウントダウン ---
        if (game.countdown > 0f)
        {
            int n = Mathf.CeilToInt(game.countdown);
            string txt = n > 0 ? n.ToString() : "GO!";
            Label(new Rect(0, H * 0.25f, W, H * 0.3f), txt, 0.22f, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.5f));
        }
        else if (game.countdown > -0.8f)
        {
            Label(new Rect(0, H * 0.25f, W, H * 0.3f), "GO!", 0.22f, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.5f));
        }
        if (game.lapFlash > 0f && game.lastLap > 0f)
        {
            bool best = Mathf.Approximately(game.lastLap, game.bestLap);
            Label(new Rect(0, H * 0.3f, W, H * 0.15f), (best ? "BEST LAP  " : "LAP  ") + Time2(game.lastLap), 0.08f, TextAnchor.MiddleCenter,
                best ? new Color(1f, 0.9f, 0.3f) : Color.white);
        }

        // --- ドリフト表示 ---
        if (ship.Drifting)
            Label(new Rect(0, H * 0.5f, W, u * 0.1f), "DRIFT", 0.07f, TextAnchor.MiddleCenter, new Color(0.4f, 1f, 1f, 0.9f));

        // --- 操作説明（最初だけ） ---
        if (game.countdown > -6f)
        {
            string help = usedTouch || Input.touchSupported
                ? "LEFT: drag to steer   RIGHT: BOOST / BRAKE   BRAKE + steer = DRIFT"
                : "A/D: steer   SPACE/W: boost   S: brake (+steer = DRIFT)   R: restart";
            Fill(new Rect(0, H * 0.62f, W, u * 0.07f), new Color(0, 0, 0, 0.45f));
            Label(new Rect(0, H * 0.62f, W, u * 0.07f), help, 0.035f, TextAnchor.MiddleCenter, Color.white);
        }

        // --- タッチ操作の表示 ---
        bool touchUI = usedTouch || Input.touchSupported;
        if (touchUI || steerId >= 0)
        {
            if (steerId >= 0)
            {
                Circle(steerOrigin, SteerRange * 1.1f, ring, new Color(1, 1, 1, 0.35f));
                Circle(new Vector2(steerOrigin.x + touchSteer * SteerRange, steerOrigin.y), u * 0.06f, circle, new Color(0.3f, 0.95f, 1f, 0.6f));
            }
            else
            {
                Label(new Rect(0, H - u * 0.2f, W * 0.45f, u * 0.1f), "<  DRAG  >", 0.04f, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.35f));
            }

            bool canBoost = ship.Energy > 10f || ship.Boosting;
            Color bc = ShipInput.Boost && ship.Boosting ? new Color(1f, 0.6f, 0.1f, 0.8f) : new Color(1f, 0.6f, 0.1f, canBoost ? 0.35f : 0.15f);
            Circle(BoostCenter, BoostR, circle, bc);
            Circle(BoostCenter, BoostR, ring, new Color(1, 1, 1, 0.6f));
            Label(new Rect(BoostCenter.x - BoostR, H - BoostCenter.y - BoostR, BoostR * 2, BoostR * 2), "BOOST", 0.045f, TextAnchor.MiddleCenter, Color.white);

            Color kc = ShipInput.Brake ? new Color(1f, 0.25f, 0.25f, 0.75f) : new Color(1f, 0.25f, 0.25f, 0.25f);
            Circle(BrakeCenter, BrakeR, circle, kc);
            Circle(BrakeCenter, BrakeR, ring, new Color(1, 1, 1, 0.5f));
            Label(new Rect(BrakeCenter.x - BrakeR, H - BrakeCenter.y - BrakeR, BrakeR * 2, BrakeR * 2), "BRAKE", 0.032f, TextAnchor.MiddleCenter, Color.white);
        }
    }
}
