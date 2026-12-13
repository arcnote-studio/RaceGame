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
public class RaceHUD : MonoBehaviour
{
    public GameBootstrap game;

    int stickId = -1;
    Vector2 stickOrigin;
    Vector2 touchStick, keyStick;
    bool touchBoost, touchBrake, touchFire, firePressed;
    bool usedTouch;
    Texture2D white;
    GUIStyle style;
    float fps = 60f;
    bool debugInfo;

    float Unit => Mathf.Min(Screen.width, Screen.height);
    Vector2 FireCenter => new Vector2(Screen.width - Unit * 0.165f, Unit * 0.201f);
    float FireR => Unit * 0.104f;
    Vector2 BoostCenter => new Vector2(Screen.width - Unit * 0.297f, Unit * 0.36f);
    float BoostR => Unit * 0.082f;
    Rect BoostLabelRect => new Rect(BoostCenter.x-Unit*.14f, Screen.height-BoostCenter.y-Unit*.137f, Unit*.28f, Unit*.045f);
    Vector2 BrakeCenter => new Vector2(Screen.width - Unit * 0.38f, Unit * 0.159f);
    float BrakeR => Unit * 0.082f;
    Rect BrakeLabelRect => new Rect(BrakeCenter.x-Unit*.084f,Screen.height-Unit*.072f,Unit*.168f,Unit*.046f);
    float StickRange => Unit * 0.15f;
    const float StickDead = 0.15f;

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RG_InitTouch();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RG_GetTouches(float[] buf, int max);
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RG_TakeEnter();
#endif
    const int MaxTouches = 10;
    const int TouchStride = 6; // TouchInput.jslib と共通
    readonly float[] touchBuf = new float[MaxTouches * TouchStride];

    void Awake()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        RG_InitTouch();
#endif
        Input.simulateMouseWithTouches = false;
        white = Texture2D.whiteTexture;
        debugInfo = Application.absoluteURL.Contains("debug");

    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        fps = Mathf.Lerp(fps, 1f / Mathf.Max(dt, 0.001f), 0.05f);

