using UnityEngine;

// 操作の入力値（タッチ・キーボードの両方からここに集める）
public static class ShipInput
{
    public static float Steer;  // -1(左) ～ 1(右)
    public static float Lift;   // -1(下) ～ 1(上)
    public static bool Boost, BoostPressed, LeftBoostButton;
    public static bool Brake;
    public static bool Fire, FirePressed;
}

// 画面表示（速度・エネルギー・熱・タイム・照準）と、スマホのタッチ操作。
// 画面の左半分: 指を置いて上下左右にドラッグで操縦（スティック）
// 画面の右下: FIRE（射撃）・BOOST・BRAKE ボタン
[DefaultExecutionOrder(-100)]
public partial class RaceHUD : MonoBehaviour
{
    public GameBootstrap game;

    int stickId = -1;
    Vector2 stickOrigin;
    Vector2 touchStick, keyStick;
    bool touchBoost, touchBrake, touchFire, firePressed;
    const int MouseId = 1000000; // TouchInput.jslib のマウス・ペン用IDの下限
    bool usedTouch;
    Texture2D white;
    GUIStyle style;
    readonly GUIContent labelContent = new GUIContent();

    float Unit => Mathf.Min(Screen.width, Screen.height);
    // 3Dと背景は画面いっぱいに保ち、入力判定と表示を同じ安全領域に置く。
    float SidePad { get; set; }
    float BottomPad { get; set; }
    Vector2 FireCenter => new Vector2(Screen.width - SidePad - Unit * 0.165f, BottomPad + Unit * 0.201f);
    float FireR => Unit * 0.104f;
    Vector2 BoostCenter => new Vector2(Screen.width - SidePad - Unit * 0.297f, BottomPad + Unit * 0.36f);
    float BoostR => Unit * 0.082f;
    Rect BoostLabelRect => new Rect(BoostCenter.x-Unit*.14f, Screen.height-BoostCenter.y-Unit*.137f, Unit*.28f, Unit*.045f);
    Vector2 BrakeCenter => new Vector2(Screen.width - SidePad - Unit * 0.38f, BottomPad + Unit * 0.159f);
    float BrakeR => Unit * 0.082f;
    Rect BrakeLabelRect => new Rect(BrakeCenter.x-Unit*.084f,Screen.height-BottomPad-Unit*.072f,Unit*.168f,Unit*.046f);
    float StickRange => Unit * 0.15f / (.75f + .25f*sensitivity);
    const float StickDead = 0.15f;

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RG_InitTouch();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RG_GetTouches(float[] buf, int max, int width, int height);
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RG_TakeEnter();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RG_GridTapGuard(float ms);
#else
    int inputWidth, inputHeight;
#endif
    const int MaxTouches = 10;
    const int TouchStride = 6; // TouchInput.jslib と共通
    readonly float[] touchBuf = new float[MaxTouches * TouchStride + 2]; // 末尾は左右と下端の安全余白

    internal void PrepareGrid()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        RG_GridTapGuard(GameBootstrap.GridTapGuard*1000f);
#endif
        // 最初のシグナルを描くときにコースの標本化とテクスチャ生成を残さない。
        courseMap=new CourseMap(game.track);
    }

    void Awake()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        RG_InitTouch();
#endif
        Input.simulateMouseWithTouches = false;
        white = Texture2D.whiteTexture;
        japaneseFont = Resources.Load<Font>("Fonts/NotoSansJP");
        timingFont = Resources.Load<Font>("Fonts/Oxanium");
        sensitivity = Mathf.Clamp(PlayerPrefs.GetInt(SensitivityKey,1),0,2);
        inverted = PlayerPrefs.GetInt(InvertKey,0) == 1;
    }

    void ResetPointers()
    {
        menuHeld = false;
        stickId = menuPointer = -1;
        touchStick = keyStick = Vector2.zero;
        fingerButton.Clear();
        seenFingers.Clear();
        menuTaps.Clear();
        ShipInput.LeftBoostButton = true;
    }

    void Update()
    {
        ShipInput.LeftBoostButton = false;
        if (game.Sound.PollInterruption()) ResetPointers();
        float dt = Time.unscaledDeltaTime;

        touchBoost = touchBrake = touchFire = firePressed = false;
        ShipInput.BoostPressed = Input.GetKeyDown(KeyCode.Space);
        bool stickSeen = false;
        menuHeld = false;

#if UNITY_WEBGL && !UNITY_EDITOR
        // ブラウザから直接読んだタッチ（複数の指を確実に扱うため）
        int n = RG_GetTouches(touchBuf, MaxTouches, Screen.width, Screen.height);
        float margin=.02f*Unit;
        SidePad=Mathf.Max(0,touchBuf[MaxTouches*TouchStride]-margin);
        BottomPad=Mathf.Max(0,touchBuf[MaxTouches*TouchStride+1]-margin);
        if (n < 0) { ResetPointers(); n = ~n; }
        for (int i = 0; i < n; i++)
        {
            int j = i * TouchStride;
            int id = (int)touchBuf[j], state = (int)touchBuf[j + 5];
            if (id < MouseId) usedTouch = true;
            if ((state & 1) != 0)
            {
                var start = new Vector2(touchBuf[j + 1] * Screen.width, touchBuf[j + 2] * Screen.height);
                HandlePointer(id, start, true, false, ref stickSeen);
            }
            if (state != 1)
            {
                var current = new Vector2(touchBuf[j + 3] * Screen.width, touchBuf[j + 4] * Screen.height);
                HandlePointer(id, current, false, (state & 2) != 0, ref stickSeen);
            }
        }
#else
#if UNITY_ANDROID && !UNITY_EDITOR
        Rect safe=Screen.safeArea;
        SidePad=Mathf.Max(0f,Mathf.Max(safe.xMin,Screen.width-safe.xMax)-Unit*.02f);
        BottomPad=Mathf.Max(0f,safe.yMin-Unit*.02f);
#endif
        if (inputWidth != Screen.width || inputHeight != Screen.height)
        {
            ResetPointers();
            inputWidth = Screen.width;
            inputHeight = Screen.height;
        }
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            usedTouch = true;
            if (t.phase != TouchPhase.Canceled)
                HandlePointer(t.fingerId, t.position, t.phase == TouchPhase.Began,
                    t.phase == TouchPhase.Ended, ref stickSeen);
        }
        if (Input.touchCount == 0)
        {
            if (Input.GetMouseButton(0) || Input.GetMouseButtonDown(0))
                HandlePointer(MouseId, Input.mousePosition, Input.GetMouseButtonDown(0), false, ref stickSeen);
            if (Input.GetMouseButtonUp(0))
                HandlePointer(MouseId, Input.mousePosition, false, true, ref stickSeen);
        }