        touchBoost = touchBrake = touchFire = firePressed = false;
        ShipInput.BoostPressed = Input.GetKeyDown(KeyCode.Space);
        ShipInput.LeftBoostButton = false;
        bool stickSeen = false;
        menuHeld = false;

#if UNITY_WEBGL && !UNITY_EDITOR
        // ブラウザから直接読んだタッチ（複数の指を確実に扱うため）
        int n = RG_GetTouches(touchBuf, MaxTouches);
        for (int i = 0; i < n; i++)
        {
            int j = i * TouchStride;
            int id = (int)touchBuf[j], state = (int)touchBuf[j + 5];
            if (id < 1000000) usedTouch = true;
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
                HandlePointer(999, Input.mousePosition, Input.GetMouseButtonDown(0), false, ref stickSeen);
            if (Input.GetMouseButtonUp(0))
                HandlePointer(999, Input.mousePosition, false, true, ref stickSeen);
        }
#endif
        if (!menuHeld) menuPointer = -1; // キャンセル、フォーカス喪失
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
        ShipInput.FirePressed = firePressed || Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.K);
        ShipInput.Fire = touchFire || Input.GetKey(KeyCode.J) || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.K);

        if (Input.GetKeyDown(KeyCode.R)) game.Restart();
        HandleMenus();
        menuTaps.Clear();
    }

    // ---------------- 機体選択・リザルトの画面の操作 ----------------

    Rect CardRect(int i)
    {
        float W = Screen.width, H = Screen.height;
        return new Rect(W*(.526f+.225f*(i%2)),H*(.184f+(i/2)*.15f),W*.21f,H*.128f);
    }
    // 余白は最寄りのカードに含める。最下段とスタートの間には離隔を残す。
    Rect CardHitRect(int i)
    {
        Rect r = CardRect(i);
        r.size = new Vector2(Screen.width * .225f, Screen.height * .15f);
        r.position -= new Vector2(Screen.width * .0075f, Screen.height * .011f);
        return r;
    }
    Rect PreviewRect => new Rect(0, Screen.height * .2f, Screen.width * .487f, Screen.height * .59f);
    Rect StartRect => new Rect(Screen.width*.526f,Screen.height*.812f,Screen.width*.435f,Screen.height*.122f);
    Rect ResultsRect => new Rect(Screen.width*.732f,Screen.height*.84f,Screen.width*.223f,Screen.height*.11f);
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
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) game.SelectShip((game.selected + 2) % n);
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) game.SelectShip((game.selected + n - 2) % n);
            if (enter || Input.GetKeyDown(KeyCode.Space)) { game.StartRace(); return; }
            foreach (var tap in menuTaps)
            {
                if (tap.Inside(StartRect)) { game.StartRace(); return; }
                if (tap.Inside(PreviewRect)) { game.SelectShip(game.selected + 1); continue; }
                for (int i = 0; i < n; i++)
                {
                    if (!tap.Inside(CardHitRect(i))) continue;
                    if (i != game.selected) game.SelectShip(i);
                    break;
                }
            }
        }
        else if (game.phase == GameBootstrap.Phase.Finish)
        {
            if (enter) game.ShowResults();
            foreach (var tap in menuTaps)
                if (tap.Inside(ResultsRect)) { game.ShowResults(); return; }
        }
        else if (game.phase == GameBootstrap.Phase.Results)
        {
            foreach (var tap in menuTaps)
                if (tap.Inside(RetryRect)) { game.Restart(); return; }
        }
    }

    // メニューは同じ領域で押して離した場合にだけ確定。走行中のボタンは押した瞬間に反応。
    struct MenuTap
    {
        public Vector2 down, up;
        public bool Inside(Rect r) => r.Contains(down) && r.Contains(up);
    }
    readonly System.Collections.Generic.List<MenuTap> menuTaps = new System.Collections.Generic.List<MenuTap>();
    int menuPointer = -1;
    bool menuHeld;
    Vector2 menuOrigin;

    void HandlePointer(int id, Vector2 p, bool began, bool ended, ref bool stickSeen)
    {
        if (game.phase == GameBootstrap.Phase.Select || game.phase == GameBootstrap.Phase.Finish ||
            game.phase == GameBootstrap.Phase.Results)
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
                menuTaps.Add(new MenuTap { down = menuOrigin, up = at });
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
        if (!holding && p.x < Screen.width * .5f) return;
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
    static readonly Color Frost = new Color(.68f,.964f,1f);
    static readonly Color Lemon = new Color(1,.91f,.32f);
    static readonly Color Navy = new Color(.012f,.056f,.139f,.82f);
    static readonly Color Tint = new Color(.015f,.104f,.206f,.8f);
    static readonly string[] Stats = {"SPEED","ACCEL","TURN","ARMOR"};

    void Icon(int index,Vector2 at,float width,float alpha=1,float angle=0)
    {
        Rect uv=cells[index];
        var texture = index == 2 ? RaceArt.ReverseThrust :
            index == 1 || index == 6 ? RaceArt.Signals : RaceArt.Icons;
        var old=GUI.color;
        var before=GUI.matrix;
        if(angle!=0) GUIUtility.RotateAroundPivot(angle,at);
        var dest=new Rect(at.x-width*.5f,at.y-width*.5f,width,width);
        var source=new Rect(uv.x/1254f,1-uv.yMax/1254f,uv.width/1254f,uv.height/1254f);
        if(index==7)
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
        GUI.color=c; GUI.DrawTexture(r,white); GUI.color=old;
    }

    void Label(Rect r,string message,float size,TextAnchor align,Color color,bool italic=false)
    {
        if(style==null) style=new GUIStyle(GUI.skin.label) { padding=new RectOffset(),wordWrap=false,clipping=TextClipping.Overflow };
        style.fontSize=Mathf.Max(8,Mathf.RoundToInt(Unit*size));
        style.alignment=align;
        style.fontStyle=italic ? FontStyle.BoldAndItalic : FontStyle.Bold;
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
        if(game.phase==GameBootstrap.Phase.Select) DrawSelect();
        else if(game.phase==GameBootstrap.Phase.Finish) DrawFinish();
        else if(game.phase==GameBootstrap.Phase.Results) DrawResults();
        else DrawRace();
        if(Screen.height>Screen.width)
        {
            var r=new Rect(0,Screen.height*.42f,Screen.width,Screen.height*.12f);
            Fill(r,Navy);
            Label(r,"Rotate your phone to landscape",.05f,TextAnchor.MiddleCenter,Color.white);
        }
    }

    void DrawSelect()
    {
        float w=Screen.width,h=Screen.height;
        float fit=Mathf.Min(1,w/(h*1.72f));
        var selected=ShipSpec.All[game.selected];
        var left=TextAnchor.MiddleLeft;
        Fill(new Rect(w*.487f,0,w*.513f,h),Navy);
        Label(new Rect(.526f*w,h*.05f,.4f*w,.086f*h),"SELECT YOUR SHIP",.057f*fit,left,Color.white,true);
        Label(new Rect(.88f*w,h*.05f,.08f*w,.086f*h),(game.selected+1).ToString("00")+" / 08",.031f*fit,TextAnchor.MiddleRight,Frost);
        for(int i=0;i<ShipSpec.All.Length;i++)
        {
            var s=ShipSpec.All[i];
            var r=CardRect(i);
            bool sel=i==game.selected;
            Fill(r,sel?new Color(.045f,.435f,.636f,.98f):Tint);
            Fill(new Rect(r.x,r.y,r.width*.034f,r.height),s.color);
            if(sel) Fill(new Rect(r.x,r.yMax-3,r.width,3),Frost);
            Label(new Rect(r.x+r.width*.105f,r.y+r.height*.07f,r.width*.91f,r.height*.47f),s.name,.042f*fit,left,Color.white,true);
            Label(new Rect(r.x+r.width*.105f,r.y+r.height*.53f,r.width*.83f,r.height*.34f),s.Weapon.name,.027f,left,Frost);
        }
        var start=StartRect;
        bool starting = menuHeld && start.Contains(menuOrigin);
        Fill(start,starting ? new Color(.035f,.38f,.57f) : new Color(.002f,.66f,.85f));
        Label(start,"START  RACE",.053f*fit,TextAnchor.MiddleCenter,Color.white,true);
        Label(new Rect(w*.039f,h*.038f,w*.42f,h*.108f),selected.name,.086f*fit,left,Color.white,true);
        Label(new Rect(w*.044f,h*.14f,w*.41f,h*.056f),selected.line+"    /    "+selected.Weapon.name,.033f*fit,left,Frost,true);

        Label(new Rect(0,h*.72f,w*.487f,h*.06f),"TAP SHIP TO SWITCH",.027f*fit,TextAnchor.MiddleCenter,Color.white,true);

        // 現在選択している一機だけの性能を大きく表示
        Fill(new Rect(w*.031f,h*.792f,w*.428f,h*.164f),Navy);
        for(int i=0;i<4;i++)
        {
            float x=w*(.046f+(i%2)*.207f),y=h*(.815f+(i/2)*.065f);
            int value=i==0?selected.speed:i==1?selected.accel:i==2?selected.handling:selected.armor;
            Label(new Rect(x,y,w*.08f,h*.05f),Stats[i],.026f*fit,left,Color.white);
            var b=new Rect(x+w*.073f,y+h*.019f,w*.107f,h*.012f);
            Fill(b,new Color(.54f,.75f,.94f,.35f));
            b.width*=Mathf.Clamp01((value-70f)/55f);
            Fill(b,value>=100?Frost:Lemon);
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
        if (signal>=0)
        {
            float age = signal==0 ? -game.countdown : signal-game.countdown;
            float pop=1-Mathf.SmoothStep(0,1,age*6);
            Label(new Rect(0,h*.216f,w,.19f*u),signal==0?"GO!":signal.ToString(),
                (.146f+.025f*pop),center,signal==0?green:Color.white,true);
            // 3灯を順に点灯。発進フレームで一斉にグリーンにする。
            for(int i=0;i<3;i++)
            {
                var slot=new Rect(mid+(i-1)*.114f*u-.052f*u,.408f*h,.104f*u,.024f*u);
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
            float t=ship.RocketRemaining/HoverShip.RocketDuration;
            Label(new Rect(0,h*.175f,w,.056f*u),"ROCKET START",.05f,center,Lemon,true);
            var bar=new Rect(mid-u*.17f,.233f*h,.34f*u,.009f*u);
            Fill(bar,Navy);
            bar.width*=t;
            Fill(bar,Frost);
        }
        else if(signal>0)
            Label(new Rect(0,h*.445f,w,.062f*u),usedTouch||Input.touchSupported?"TAP BOOST ON GO":"PRESS SPACE ON GO",
                .038f,center,Color.white,true);
    }

    void DrawFinish()
    {
        float w=Screen.width, h=Screen.height, u=Unit;
        var center=TextAnchor.MiddleCenter;
        var me=game.player;
        float pop=1-Mathf.SmoothStep(0,1,game.FinishElapsed*4f);
        Label(new Rect(0,h*.048f,w,h*.144f),"FINISH",.113f+.027f*pop,center,Color.white,true);
        string place=GameBootstrap.Ordinal(me.finishPos);
        Label(new Rect(0,h*.182f,w,h*.09f),place+"    +"+me.finishBonus.ToString("N0")+" PTS",.054f,center,Lemon,true);
        Label(new Rect(.045f*w,h*.842f,.45f*w,.1f*h),game.ship.spec.name+"    "+LapTime(game.raceTime),.044f,
            TextAnchor.MiddleLeft,Color.white,true);
        if (game.FinishElapsed<1f) return;
        var skip=ResultsRect;
        Fill(skip,Navy);
        Label(skip,"RESULTS",.04f,center,Frost,true);
        skip.y=skip.yMax-.006f*u;
        skip.height=.006f*u;
        skip.width*=Mathf.Clamp01((GameBootstrap.FlybyDuration-game.FinishElapsed)/(GameBootstrap.FlybyDuration-1));
        Fill(skip,Frost);
    }

    // ---------------- リザルト ----------------

    static readonly float[] Columns={0f,.096f,.332f,.48f,.60f,.735f,.862f,1f};
    static readonly string[] Headings={"RANK","SHIP","FINISH","CP","TARGET","BONUS","TOTAL"};

    void DrawResults()
    {
        float w=Screen.width,h=Screen.height,u=Unit;
        var left=TextAnchor.MiddleLeft;
        var right=TextAnchor.MiddleRight;
        var mid=TextAnchor.MiddleCenter;
        Fill(new Rect(0,0,w,h),new Color(.009f,.035f,.091f,.84f));
        var rank=game.ScoreRanking();
        int mine=rank.IndexOf(game.player)+1;
        bool final=game.StandingsFinal;
        float x=.06f*w,tw=.88f*w;
        Label(new Rect(x,.017f*h,tw*.5f,.105f*h),final?"RESULTS":"LIVE RESULTS",.067f,left,Color.white,true);
        Label(new Rect(w*.43f,.023f*h,.51f*w,.096f*h),
            GameBootstrap.Ordinal(mine)+"    "+game.player.Score.ToString("N0")+" PTS",.06f,right,Lemon,true);

        float rh=.073f*h;
        for(int row=-1;row<rank.Count;row++)
        {
            float y=.132f*h+(row+1)*rh;
            var r=row<0?null:rank[row];
            bool mineRow=r!=null && r.isPlayer;
            var rowRect=new Rect(x-.01f*w,y,tw+.02f*w,rh-.004f*h);
            Fill(rowRect,row<0?Tint:mineRow?new Color(.02f,.55f,.79f,.87f):new Color(.02f,.13f,.225f,.55f));
            Color ink=mineRow?Color.white:new Color(.82f,.91f,1);
            if(r!=null)
                Fill(new Rect(rowRect.x,y,.006f*w,rowRect.height),r.ship.spec.color);
            string[] cells=row<0?Headings:new[]{
                GameBootstrap.Ordinal(row+1),
                (mineRow?"YOU   ":"")+r.ship.spec.name,
                r.finished?GameBootstrap.Ordinal(r.finishPos):"--",
                r.cpScore.ToString("N0"),r.targetScore.ToString("N0"),
                r.finished?r.finishBonus.ToString("N0"):"--",r.Score.ToString("N0")
            };
            for(int c=0;c<cells.Length;c++)
            {
                float size=row<0?.027f:c==6?.041f:.034f;
                if(c==1 && mineRow)size*=Mathf.Min(1,w/(h*1.56f));
                var cell=new Rect(x+tw*Columns[c],y,tw*(Columns[c+1]-Columns[c])-.01f*w,rh);
                Label(cell,cells[c],size,c<2?left:c==2?mid:right,row<0?Frost:c==6?Lemon:ink,c==6&&row>=0);
            }
        }
        var retry=RetryRect;
        Fill(retry,new Color(.01f,.78f,.9f));
        Label(retry,"RETRY",.054f,mid,Color.white,true);
        Label(new Rect(x,.817f*h,.3f*w,.05f*h),"RACE TIME",.027f,left,Frost);
        Label(new Rect(x,.857f*h,.3f*w,.082f*h),LapTime(game.raceTime),.051f,left,Color.white,true);
        if (game.bestLap>0)
        {
            Label(new Rect(w*.64f,.817f*h,.30f*w,.05f*h),"BEST LAP",.027f,right,Frost);
            Label(new Rect(w*.64f,.857f*h,.30f*w,.082f*h),LapTime(game.bestLap),.051f,right,Color.white,true);
        }
    }

    static string LapTime(float time)
    {
        int ticks=Mathf.RoundToInt(time*100);
        return string.Format("{0}:{1:00}.{2:00}",ticks/6000,(ticks/100)%60,ticks%100);
    }

    // 白い照準は機首、水色の矢印は少し先のコース。自動操舵はしない。
    void DrawRoute(Camera cam,HoverShip ship,Vector2 aim,float w,float h)
    {
        var t=game.track;
        float s=ship.Progress;
        // 入口で視点が回るにつれ、誘導先も開口部から内壁の進行方向へ移す。
        float attach=t.RideWeight(s);
        float look=Mathf.Lerp(t.GuideDistance(s,ship.Speed),120f,attach);
        Vector2 offset=t.InTube(s+look,1f) ? new Vector2(ship.X,ship.Y)*(.77f*attach) : Vector2.zero;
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
        Icon(6,pt,edge?h*.087f:straight?h*.047f:h*.061f,straight?.87f:1,angle);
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
        if(ship.HitFlash>0)
        {
            var c=new Color(1,.07f,.025f,.58f*ship.HitFlash);
            float b=u*.025f;
            Fill(new Rect(0,0,w,b),c); Fill(new Rect(0,h-b,w,b),c);
            Fill(new Rect(0,0,b,h),c); Fill(new Rect(w-b,0,b,h),c);
        }
        if(cam!=null && !me.finished && game.Signal<0)
        {
            var sp=cam.WorldToScreenPoint(ship.transform.position+ship.MoveDir*150);
            var aim=new Vector2(sp.x,h-sp.y);
            if(sp.z>0) Icon(7,aim,u*(.069f+.021f*gun.ShotFlash),1);
            DrawRoute(cam,ship,aim,w,h);
            if(gun.HasLock)
            {
                var tp=cam.WorldToScreenPoint(gun.LockPos);
                if(tp.z>0)
                {
                    float size=Mathf.Clamp(u*8.7f/tp.z,u*.048f,u*.144f);
                    var rect=new Rect(tp.x-size*.5f,h-tp.y-size*.5f,size,size);
                    var col=gun.LockShip!=null?new Color(1,.25f,.17f,.95f):Lemon;
                    float len=size*.27f;
                    for(int i=0;i<4;i++)
                    {
                        float x=i%2==0?rect.x:rect.xMax,y=i<2?rect.y:rect.yMax;
                        Fill(new Rect(x+(i%2==0?0:-len),y-1,len,2),col);
                        Fill(new Rect(x-1,y+(i<2?0:-len),2,len),col);
                    }
                }
            }
            if(me.smallPopupTime>0)
                Label(new Rect(aim.x-u*.14f,aim.y-u*.19f,u*.28f,u*.06f),"+"+me.smallPopupPoints,.052f,middle,Lemon,true);
        }

        // レース情報は画面の上端に集約し、飛ぶ先と機体を空ける。
        float l=.058f*u;
        Label(new Rect(l,.018f*u,u*.15f,.115f*u),me.position.ToString(),.107f,left,Lemon,true);
        Label(new Rect(l+.071f*u,.062f*u,.106f*u,.07f*u),"/ "+game.racers.Count,.049f,left,Color.white,true);
        string lap="LAP  "+Mathf.Clamp(game.lap,1,GameBootstrap.Laps)+" / "+GameBootstrap.Laps;
        if(game.phase==GameBootstrap.Phase.Race && !me.finished)
            lap+="   "+LapTime(game.CurrentLapTime);
        Label(new Rect(l+.195f*u,.029f*u,.57f*u,.052f*u),lap,.035f,left,Frost,true);
        string points=me.Score.ToString("N0")+" PTS";
        if(me.Score>0) points+="  ("+GameBootstrap.Ordinal(game.ScoreRanking().IndexOf(me)+1)+")";
        Label(new Rect(l+.184f*u,.077f*u,.57f*u,.056f*u),points,.04f,left,Color.white,true);
        if(game.lapFlash>0 && game.lastLap>0 && !me.finished)
        {
            string split=Mathf.Approximately(game.lastLap,game.bestLap)?"BEST LAP  ":"LAST LAP  ";
            Label(new Rect(l,.14f*u,u*.55f,.05f*u),split+LapTime(game.lastLap),.032f,left,Lemon,true);
        }
        float r=w-.058f*u;
        Label(new Rect(r-.475f*u,.018f*u,.379f*u,.093f*u),ship.KmH.ToString("0"),.084f,right,Color.white,true);
        Label(new Rect(r-.108f*u,.056f*u,.108f*u,.047f*u),"km/h",.032f,right,Frost,true);
        int distance=Mathf.Max(0,Mathf.CeilToInt((me.cp+1)*game.track.Length/GameBootstrap.CpPerLap-ship.Progress));
        string next = me.cp+1==game.CpTotal?"FINISH":"NEXT CP";
        if(!me.finished) Label(new Rect(r-.58f*u,.105f*u,.58f*u,.053f*u),next+"   "+distance+" m",.034f,right,Color.white,true);
        if(ship.slip>.6f) Label(new Rect(r-.55f*u,.158f*u,.55f*u,.046f*u),"SLIPSTREAM",.032f,right,Frost,true);
        if(ship.Drifting) Label(new Rect(w*.33f,h*.67f,w*.34f,u*.067f),"DRIFT",.053f,middle,Lemon,true);
        if(debugInfo)
            Label(new Rect(w*.15f,h*.25f,w*.7f,u*.06f),string.Format("FPS {0:0}  {1:0}m  X {2:0}  Y {3:0}  ROLL {4:0}  WALL {5}",fps,ship.Progress,ship.X,ship.Y,ship.ControlRoll*Mathf.Rad2Deg,ship.OnWall),.033f,middle,Color.white,true);
        DrawSignal(ship,w,h,u);
        if(game.lapFlash>1.35f && !me.finished)
            Label(new Rect(0,h*.239f,w,h*.095f),game.lap==GameBootstrap.Laps?"FINAL LAP":"SECOND LAP",.068f,middle,Frost,true);
        if(me.popupTime>0)
            Label(new Rect(0,h*.155f,w,h*.08f),me.popup,.057f,middle,new Color(1,.95f,.6f,Mathf.Clamp01(me.popupTime*2)),true);
        if(me.finished) return;

        bool touch=usedTouch || Input.touchSupported || stickId>=0;
        if(touch)
        {
            Vector2 p=stickId<0?new Vector2(u*.19f,u*.193f):stickOrigin;
            Icon(3,new Vector2(p.x,h-p.y),u*.27f,stickId<0?.47f:.66f);
            var thumb=p+touchStick*StickRange;
            Icon(4,new Vector2(thumb.x,h-thumb.y),u*.106f,.85f);
            Pad(0,FireCenter,FireR,ShipInput.Fire || gun.ShotFlash>.35f,!gun.Overheated);
            Pad(1,BoostCenter,BoostR,ship.Boosting || ShipInput.Boost,ship.BoostReady);
            string boostLabel = ship.RocketActive ? "SHIELD" : !ship.BoostReady ? "CHARGE  " + ChargeTime(ship) : "BOOST";
            Label(BoostLabelRect,boostLabel,.03f,middle,!ship.BoostReady || ship.Boosting ? Lemon : Color.white,true);
            Pad(2,BrakeCenter,BrakeR,ShipInput.Brake,true);
            Label(BrakeLabelRect,"BRAKE",.029f,middle,ShipInput.Brake ? Lemon : Color.white,true);
        }
        else if(game.countdown>-6f)
            Label(new Rect(0,h*.815f,w,u*.066f),"WASD  FLY       J  FIRE       SPACE  BOOST       SHIFT  BRAKE",.034f,middle,Color.white,true);

        if(gun.Overheated)
        {
            // 親指で隠れない位置で、発射不能の理由と再開までの時間を知らせる。
            float x=touch ? FireCenter.x : w*.5f+.17f*u;
            var status=new Rect(x-u*.113f,h-u*(touch?.092f:.15f),u*.226f,u*.053f);
            Fill(status,new Color(.195f,.031f,.025f,.95f));
            float seconds=Mathf.Ceil(gun.RecoverySeconds*10)*.1f;
            Label(status,"COOL  "+seconds.ToString("0.0")+"s",.031f,middle,new Color(1,.88f,.62f));
        }
        // 横幅の狭いタブレットでも BRAKE の文字とゲージが重ならない位置に寄せる。
        float gaugeCenter = touch ? Mathf.Min(w*.5f, BrakeLabelRect.xMin-u*.325f) : w*.5f;
        Meter(gaugeCenter-u*.314f,ship.Energy/ship.maxEnergy,ship.BoostReady?"BOOST":ChargeTime(ship),
            !ship.BoostReady || ship.Boosting ? Lemon : Frost);
        Meter(gaugeCenter+u*.012f,gun.GunEnergy/MainCannon.MaxGunEnergy,gun.Overheated?"HOT":"GUN",gun.Overheated?new Color(1,.37f,.19f):Lemon);
    }
    static string ChargeTime(HoverShip ship) => (Mathf.Ceil(ship.BoostRecoverySeconds*10)*.1f).ToString("0.0")+"s";

    void Meter(float x,float ratio,string name,Color tint)
    {
        float u=Unit,y=Screen.height-u*.082f;
        Rect bar=new Rect(x,y,u*.302f,u*.051f);
        Fill(bar,Navy);
        Label(new Rect(x+u*.011f,y,u*.116f,bar.height),name,.024f,TextAnchor.MiddleLeft,tint);
        bar=new Rect(x+u*.116f,y+.018f*u,u*.173f,u*.015f);
        Fill(bar,new Color(1,1,1,.21f));
        bar.width*=Mathf.Clamp01(ratio);
        Fill(bar,tint);
    }
    void Pad(int i,Vector2 center,float rad,bool pressed,bool enabled)
    {
        Icon(i,new Vector2(center.x,Screen.height-center.y),rad*(pressed?1.98f:2.2f),enabled?(pressed?1f:.75f):.36f);
    }
}