#endif
        if (!menuHeld) menuPointer = -1; // キャンセル、フォーカス喪失
        if (!stickSeen) { stickId = -1; touchStick = Vector2.zero; }
        CleanupFingers();

        // --- キーボード ---
        Vector2 k = Vector2.zero;
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) k.x -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) k.x += 1f;
        if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) k.y += 1f;
        if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) k.y -= 1f;
        keyStick = Vector2.MoveTowards(keyStick, k, 5f * dt);

        ShipInput.Steer = Mathf.Clamp(touchStick.x + keyStick.x, -1f, 1f);
        ShipInput.Lift = Mathf.Clamp(touchStick.y + keyStick.y, -1f, 1f) * (inverted ? -1 : 1);
        ShipInput.Boost = touchBoost || Input.GetKey(KeyCode.Space);
        ShipInput.Brake = touchBrake || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        ShipInput.FirePressed = firePressed || Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.K);
        ShipInput.Fire = touchFire || Input.GetKey(KeyCode.J) || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.K);

        HandleMenus();
        menuTaps.Clear();
    }

    // ---------------- 機体選択・リザルトの画面の操作 ----------------

    Rect CardRect(int i)
    {
        return Box(.526f+.225f*(i%2),.184f+(i/2)*.15f,.21f,.128f);
    }
    // 余白は最寄りのカードに含める。最下段とスタートの間には離隔を残す。
    Rect CardHitRect(int i)
    {
        return Box(.5185f+.225f*(i%2),.173f+(i/2)*.15f,.225f,.15f);
    }
    Rect PreviewRect => Box(.021f,.2f,.45f,.49f);
    Rect StartRect => Box(.526f,.812f,.435f,.122f);
    Rect ResultsRect => Box(.732f,.84f,.223f,.11f);

    // Enter（テンキーのEnter、日本語入力オンのときの Enter も含む）
    bool EnterPressed()
    {
        bool k = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#if UNITY_WEBGL && !UNITY_EDITOR
        if (RG_TakeEnter() != 0) k = true;
#endif
        return k;
    }

    // メニューは同じ領域で押して離した場合にだけ確定。走行中のボタンは押した瞬間に反応。
    struct MenuTap
    {
        public Vector2 down, up;
        public bool touch;
        public bool Inside(Rect r) => r.Contains(down) && r.Contains(up);
    }
    readonly System.Collections.Generic.List<MenuTap> menuTaps = new System.Collections.Generic.List<MenuTap>();
    int menuPointer = -1;
    bool menuHeld;
    Vector2 menuOrigin;

    void HandlePointer(int id, Vector2 p, bool began, bool ended, ref bool stickSeen)
    {
        if (game.phase==GameBootstrap.Phase.Grid && !game.Paused)
        {
            if (began) game.SkipGrid();
            return;
        }
        if (game.phase == GameBootstrap.Phase.Select || game.phase == GameBootstrap.Phase.Finish ||
            game.phase == GameBootstrap.Phase.Results || game.Paused || id == menuPointer ||
            (began && PauseRect.Contains(new Vector2(p.x, Screen.height-p.y))))
        {
            Vector2 at = new Vector2(p.x, Screen.height - p.y);
            if (began && menuPointer == -1)
            {
                menuPointer = id;
                menuOrigin = at;
            }
            if (id != menuPointer) return;
            menuHeld = !ended;
            if (ended)
            {
                menuTaps.Add(new MenuTap { down = menuOrigin, up = at, touch = id < MouseId });
                menuPointer = -1;
            }
            return;
        }
        // 画面の左半分はスティック、右半分はボタン（ボタン間に少し余裕を持たせる）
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
        // ボタンの境目の微小なぶれには反応せず、別のボタンの内側まで滑らせたら切り替える。
        bool holding = fingerButton.TryGetValue(id, out int btn);
        if (!holding && (!began || p.x < Screen.width * .5f)) return;
        float df = (p - FireCenter).magnitude / FireR;
        float db = (p - BoostCenter).magnitude / BoostR;
        if (!holding && BoostLabelRect.Contains(new Vector2(p.x, Screen.height-p.y))) db = 0;
        float dk = (p - BrakeCenter).magnitude / BrakeR;
        if (!holding && BrakeLabelRect.Contains(new Vector2(p.x, Screen.height-p.y))) dk = 0;
        float nearest = Mathf.Min(df, Mathf.Min(db, dk));
        if (!holding || nearest < .86f)
        {
            int next = nearest == df ? 1 : nearest == db ? 2 : 3;
            // 射撃の外側と下側にも親指の余裕を取る。隣のボタンの判定を優先する。
            if (!holding && nearest > 1.32f)
            {
                if (df > 1.55f) return;
                next = 1;
            }
            if (next != btn)
            {
                if (btn == 2) ShipInput.LeftBoostButton = true;
                fingerButton[id] = btn = next;
                if (btn == 2) ShipInput.BoostPressed = true;
                if (btn == 1) firePressed = true;
            }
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


    // アイコンは生成原画をアトラスのまま読み、ラベルは共通のフォントで別に重ねる。
    static readonly Rect[] cells = {
        new Rect(48,41,378,378), new Rect(32,47,570,570), new Rect(0,0,1254,1254),
        new Rect(47,435,378,378),new Rect(513,514,226,226),new Rect(824,431,382,382),
        new Rect(697,81,486,486),new Rect(472,867,308,308)
    };
    static readonly Color Frost = new Color(.68f,.93f,1f);
    static readonly Color Lemon = new Color(1,.86f,.24f);
    static readonly Color Navy = new Color(.009f,.039f,.106f,.89f);
    static readonly Color Tint = new Color(.020f,.072f,.158f,.94f);

    void Icon(int index,Vector2 at,float width,float alpha=1,float angle=0,bool outline=false)
    {
        Rect uv=cells[index];
        var texture = index == 2 ? RaceArt.ReverseThrust :
            index == 1 || index == 6 ? RaceArt.Signals : RaceArt.Icons;
        var old=GUI.color;
        var before=GUI.matrix;
        if(angle!=0) GUIUtility.RotateAroundPivot(angle,at);
        var dest=new Rect(at.x-width*.5f,at.y-width*.5f,width,width);
        var source=new Rect(uv.x/1254f,1-uv.yMax/1254f,uv.width/1254f,uv.height/1254f);
        if(index==7 || outline)
        {
            // 空、白い雲、暗い内壁のどこでも輪郭を残す。原画のアルファをそのまま使う。
            float d=Mathf.Max(1,Unit*.0026f);
            GUI.color=new Color(.002f,.015f,.053f,.94f);
            for(int i=0;i<4;i++)
            {
                var behind=dest;
                behind.x+=i==0?-d:i==1?d:0;
                behind.y+=i==2?-d:i==3?d:0;
                GUI.DrawTextureWithTexCoords(behind,texture,source);
            }
        }
        GUI.color=new Color(1,1,1,alpha);
        GUI.DrawTextureWithTexCoords(dest,texture,source);
        GUI.matrix=before;
        GUI.color=old;
    }
    void Fill(Rect r,Color c)
    {
        var old=GUI.color;
        // 細い枠の両端を描画ピクセルに揃え、縮小時も最低1ピクセルを確保する。
        if (r.width<=0 || r.height<=0) return;
        float x=Mathf.Round(r.x), y=Mathf.Round(r.y);
        r=new Rect(x,y,Mathf.Max(1,Mathf.Round(r.xMax)-x),Mathf.Max(1,Mathf.Round(r.yMax)-y));
        GUI.color=c; GUI.DrawTexture(r,white); GUI.color=old;
    }

    void Label(Rect r,string message,float size,TextAnchor align,Color color,bool italic=false,bool fitWidth=false,bool outline=true)
    {
        if(string.IsNullOrEmpty(message)) return;
        // 2行の操作ガイドも枠を半分ずつ使い、行ごとに幅を合わせる。
        int split=message.IndexOf('\n');
        if(split>=0)
        {
            r.height*=.5f;
            Label(r,message.Substring(0,split),size,align,color,italic,fitWidth,outline);
            r.y+=r.height;
            Label(r,message.Substring(split+1),size,align,color,italic,fitWidth,outline);
            return;
        }
        if(style==null) style=new GUIStyle(GUI.skin.label) { padding=new RectOffset(),wordWrap=false,clipping=TextClipping.Overflow };
        bool local=Japanese(message);
        bool menu=game.phase==GameBootstrap.Phase.Select || game.phase==GameBootstrap.Phase.Results || game.Paused;
        if(menu) outline=false;
        style.font=local?japaneseFont:timingFont;
        if(local) { italic=italic && menu && size>=.042f; fitWidth=true; }
        style.fontSize=Mathf.Max(8,Mathf.RoundToInt(Unit*size));
        style.alignment=align;
        style.fontStyle=italic ? FontStyle.Italic : FontStyle.Normal;
        if(fitWidth)
        {
            labelContent.text=message;
            float width=style.CalcSize(labelContent).x;
            if(width>r.width) style.fontSize=Mathf.Max(1,Mathf.FloorToInt(style.fontSize*r.width/width));
        }
        if (!outline)
        {
            style.normal.textColor=color;
            GUI.Label(r,message,style);
            return;
        }
        float d=Mathf.Max(1,Unit*size*.048f);
        var shade=r;
        style.normal.textColor=new Color(.003f,.033f,.08f,color.a*.88f);
        shade.y+=1.7f*d;
        GUI.Label(shade,message,style);
        if(italic)
        {
            shade.x-=d; shade.y-=d; GUI.Label(shade,message,style);
            shade.y-=1.5f*d; GUI.Label(shade,message,style);
            shade.x+=2*d; GUI.Label(shade,message,style);
            shade.y+=1.5f*d; GUI.Label(shade,message,style);
        }
        style.normal.textColor=color;
        GUI.Label(r,message,style);
    }

    void OnGUI()
    {
        if(Event.current.type!=EventType.Repaint || game==null || game.ship==null) return;
        if(bookOpen) DrawBook();
        else if(confirmExit) DrawPause();
        else if(page==Page.Options) DrawOptions();
        else if(game.Paused) DrawPause();
        else if(game.phase==GameBootstrap.Phase.Select) DrawSelect();
        else if(game.phase==GameBootstrap.Phase.Finish) DrawFinish();
        else if(game.phase==GameBootstrap.Phase.Results) DrawResults();
        else if(game.phase==GameBootstrap.Phase.Grid) return;
        else { DrawRace(); Button(PauseRect,"一時停止",false,.029f); }
        if(Screen.height>Screen.width && page!=Page.Title && page!=Page.Options && page!=Page.Guide)
        {
            var r=new Rect(0,Screen.height*.42f,Screen.width,Screen.height*.12f);
            Fill(r,Navy);
            Label(r,"横向きでプレイ",.05f,TextAnchor.MiddleCenter,Color.white);
        }
    }

    // ---------------- 発進とゴール ----------------

    void DrawSignal(HoverShip ship, float w, float h, float u)
    {
        int signal=game.Signal;
        bool rocket=ship.RocketActive;
        if (signal<0 && !rocket) return;
        float mid=w*.5f;
        var center=TextAnchor.MiddleCenter;
        Color green=new Color(.34f,1,.68f);
        if (signal>0 && game.Plan!=null)
        {
            var p=game.Plan;
            string route=(p.Count>1?(p.Round+1)+" / "+p.Count+"     ":"")+game.track.Route.name;
            Label(new Rect(0,h*.148f,w,.058f*u),route,.035f,center,Frost,true);
        }
        if (signal>=0)
        {
            float age = signal==0 ? -game.countdown : signal-game.countdown;
            float pop=1-Mathf.SmoothStep(0,1,age*6);
            // 発進後は信号を上へ逃がし、初弾から命中を見えるようにする。
            float lift=signal==0 ? .066f-.026f*pop : 0;
            Label(new Rect(0,h*(.216f-lift),w,.19f*u),signal==0?"GO!":signal.ToString(),
                signal==0?.131f+.014f*pop:.146f+.025f*pop,center,signal==0?green:Color.white,true);
            // 3灯を順に点灯。発進フレームで一斉にグリーンにする。
            for(int i=0;i<3;i++)
            {
                var slot=new Rect(mid+(i-1)*.114f*u-.052f*u,(.408f-lift)*h,.104f*u,.024f*u);
                Fill(slot,Navy);
                if (signal==0 || i<=3-signal)
                {
                    float pad=.004f*u;
                    Fill(new Rect(slot.x+pad,slot.y+pad,slot.width-2*pad,slot.height-2*pad),
                        signal==0?green:signal==1?Lemon:new Color(1,.26f,.18f));
                }
            }
        }
        if (rocket)
        {
            float t=ship.RocketFraction;
            Label(new Rect(0,h*.112f,w,.047f*u),ship.Restarts>0?"再スタート":"ROCKET START",.042f,center,Lemon,true);
            var bar=new Rect(mid-u*.17f,.162f*h,.34f*u,.009f*u);
            Fill(bar,Navy);
            bar.width*=t;
            Fill(bar,Frost);
        }
    }

    void DrawFinish()
    {
        float w=Screen.width, h=Screen.height, u=Unit;
        var center=TextAnchor.MiddleCenter;
        var me=game.player;
        float t=game.FinishElapsed;
        float pop=1-Mathf.SmoothStep(0,1,t/.33f);
        float sweep=Mathf.SmoothStep(0,1,t/.48f);
        if (t<.3f) Fill(new Rect(0,0,w,h),new Color(1,.96f,.75f,.34f*pop));
        var accent=me.finishPos==1?Lemon:Frost;
        float mid=w*.5f, y=h*.122f;
        // 再生中も機体を遮らない高さで、チェッカーが両側から入って止まる。
        if (sweep>0)
        {
            for(int side=-1;side<=1;side+=2)
            {
                float x=mid+side*u*(.287f+.14f*(1-sweep));
                float cell=u*.022f;
                for (int col=0;col<7;col++)
                {
                    float alpha=sweep*(1f-col*.12f);
                    for (int row=0;row<3;row++)
                    {
                        Color c=(row+col)%2==0?accent:Navy;
                        c.a=alpha;
                        Fill(new Rect(x+(side*col-(row-1)*.32f-.5f)*cell,y+(row-1.5f)*cell,cell+.4f,cell+.2f),c);
                    }
                }
                float len=u*.215f*sweep;
                Fill(new Rect(x+(side<0?-len:0),y+cell*2.05f,len,u*.004f),accent);
            }
        }
        Label(new Rect(0,y-h*.075f,w,h*.15f),"FINISH",.122f+.067f*pop,center,Color.white,true);
        float settle=Mathf.SmoothStep(0,1,(t-.12f)*4f);
        if (game.Practice)
            Label(new Rect(0,h*.192f,w,h*.09f),"練習完了",.057f,center,Frost,true);
        else
        {
            // 着順と得点順が違うときも両方を表示。集計前の順位はレース終了まで変動する。
            float x=mid-u*.318f, gap=u*(.01f+(1-settle)*.48f);
            Rect finish=new Rect(x-gap,h*.205f,.318f*u,.084f*u);
            Rect score=new Rect(mid+gap,finish.y,finish.width,finish.height);
            Fill(finish,Navy);
            Fill(score,Navy);
            Label(finish,$"走行 {me.finishPos}位",.049f,center,Frost,true,true);
            Label(score,(game.StandingsFinal?"得点 ":"暫定得点 ")+game.ScorePlace+"位",.049f,center,Lemon,true,true);
            Label(new Rect(mid-u*.36f,h*.293f,u*.72f,h*.061f),
                $"+{me.finishBonus:N0} PTS   /   {me.Score:N0} PTS",.036f,center,Color.white,true,true);
        }
        Label(new Rect(.045f*w,h*.842f,.45f*w,.1f*h),game.ship.spec.name+"    "+LapTime(game.raceTime),.044f,
            TextAnchor.MiddleLeft,Color.white,true);
        if (game.FinishElapsed<1f) return;
        var skip=ResultsRect;
        Fill(skip,Navy);
        Label(skip,"結果へ",.04f,center,Frost,true);
        skip.y=skip.yMax-.006f*u;
        skip.height=.006f*u;
        skip.width*=Mathf.Clamp01((GameBootstrap.FlybyDuration-game.FinishElapsed)/(GameBootstrap.FlybyDuration-1));
        Fill(skip,Frost);
    }

    // ---------------- リザルト ----------------

    static string LapTime(float time) => FormatCentis(Mathf.RoundToInt(time*100));

    static string FormatCentis(int ticks)
    {
        return string.Format("{0}:{1:00}.{2:00}",ticks/6000,(ticks/100)%60,ticks%100);
    }

    // 白い照準は機首、水色の矢印は少し先のコース。自動操舵はしない。
    Rect DrawRoute(Camera cam,HoverShip ship,Vector2 aim,float w,float h)
    {
        var t=game.track;
        float s=ship.Progress;
        // 入口で視点が回るにつれ、誘導先も開口部から内壁の進行方向へ移す。
        float attach=t.RideWeight(s);
        float look=Mathf.Lerp(t.GuideDistance(s,ship.Speed),120f,attach);
        Vector2 offset=t.InTube(s+look,1f) ? new Vector2(ship.X,ship.Y)*(.77f*attach) : Vector2.zero;
        if(t.NearFeature(s,515,t.CourseId==Track.HighriseId?96:0,out var feature,out float d))
        {
            // タワー中央には誘導しない。工場では到達時に開いている高さを予告。
            look=Mathf.Clamp(d,95,look);
            if(t.CourseId==Track.HighriseId)
            {
                float side=Mathf.Abs(ship.X)>5 ? Mathf.Sign(ship.X) : feature.RushSide;
                offset.x=side*62*Mathf.SmoothStep(0,1,(515-d)/195);
            }
            else offset.y=feature.TargetY(ship,d)*Mathf.SmoothStep(0,1,(515-d)/128);
        }
        if(t.ForkAt(s+look,out var path))
        {
            float lane=path.Axis(ship.X,ship.Y);
            offset=path.Offset(Mathf.Abs(lane)<3?path.FastSide:Mathf.Sign(lane));
        }
        if(t.Meteors.Length!=0) offset=t.AvoidMeteor(ship,offset);
        var hazard=t.Approach(s,530,out float gap);
        if(hazard!=null)
        {
            offset=Vector2.Lerp(offset,hazard.Passage(ship,gap,offset),Mathf.SmoothStep(0,1,(530-gap)/155));
            look=Mathf.Clamp(gap,88,look);
        }
        var sp=cam.WorldToScreenPoint(t.Point(s+look,offset.x,offset.y));
        var pt=new Vector2(sp.x,h-sp.y);
        var center=new Vector2(w*.5f,h*.48f);
        if(sp.z<=0) pt=center+(center-pt).normalized*w;
        bool edge = pt.x<w*.12f || pt.x>w*.88f || pt.y<h*.17f || pt.y>h*.72f || sp.z<=0;
        var delta=pt-aim;
        if(edge)
        {
            var dir=pt-center;
            float factor=Mathf.Max(Mathf.Abs(dir.x)/(w*.37f),Mathf.Abs(dir.y)/(h*.26f));
            pt=center+dir/Mathf.Max(1,factor);
            delta=dir;
        }
        bool straight=!edge && delta.magnitude<h*.065f;
        float angle=straight ? 0 : Mathf.Atan2(delta.x,-delta.y)*Mathf.Rad2Deg;
        if(straight) pt=aim-Vector2.up*(h*.094f);
        else if(!edge && delta.magnitude<h*.093f) pt=aim+delta.normalized*(h*.093f);
        pt=FlightGuide.LimitCue(pt,w,h);
        var map=MapRect;
        if(pt.x>map.x-h*.046f && pt.y<MapArea.yMax+h*.046f) pt.y=MapArea.yMax+h*.046f;
        float size=edge?h*.087f:straight?h*.047f:h*.061f;
        Icon(6,pt,size,straight?.87f:1,angle);
        return new Rect(pt.x-.59f*size,pt.y-.59f*size,1.18f*size,1.18f*size);
    }

    // チューブ内の回転指示や分岐・障害物の案内を撃墜通知より優先する。
    void GuidePlate(Rect rect)
    {
        Fill(rect,Navy);
        float until=game.cannon.DownUntil;
        if (until>Time.time && rect.Overlaps(DownRect)) downLeftUntil=until;
    }

    void DrawFeature(HoverShip ship)
    {
        var track=game.track;
        if(game.player.finished || game.Signal>=0 || ship.Recovering) return;
        float u=Unit;
        var plate=new Rect(Screen.width*.5f-.266f*u,.21f*u,.532f*u,.065f*u);
        var center=TextAnchor.MiddleCenter;
        if(track.CourseId==Track.Night && (ship.SpotlightOn || ship.LightClear))
        {
            bool lit=ship.SpotlightOn;
            var tint=lit ? new Color(1,.65f,.16f) : Frost;
            var tag=new Rect(Screen.width*.5f-.228f*u,.144f*u,.456f*u,.054f*u);
            GuidePlate(tag);
            Fill(new Rect(tag.x,tag.y,3,tag.height),tint);
            Fill(new Rect(tag.xMax-3,tag.y,3,tag.height),tint);
            Label(tag,lit ? "ライト照射中" : ship.BrokeLight ? "照射解除" : "ライト回避",.032f,center,tint,true);
        }
        if(Time.time<ship.ObstacleUntil)
        {
            GuidePlate(plate);
            Label(plate,"HP  -"+ship.ObstacleDamage,.034f,center,new Color(1,.52f,.33f),true);
            return;
        }
        if(ship.BaseWarning)
        {
            plate.width=.69f*u;
            plate.center=new Vector2(Screen.width*.5f,plate.center.y);
            GuidePlate(plate);
            Label(plate,ship.MissileAlert ? "ミサイル　加速で回避" :
                ship.FlakWarning ? "地上砲火　左右に回避" : "対空砲　左右に回避",.033f,center,Lemon,true);
            return;
        }
        if(track.ForkAt(ship.Progress,out var fork,620) && fork.distance<55)
        {
            plate.width=u*.70f;
            plate.center=new Vector2(Screen.width*.5f,plate.center.y);
            GuidePlate(plate);
            Label(plate,fork.vertical?"上  超加速　／　下  金の的":"左  近道　／　右  的",.033f,center,Frost);
            return;
        }
        var h=track.Approach(ship.Progress,525,out float distance);
        if(h!=null)
        {
            // 岩のすぐ手前ではリングと誘導灯だけを残す。通過点の表示中は案内の位置を下げる。
            if(h.kind==Track.Dunes)
            {
                if(distance<105) return;
                if(Screen.width>=1.8f*u)
                    plate.y=Mathf.SmoothStep(PauseRect.yMax+.012f*u,.23f*u,game.player.popupTime*4);
            }
            GuidePlate(plate);
            if(h.kind==Track.Dunes)
                Label(plate,Track.RockPasses[h.index].Cue,.033f,center,Frost);
            else Label(plate,h.Cue+"    "+Mathf.CeilToInt(distance)+" m",.033f,center,Lemon,true);
            return;
        }
        if(track.Meteors.Length!=0)
        {
            var rock=track.NextMeteor(ship.Progress,480,out float gap);
            bool hit=Time.time<ship.MeteorHitUntil;
            if(!hit && (rock==null || ship.RocketActive)) return;
            if(!hit)
            {
                Vector3 ray=rock.center-ship.transform.position;
                float miss=Vector3.Cross(ship.MoveDir,ray).magnitude;
                if(miss>rock.radius+22 || Vector3.Dot(ship.MoveDir,ray)<0) return;
            }
            GuidePlate(plate);
            Label(plate,hit?"HP  -"+HoverShip.MeteorDamage:"METEOR    "+Mathf.CeilToInt(gap)+" m",
                .034f,center,new Color(1,.51f,.36f),true);
            return;
        }
        if(track.NearFeature(ship.Progress,590,0,out var entry,out float d))
        {
            GuidePlate(plate);
            if(track.CourseId==Track.HighriseId)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    bool rush=entry.RushSide==side;
                    var cell=new Rect(plate.center.x+u*(side*.165f-.10f),plate.y,u*.20f,plate.height);
                    Label(cell,rush?"RUSH":"CHARGE",.034f,center,rush?Lemon:Frost,true);
                }
                Label(plate,Mathf.CeilToInt(d)+" m",.027f,center,Color.white);
            }
            else Label(plate,"HEAT VENT    "+Mathf.CeilToInt(d)+" m",.034f,center,Frost,true);
        }
        else if(Time.time<ship.PassageUntil && ship.LastPassage!=HoverShip.Passage.None)
        {
            GuidePlate(plate);
            bool hot=ship.LastPassage==HoverShip.Passage.Heat;
            Label(plate,hot?"HEAT   /   -22% SPEED":ship.LastPassage==HoverShip.Passage.Clean?"CLEAR":"CHARGED",
                .037f,center,hot?new Color(1,.46f,.19f):Frost,true);
        }
    }

    static readonly Color RepairMint=new(.39f,1,.66f);
    // 小数のダメージでも、満タン表示と次のリングで獲得できる内容を一致させる。
    static int DisplayHP(float value,float max)
        => value<max ? Mathf.Min(Mathf.CeilToInt(value),(int)max-1) : Mathf.CeilToInt(value);

    void DrawHull(HoverShip ship,Camera cam)
    {
        float u=Unit;
        float fraction=ship.Hull/ship.MaxHull;
        bool low=ship.LowHull;
        int hp=DisplayHP(ship.Hull,ship.MaxHull);
        Color color=low ? new Color(1,.38f,.23f) : ship.RepairFlash>0 ? RepairMint : Frost;
        float heat=ship.WeaponFlash, loss=ship.LossDisplay;
        Rect panel=new Rect(SidePad+.054f*u,.144f*u,.431f*u,.055f*u);
        Fill(panel,Color.Lerp(Navy,new Color(.56f,.026f,.044f,.94f),heat));
        color=Color.Lerp(color,Color.white,heat);
        Label(new Rect(panel.x+.011f*u,panel.y,.21f*u,panel.height),
            "HP  "+hp+"/"+ship.MaxHull.ToString("0"),.028f,TextAnchor.MiddleLeft,color);
        Rect line=new Rect(SidePad+.307f*u,panel.y+.017f*u,.162f*u,.020f*u);
        Fill(line,new Color(.43f,.58f,.76f,.55f));
        if (loss>0 && ship.HullBeforeVolley>ship.Hull)
        {
            // 連続被弾をまとめ、残りHPの隣とゲージの減った区間だけに表示。
            int taken=DisplayHP(ship.HullBeforeVolley,ship.MaxHull)-hp;
            if (taken>0)
                Label(new Rect(line.x-.092f*u,panel.y,.082f*u,panel.height),
                    "-"+taken,.030f,TextAnchor.MiddleRight,new Color(1,.75f,.29f,loss),true,true);
            var lost=line;
            lost.xMin=line.x+line.width*fraction;
            lost.xMax=line.x+line.width*ship.HullBeforeVolley/ship.MaxHull;
            Fill(lost,new Color(1,.34f,.055f,loss));
        }
        line.width*=fraction;
        Fill(line,color);
        if (ship.RepairFlash>0)
        {
            string notice=ship.FullHullBonus ? "HP MAX   +"+Racer.FullHullPoints+" PTS" : "HP  +"+Mathf.CeilToInt(ship.Restored);
            Label(new Rect(0,.314f*u,Screen.width,.069f*u),notice,.044f,TextAnchor.MiddleCenter,RepairMint,true);
        }
        if (cam==null || ship.Recovering) return;
        if (ship.GateActive && ship.RepairFlash<=0)
        {
            string title=ship.SuperActive ? "SUPER BOOST" : "BOOST";
            if(ship.BoostStacked) title+="+";
            if(ship.GateStreak>1) title+="  ×"+ship.GateStreak;
            else if(!ship.SuperActive && !ship.BoostStacked) title+="!";
            Label(new Rect(0,.314f*u,Screen.width,.069f*u),title,.044f,TextAnchor.MiddleCenter,Lemon,true);
        }
        DrawGateMarker(ship,cam,game.track.Repairs,fraction<1?"HP+":"+"+Racer.FullHullPoints,RepairMint);
        DrawGateMarker(ship,cam,game.track.BoostGates,"BOOST",Lemon);
    }

    void DrawGateMarker(HoverShip ship,Camera cam,Track.Gate[] gates,string kind,Color color)
    {
        float u=Unit;
        for(int i=0;i<gates.Length;i++)
        {
            var gate=gates[i];
            float ahead=game.track.Wrap(gate.s-ship.Progress);
            if(Track.Divided(ship.Branch,game.track.Branch(gate.s,gate.offset.x,gate.offset.y))) continue;
            if (ahead<45 || ahead>720) continue;
            // 壁の反対側は画角の外に隠れる。操縦軸での最短方向を案内する。
            if(ship.OnWall && game.track.InTube(gate.s))
            {
                float turn=Mathf.DeltaAngle(ship.ControlRoll*Mathf.Rad2Deg,gate.RollDegrees);
                bool choice=i+1<gates.Length && gates[i+1].s==gate.s && gates[i+1].offset!=gate.offset;
                if(choice)
                {
                    float alternate=Mathf.DeltaAngle(ship.ControlRoll*Mathf.Rad2Deg,gates[i+1].RollDegrees);
                    if(Mathf.Abs(alternate)<Mathf.Abs(turn)) { turn=alternate; gate=gates[i+1]; }
                }
                string cue=Mathf.Abs(turn)<23 ? (gate.super?"SUPER":kind) : choice?"左 / 右":turn>0 ? "右に回転" : "左に回転";
                if(gate.super) color=new Color(1,.52f,.43f);
                var strip=new Rect((Screen.width-.39f*u)*.5f,(gates==game.track.Repairs?.273f:.218f)*u,.39f*u,.05f*u);
                GuidePlate(strip);
                Label(new Rect(strip.x,strip.y,.22f*u,strip.height),cue,.027f,TextAnchor.MiddleCenter,color,true);
                Label(new Rect(strip.x+.22f*u,strip.y,.15f*u,strip.height),Mathf.CeilToInt(ahead)+" m",.027f,TextAnchor.MiddleRight,color,true);
                return;
            }
            if (ahead>430) continue;
            var sp=cam.WorldToScreenPoint(gate.world);
            if (sp.z<25) continue;
            float y=Screen.height-sp.y;
            if (y<Unit*.23f || y>Unit*.72f || sp.x<Unit*.18f || sp.x>Screen.width-Unit*.23f) continue;
            float width=(gate.total>1?.312f:.242f)*u;
            var rect=new Rect(sp.x-width*.5f,y+.051f*u,width,.044f*u);
            if(rect.Overlaps(MapArea)) continue;
            GuidePlate(rect);
            string counter=gate.total>1?" "+gate.step+"/"+gate.total:"";
            Label(rect,(gate.super?"SUPER":gate.apex?"APEX":kind)+counter+"  "+Mathf.CeilToInt(ahead)+" m",.026f,TextAnchor.MiddleCenter,gate.super?new Color(1,.54f,.46f):color);
            return;
        }
    }

    void DrawRecovery(HoverShip ship)
    {
        float age=ship.RecoveryElapsed;
        bool falling=age<HoverShip.FallSeconds;
        var ink=falling ? new Color(1,.55f,.24f) : RepairMint;
        Label(Box(.1f,.165f,.8f,.112f),falling?"撃墜":"再出撃",.075f*Fit,TextAnchor.MiddleCenter,ink,true);
        var timer=Box(.362f,.787f,.276f,.087f);
        Fill(timer,Navy);
        float left=HoverShip.RecoveryDuration-age;
        Label(timer,"復帰まで "+Mathf.Max(0,left).ToString("0.0")+" 秒",.038f,TextAnchor.MiddleCenter,Color.white,true);
        timer.y=timer.yMax;
        timer.height=Unit*.008f;
        timer.width*=Mathf.Clamp01(age/HoverShip.RecoveryDuration);
        Fill(timer,ink);
    }

    // CPの下、加速表示の上。案内と重なったら、その通知が消えるまでHPの下に寄せる。
    float downLeftUntil;
    Rect DownRect => new Rect(Screen.width*.5f-.352f*Unit,.237f*Unit,.704f*Unit,.075f*Unit);

    void DrawDown(MainCannon gun,bool busy)
    {
        float u=Unit;
        float left=gun.DownUntil-Time.time;
        if (left<=0) return;
        float age=MainCannon.DownDuration-left;
        float enter=1-Mathf.SmoothStep(0,1,age/.18f);
        float alpha=Mathf.SmoothStep(0,1,left/.26f);
        var r=DownRect;
        if (busy || downLeftUntil>Time.time)
        {
            downLeftUntil=gun.DownUntil;
            r.x=SidePad+.054f*u;
            r.y=.258f*u;
            r.width=Mathf.Min(r.width,Screen.width*.5f-r.x-.23f*u);
        }
        r.x-=enter*.026f*u;
        float accent=Mathf.SmoothStep(0,1,age/.32f);
        Color gold=Color.Lerp(Color.white,Lemon,accent);
        gold.a=alpha;
        var ink=new Color(.012f,.035f,.092f,alpha);
        bool compact=r.width<.54f*u;
        float scoreWidth=r.width*(compact?.43f:.316f);
        var score=new Rect(r.xMax-scoreWidth,r.y,scoreWidth,r.height);

        // 斜めの帯に光が走る。文字は傾けず、数字だけ加速表示と同じ書体を使う。
        var before=GUI.matrix;
        var skew=Matrix4x4.identity;
        skew.m01=-.22f;
        skew.m03=.22f*r.center.y;
        GUI.matrix=before*skew;
        Fill(r,new Color(.01f,.043f,.108f,.91f*alpha));
        Fill(new Rect(r.x-.012f*u,r.y,.008f*u,r.height),gold);
        Fill(score,gold);
        Fill(new Rect(r.x,r.yMax-.005f*u,r.width*accent,.005f*u),gold);
        if (accent<1)
            Fill(new Rect(r.x+accent*(r.width-.05f*u),r.y,.05f*u,r.height),new Color(1,1,1,.32f*(1-accent)));
        GUI.matrix=before;

        var mid=TextAnchor.MiddleCenter;
        int count=gun.DownCount;
        if (!compact)
        {
            var name=new Rect(r.x+.018f*r.width,r.y,.26f*r.width,r.height);
            Label(name,count>1?"×"+count:gun.DownName,count>1?.049f:.036f,mid,new Color(Frost.r,Frost.g,1,alpha),true,true,false);
        }
        float x=r.x+(compact?.024f:.298f)*r.width;
        var title=new Rect(x,r.y,score.x-x-.024f*r.width,r.height);
        Label(title,compact && count>1?count+"機撃墜":"敵機撃墜",.055f,mid,new Color(1,1,1,alpha),false,true,false);
        score.xMin+=.012f*u;
        score.xMax-=.012f*u;
        Label(score,"+"+(Racer.KnockoutPoints*count).ToString("N0"),.061f+.009f*enter,mid,ink,true,true,false);
    }

    void DrawConfirmation(MainCannon gun,Vector2 aim)
    {
        float u=Unit;
        if (Time.time>=gun.MarkerUntil) return;
        bool broken=gun.Marker.destroyed;
        float life=(gun.MarkerUntil-Time.time)/(broken?.34f:.21f);
        float alpha=Mathf.SmoothStep(0,1,life*2);
        float gap=u*(.024f+.022f*Mathf.Pow(life,4));
        float length=u*(broken?.038f:gun.Marker.OnShip?.030f:.025f);
        float stroke=Mathf.Max(2f,u*(broken?.008f:gun.Marker.OnShip?.007f:.006f));
        Color color=broken?Lemon:gun.Marker.OnShip?Color.white:Frost;
        color.a=alpha;
        // 四隅から照準へ収束。逆光でも輪郭を残し、中央の相手は隠さない。
        var old=GUI.matrix;
        GUIUtility.RotateAroundPivot(45,aim);
        for(int i=0;i<4;i++)
        {
            bool horizontal=i<2;
            float offset=(i%2==0?-1:1)*(gap+length*.5f);
            Rect line=new Rect(0,0,horizontal?length:stroke,horizontal?stroke:length);
            line.center=aim+(horizontal?Vector2.right:Vector2.up)*offset;
            Rect edge=line;
            float pad=Mathf.Max(1,u*.003f);
            edge.xMin-=pad;edge.xMax+=pad;edge.yMin-=pad;edge.yMax+=pad;
            Fill(edge,new Color(.04f,.07f,.15f,.9f*alpha));
            Fill(line,color);
        }
        GUI.matrix=old;
    }

    // 自機の前の候補を距離順に並べ、ロック中の機体を含めて最大3つに絞る。
    const int MarkerLimit=3;
    readonly (Racer rival,float ahead)[] aheadList=new (Racer,float)[GameBootstrap.ShipCount];
    readonly Rect[] marks=new Rect[MarkerLimit];

    static Color MarkerColor(Racer pilot) => Color.Lerp(pilot.ship.spec.color,Color.white,.14f);

    void RankTag(Racer pilot,Rect tag,float alpha)
    {
        Color c=MarkerColor(pilot);
        c.a=alpha;
        Fill(tag,new Color(.01f,.036f,.091f,.87f*alpha));
        Fill(new Rect(tag.x,tag.y,tag.width*.19f,tag.height),c);
        tag.x+=tag.width*.09f;
        Label(tag,pilot.position.ToString(),.028f,TextAnchor.MiddleCenter,new Color(1,1,1,alpha));
    }

    Racer PilotOf(HoverShip other)
    {
        if(other==null) return null;
        foreach(var pilot in game.racers) if(pilot.ship==other) return pilot;
        return null;
    }

    // 照準、進路の矢印、ロック表示を順に優先し、残る空間にだけ通常の順位札を置く。
    Rect LockLabel(Rect frame,float width,Rect sight,Rect arrow)
    {
        float u=Unit, gap=u*.012f;
        var label=new Rect(0,0,width,u*.041f);
        for(int i=0;i<4;i++)
        {
            int side=game.Signal==0 ? (i^1):i;
            label.x=side==2 ? frame.x-gap-width : side==3 ? frame.xMax+gap :
                Mathf.Clamp(frame.center.x-width*.5f,0,Screen.width-width);
            label.y=side==0 ? frame.y-gap-label.height : side==1 ? frame.yMax+gap :
                frame.y-label.height*.5f;
            if(label.x<0 || label.xMax>Screen.width || label.y<.17f*u || label.yMax>.72f*u) continue;
            if(label.Overlaps(sight) || label.Overlaps(arrow) || label.Overlaps(MapArea)) continue;
            if(label.x<.50f*u && label.y<.205f*u) continue;
            if(label.xMax>Screen.width-.47f*u && label.yMax>.46f*u) continue;
            return label;
        }
        return default;
    }

    void DrawRivals(Camera cam,HoverShip ship,HoverShip locked,Rect reticle,Rect arrow,Rect lockLabel)
    {
        float unit=Unit;
        int count=0;
        foreach(var rival in game.racers)
        {
            var other=rival.ship;
            if(rival.finished || other==null || other==ship || other==locked || Track.Divided(ship.Branch,other.Branch) || other.Recovering) continue;
            float ahead=game.track.Wrap(other.Progress-ship.Progress);
            if(ahead<=0 || ahead>=540) continue;
            int index=count++;
            while(index>0 && aheadList[index-1].ahead>ahead)
            {
                aheadList[index]=aheadList[index-1]; index--;
            }
            aheadList[index]=(rival,ahead);
        }
        int shown=0;
        if(locked!=null)
        {
            var lockPt=cam.WorldToScreenPoint(locked.transform.position);
            marks[shown++]=new Rect(lockPt.x-unit*.16f,Screen.height-lockPt.y-unit*.14f,unit*.32f,unit*.27f);
        }
        Rect map=MapArea;
        var tint=GUI.color;
        for(int i=0;i<count && shown<MarkerLimit;i++)
        {
            var (rival,ahead)=aheadList[i];
            var other=rival.ship;
            var pt=cam.WorldToScreenPoint(other.transform.position);
            if(pt.z<9 || pt.x<.04f*Screen.width || pt.x>.96f*Screen.width) continue;
            float y=Screen.height-pt.y-unit*Mathf.Clamp(.017f+2.75f/pt.z,.03f,.109f);
            float size=Mathf.Max(15,unit*.041f);
            var group=new Rect(pt.x-size*.66f,y-size*1.48f,size*1.32f,size*1.55f);
            if(group.y<.165f*unit || y>.74f*unit || group.Overlaps(map) || group.Overlaps(reticle)) continue;
            if(group.Overlaps(arrow) || group.Overlaps(lockLabel)) continue;
            if(group.x<.50f*unit && group.y<.205f*unit) continue;
            if(group.xMax>Screen.width-.47f*unit && y>.46f*unit) continue;
            bool hidden=false;
            for(int j=0;j<shown;j++) if(marks[j].Overlaps(group)) { hidden=true; break; }
            if(hidden) continue;
            // 角の向こうや別の高さの同じ筒にいる相手は見せない。
            for(int j=1;j<5;j++)
            {
                float k=.2f*j,s=ship.Progress+k*ahead;
                var q=Vector3.Lerp(ship.transform.position,other.transform.position,k);
                game.track.Frame(s,out var p,out _,out var right,out var up);
                var offset=new Vector2(Vector3.Dot(q-p,right),Vector3.Dot(q-p,up));
                if(Track.BoundsRatio(offset,game.track.Bounds2D(s),game.track.BoundsPower(s))>1.04f)
                { hidden=true; break; }
            }
            if(hidden) continue;
            float alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(390,540,ahead));
            var badge=new Rect(pt.x-size*.53f,y-size*1.42f,size*1.06f,size*.91f);
            RankTag(rival,badge,alpha);
            Rect uv=new(.54f,.365f,.422f,-.25f);
            var marker=new Rect(pt.x-size*.48f,y-size*.55f,size*.96f,size*.55f);
            GUI.color=new Color(.015f,.025f,.084f,alpha);
            GUI.DrawTextureWithTexCoords(new Rect(marker.x-1,marker.y-1,size+2,marker.height+3),RaceArt.Signals,uv);
            var color=MarkerColor(rival);
            color.a=alpha;
            GUI.color=color;
            GUI.DrawTextureWithTexCoords(marker,RaceArt.Signals,uv);
            GUI.color=tint;
            marks[shown++]=group;
        }
    }

    void DrawRace()
    {
        var ship=game.ship;
        var gun=game.cannon;
        var me=game.player;
        var cam=Camera.main;
        float w=Screen.width,h=Screen.height,u=Unit;
        var left=TextAnchor.MiddleLeft;
        var right=TextAnchor.MiddleRight;
        var middle=TextAnchor.MiddleCenter;
        if (ship.Recovering) { DrawMap(ship); DrawRecovery(ship); return; }
        if(ship.SpotlightOn && !me.finished)
        {
            var gold=new Color(1,.63f,.13f,.66f);
            Fill(new Rect(0,0,w,.008f*u),gold);
            Fill(new Rect(0,0,.009f*u,h),gold);
            Fill(new Rect(w-.009f*u,0,.009f*u,h),gold);
        }
        if(ship.HitFlash>0 && ship.WeaponFlash<=0)
        {
            var c=new Color(1,.07f,.025f,.58f*ship.HitFlash);
            float b=u*.025f;
            Fill(new Rect(0,0,w,b),c); Fill(new Rect(0,h-b,w,b),c);
            Fill(new Rect(0,0,b,h),c); Fill(new Rect(w-b,0,b,h),c);
        }
        bool downBusy=game.lapFlash>1.35f || game.Signal>=0;
        if(cam!=null && !me.finished)
        {
            var sp=cam.WorldToScreenPoint(ship.transform.position+ship.MoveDir*150);
            var aim=new Vector2(sp.x,h-sp.y);
            Rect sight=new Rect(aim.x-u*.048f,aim.y-u*.047f,u*.096f,u*.094f);
            Rect arrow=default,lockLabel=default;
            if (game.Signal<0)
            {
                if(sp.z>0) Icon(7,aim,u*(.069f+.021f*gun.ShotFlash),1);
                arrow=DrawRoute(cam,ship,aim,w,h);
            }
            if(gun.HasLock && !gun.BeamActive && (game.Signal<0 || (game.Signal==0 && gun.weapon.Missile)))
            {
                var tp=cam.WorldToScreenPoint(gun.LockPos);
                if(tp.z>0)
                {
                    float size=Mathf.Clamp(u*8.7f/tp.z,u*.048f,u*.144f);
                    if (gun.weapon.Missile)
                    {
                        float latch=1-Mathf.SmoothStep(0,1,gun.LockAge/.16f);
                        size=Mathf.Max(size,u*.077f)+u*.048f*latch;
                    }
                    var rect=new Rect(tp.x-size*.5f,h-tp.y-size*.5f,size,size);
                    var pilot=PilotOf(gun.LockShip);
                    var col=pilot!=null?MarkerColor(pilot):Lemon;
                    if(gun.LockPoints>0 && game.track.MasterCourse)
                    {
                        var badgeRect=new Rect(tp.x-u*.067f,rect.yMax+u*.006f,u*.134f,u*.042f);
                        if(!badgeRect.Overlaps(MapArea) && !badgeRect.Overlaps(arrow))
                        {
                            Fill(badgeRect,Navy);
                            Label(badgeRect,gun.LockPoints+" PTS",.026f,middle,gun.LockPoints==600?Lemon:Frost);
                        }
                    }
                    float badge=pilot!=null?u*.046f:0;
                    if (gun.weapon.Missile)
                    {
                        col=pilot!=null?new Color(1,.34f,.21f):Lemon;
                        lockLabel=LockLabel(rect,Mathf.Max(u*.224f,72f)+badge,sight,arrow);
                        if (lockLabel.width>0)
                        {
                            var tag=lockLabel;
                            tag.xMin+=badge;
                            Fill(tag,new Color(.032f,.056f,.115f,.86f));
                            Fill(new Rect(tag.x,tag.y,u*.005f,tag.height),col);
                            int range=Mathf.RoundToInt(Vector3.Distance(ship.transform.position,gun.LockPos));
                            Label(tag,(pilot!=null?"LOCK  ":"MARK  ")+range+" m",.0245f,middle,Color.white,true);
                        }
                    }
                    else if(pilot!=null) lockLabel=LockLabel(rect,badge,sight,arrow);
                    if(pilot!=null && lockLabel.width>0)
                        RankTag(pilot,new Rect(lockLabel.x,lockLabel.y,badge,lockLabel.height),1);
                    float len=size*.27f;
                    for(int i=0;i<4;i++)
                    {
                        float x=i%2==0?rect.x:rect.xMax,y=i<2?rect.y:rect.yMax;
                        Fill(new Rect(x+(i%2==0?0:-len),y-1,len,2),col);
                        Fill(new Rect(x-1,y+(i<2?0:-len),2,len),col);
                    }
                }
            }
            if(game.Signal<0) DrawRivals(cam,ship,gun.LockShip,sight,arrow,lockLabel);
            if(sp.z>0) DrawConfirmation(gun,aim);
            var pointsRect=new Rect(aim.x-u*.14f,aim.y-u*.19f,u*.28f,u*.06f);
            if(me.smallPopupTime>0)
                Label(pointsRect,"+"+me.smallPopupPoints,.052f,middle,Lemon,true);
            if (gun.DownUntil>Time.time)
            {
                var tag=DownRect;
                downBusy|=tag.Overlaps(sight) || tag.Overlaps(arrow) || tag.Overlaps(lockLabel)
                    || (me.smallPopupTime>0 && tag.Overlaps(pointsRect));
            }
        }

        // レース情報は画面の上端に集約し、飛ぶ先と機体を空ける。
        float l=SidePad+.054f*u;
        float hudFit=Mathf.Min(1,w/(1.68f*u));
        float unit=u*hudFit;
        var line=new Rect(l,.019f*u,.284f*unit,.056f*u);
        var scoreBox=new Rect(l,.08f*u,line.width,line.height);
        Fill(line,Navy);
        Fill(scoreBox,Navy);
        Fill(new Rect(line.x,line.y,.006f*u,line.height),Frost);
        Fill(new Rect(scoreBox.x,scoreBox.y,.006f*u,scoreBox.height),Lemon);
        Label(line,game.Practice?"練習　1周":$"走行　{me.position}位",.036f*hudFit,middle,Frost,true,true,false);
        string standing=game.Practice?"的　"+me.targetsDestroyed+"個":
            game.Signal>0?"得点　―":$"得点　{game.ScorePlace}位";
        Label(scoreBox,standing,.036f*hudFit,middle,Lemon,true,true,false);
        float leftX=line.xMax+.016f*unit;
        float available=Mathf.Max(.23f*unit,w*.5f-.105f*u-leftX);
        string lap=game.Practice?"TIME":$"LAP {Mathf.Clamp(game.lap,1,game.LapCount)}/{game.LapCount}";
        if (game.phase==GameBootstrap.Phase.Race && !me.finished)
            lap+="  "+LapTime(game.CurrentLapTime);
        Label(new Rect(leftX,line.y,available,line.height),lap,.034f*hudFit,left,Color.white,true,true);
        string points=game.Practice?"GATES  "+ship.GatePasses:me.Score.ToString("N0")+" PTS";
        Label(new Rect(leftX,scoreBox.y,available,scoreBox.height),points,.038f*hudFit,left,Color.white,true,true);
        bool narrow=w<1.58f*h;
        DrawHull(ship,cam);
        DrawFeature(ship);
        if(game.lapFlash>0 && game.lastLap>0 && !me.finished)
        {
            string split=Mathf.Approximately(game.lastLap,game.bestLap)?"BEST LAP  ":"LAST LAP  ";
            Label(new Rect(l,.202f*u,u*.55f,.05f*u),split+LapTime(game.lastLap),.032f,left,Lemon,true);
        }
        DrawMap(ship);
        float r=MapRect.x-.021f*u;
        float speedFit=narrow?.736f:1f;
        Label(new Rect(r-.475f*u,.018f*u,(.475f-.096f*speedFit)*u,.093f*u),ship.KmH.ToString("0"),.084f*speedFit,right,Color.white,true,true);
        Label(new Rect(r-.108f*u,.056f*u,.108f*u,.047f*u),"km/h",.032f*speedFit,right,Frost,true);
        int distance=Mathf.Max(0,Mathf.CeilToInt((me.cp+1)*game.track.Length/GameBootstrap.CpPerLap-ship.Progress));
        string next = me.cp+1==game.CpTotal?"FINISH":"NEXT CP";
        if(!me.finished) Label(new Rect(r-.58f*u,.105f*u,.58f*u,.053f*u),next+"   "+distance+" m",.034f*speedFit,right,Color.white,true);
        if(ship.slip>.6f) Label(new Rect(r-.55f*u,.158f*u,.55f*u,.046f*u),"SLIPSTREAM",.032f*speedFit,right,Frost,true);
        if(ship.ApexQueued || ship.Drifting || Time.time<ship.DriftExitUntil)
            Label(new Rect(w*.33f,h*.642f,w*.34f,u*.058f),ship.ApexQueued?"ブレーキを離す":ship.Drifting?"DRIFT":"ドリフト加速",
                .041f,middle,Lemon,true,true);
        DrawSignal(ship,w,h,u);
        if(game.lapFlash>1.35f && !me.finished)
            Label(new Rect(0,h*.239f,w,h*.095f),game.lap==GameBootstrap.Laps?"FINAL LAP":"SECOND LAP",.068f,middle,Frost,true);
        if(me.popupTime>0)
            Label(new Rect(0,h*.155f,w,h*.08f),me.popup,.057f,middle,new Color(1,.95f,.6f,Mathf.Clamp01(me.popupTime*2)),true);
        if(me.finished) return;

        DrawDown(gun,downBusy);
        Color hot=new Color(1,.40f,.21f);
        bool touch=usedTouch || Input.touchSupported || stickId>=0;
        bool notice=ship.ReleaseBrake || (ship.RearGuard ? ship.Deflected : ship.Incoming);
        if (notice)
        {
            bool guard=ship.RearGuard;
            string cue=ship.ReleaseBrake ? "ブレーキを離す" : guard ? "ブロック成功" :
                ship.BoostOverheated ? "後方注意！ 冷却中" : (touch?"後方注意！ ブレーキ":"後方注意！ Shift");
            float center=touch?Mathf.Min(w*.5f,BrakeCenter.x-.31f*u):w*.5f-(gun.Overheated?.16f*u:0);
            var box=new Rect(center-.204f*u,h-.151f*u,.408f*u,.056f*u);
            Color ink=guard ? Frost : new Color(1,.83f,.39f);
            Fill(box,guard?new Color(.01f,.14f,.26f,.88f):new Color(.43f,.054f,.016f,.95f));
            Fill(new Rect(box.x,box.yMax-.005f*u,box.width*(guard?ship.Energy/ship.maxEnergy:1),.005f*u),ink);
            Label(box,cue,.033f,middle,ship.Deflected?Color.white:ink,true);
        }
        if(touch)
        {
            Vector2 p=stickId<0?new Vector2(SidePad+u*.19f,BottomPad+u*.193f):stickOrigin;
            Icon(3,new Vector2(p.x,h-p.y),u*.27f,stickId<0?.47f:.66f);
            var thumb=p+touchStick*StickRange;
            Icon(4,new Vector2(thumb.x,h-thumb.y),u*.106f,.85f);
            Pad(0,FireCenter,FireR,ShipInput.Fire || gun.ShotFlash>.35f,!gun.Overheated);
            Pad(1,BoostCenter,BoostR,ShipInput.Boost || ship.BoostButtonActive,ship.BoostReady);
            string boostLabel = ship.RocketActive || ship.RearGuard || ship.BoostReady ? "BOOST" :
                ship.BoostOverheated ? "冷却中" : "CHARGE  " + ChargeTime(ship);
            Label(BoostLabelRect,boostLabel,.03f,middle,ship.BoostOverheated ? hot :
                !ship.BoostReady || ship.BoostButtonActive ? Lemon : Color.white,true);
            Pad(2,BrakeCenter,BrakeR,ShipInput.Brake,true);
            Label(BrakeLabelRect,"BRAKE",.029f,middle,ship.RearGuard ? Frost : ship.Incoming ? Lemon : Color.white,true);
        }
        else if(!notice && ship.BoostOverheated)
            Label(new Rect(w*.5f-u*.36f,h-u*.15f,u*.376f,u*.056f),"ブースト冷却中",.032f,middle,hot,true);
        else if(!notice && game.countdown>-6f)
            Label(new Rect(0,h*.815f,w,u*.066f),"WASD  FLY       J  FIRE       SPACE  BOOST       SHIFT  BRAKE",.034f,middle,Color.white,true);

        if(gun.Overheated)
        {
            // 親指で隠れない位置で、発射不能の理由と再開までの時間を知らせる。
            float x=touch ? FireCenter.x : w*.5f+.17f*u;
            var status=new Rect(x-u*.113f,h-BottomPad-u*(touch?.092f:.15f),u*.226f,u*.053f);
            Fill(status,new Color(.195f,.031f,.025f,.95f));
            float seconds=Mathf.Ceil(gun.RecoverySeconds*10)*.1f;
            Color amber=new(1,.88f,.62f);
            Label(new Rect(status.x,status.y,status.width*.54f,status.height),"冷却中",.03f,middle,amber,true);
            Label(new Rect(status.x+status.width*.52f,status.y,status.width*.45f,status.height),
                seconds.ToString("0.0")+"s",.032f,middle,amber);
        }
        // 横幅の狭いタブレットでも BRAKE の文字とゲージが重ならない位置に寄せる。
        float gaugeCenter = touch ? Mathf.Min(w*.5f, BrakeLabelRect.xMin-u*.325f) : w*.5f;
        Meter(gaugeCenter-u*.314f,ship.Energy/ship.maxEnergy,ship.BoostReady||ship.RearGuard?"ENERGY":ChargeTime(ship),
            ship.BoostOverheated ? hot : !ship.BoostReady || ship.Boosting ? Lemon : Frost);
        Meter(gaugeCenter+u*.012f,gun.GunEnergy/MainCannon.MaxGunEnergy,gun.Overheated?"HOT":"GUN",gun.Overheated?new Color(1,.37f,.19f):Lemon);
    }
    static string ChargeTime(HoverShip ship) => (Mathf.Ceil(ship.BoostRecoverySeconds*10)*.1f).ToString("0.0")+"s";

    void Meter(float x,float ratio,string name,Color tint)
    {
        float u=Unit,y=Screen.height-BottomPad-u*.082f;
        Rect bar=new Rect(x,y,u*.302f,u*.051f);
        Fill(bar,Navy);
        Label(new Rect(x+u*.011f,y,u*.107f,bar.height),name,.024f,TextAnchor.MiddleLeft,tint,false,true);
        bar=new Rect(x+u*.129f,y+.018f*u,u*.160f,u*.015f);
        Fill(bar,new Color(1,1,1,.21f));
        bar.width*=Mathf.Clamp01(ratio);
        Fill(bar,tint);
    }
    void Pad(int i,Vector2 center,float rad,bool pressed,bool enabled)
    {
        Icon(i,new Vector2(center.x,Screen.height-center.y),rad*(pressed?1.98f:2.2f),enabled?(pressed?1f:.75f):.36f);
    }
}
