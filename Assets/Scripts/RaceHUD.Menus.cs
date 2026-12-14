using System.Collections.Generic;
using UnityEngine;
using Mode = RacePlan.Mode;

// メニューも飛行中と同じタッチ経路を使う。1回の押下で進めるのは1画面だけ。
public partial class RaceHUD
{
    enum Page { Home, Title, Difficulty, Single, Sets, Custom, Hangar, Options, Guide }
    Page page, setup, returnPage;
    const string DifficultyKey = "race.difficulty";
    RaceDifficulty difficulty;
    string LevelName => CpuSettings.Levels[(int)difficulty].name;
    int cursor, course, set;
    bool details, confirmExit;
    readonly List<int> order = new List<int>(RacePlan.MaxRounds);
    static readonly Color[] RouteColor = { new(.32f,.95f,1), new(1,.64f,.27f), new(.77f,.65f,1), new(1,.46f,.71f), new(.32f,1,.73f), new(1,.72f,.27f), new(.31f,.87f,1), new(.88f,.63f,1), new(.23f,1,.82f), new(.5f,.85f,1), new(1,.49f,.23f), new(.74f,.71f,1), new(1,.63f,.41f),
        new(1,.79f,.37f),new(.25f,1,.78f),new(.78f,1,.49f),new(1,.39f,.65f),
        new(.26f,.8f,1),new(.62f,.93f,1),new(1,.67f,.34f),new(.7f,.96f,.96f),
        new(.66f,.55f,1),new(1,.37f,.14f),new(.84f,.62f,1) };
    static readonly int[][] Flights = {
        new[]{0,1,8,11,13,14}, new[]{2,6,4,3,15,16},
        new[]{7,9,17,18,19,20}, new[]{5,10,12,21,22,23}
    };
    static readonly string[] Classes={"CRUISE","SLALOM","TECHNICAL","EXTREME"};
    int flight;
    int[] CoursesInClass => Flights[flight];
    Rect ClassTab(int i) => Box(.524f+.111f*i,.157f,.104f,.093f);
    void SelectClass(int i)
    {
        flight=(i+Flights.Length)%Flights.Length;
        cursor=0;
        game.Sound.Click();
    }
    static readonly Color Panel = new(.016f,.071f,.153f,.94f), Highlight = new(.027f,.435f,.612f,.99f);
    static readonly string[] Modes = { "SINGLE RACE", "GRAND PRIX", "CUSTOM CUP" };
    static readonly string[] Summaries = { "Pick a course and beat your record", "Compete over 2 or 3 races", "Choose 2 to 5 races in any order" };
    bool TallMenu => Screen.height>Screen.width && (page==Page.Options || page==Page.Guide);
    float Fit => TallMenu ? .84f : Mathf.Min(1, Screen.width / (Screen.height * 1.68f));
    static Rect Box(float x,float y,float w,float h) => new(Screen.width*x,Screen.height*y,Screen.width*w,Screen.height*h);
    Rect BackRect => Box(.836f,.042f,.125f,.101f);
    Rect DetailsRect => Box(.306f,.696f,.15f,.093f);
    Rect PauseRect => new(Screen.width*.5f-Unit*.089f,Unit*.024f,Unit*.178f,Unit*.088f);
    Rect ModeRect(int i) => Box(.524f,.185f+i*.201f,.437f,.172f);
    Rect DifficultyRect(int i) => Box(.524f,.17f+i*.20f,.437f,.174f);
    Rect CourseRect(int i)
    {
        float step=page==Page.Custom?.179f:.237f;
        return Box(.524f+.222f*(i%2),.265f+i/2*step,.215f,step-.013f);
    }
    Rect SetRect(int i) => Box(.524f,.19f+i*.314f,.437f,.284f);
    Rect ExtraRect(int i) => Box(.524f+.227f*i,.816f,.210f,.12f);
    Rect OrderRect(int i) => Box(.044f,.225f+.132f*i,.403f,.115f);
    Rect UpRect(int i) => Box(.295f,.225f+.132f*i,.068f,.115f);
    Rect DeleteRect(int i) => Box(.371f,.225f+.132f*i,.076f,.115f);
    Rect VolumeRect(int row,int k) => TallMenu
        ? Box(.334f+.128f*k,.225f+.123f*row,.116f,.102f)
        : Box(.42f+.097f*k,.232f+.146f*row,.088f,.111f);
    Rect PauseItem(int i) => Box(.328f,.33f+.142f*i,.344f,.118f);
    Rect HomeRect => Box(.488f,.827f,.157f,.123f);
    Rect ContinueRect => Box(.66f,.827f,.29f,.123f);
    bool Hit(Rect r) => menuTaps.Count > 0 && menuTaps[0].Inside(r);

    void Open(Page target)
    {
        if (target == Page.Options || target == Page.Guide) returnPage = page;
        if (page == Page.Options) game.Sound.StopSample();
        if (target == Page.Title) LoadTitle();
        if (page == Page.Title && target == Page.Difficulty) ReleaseTitle();
        controlsTab = false;
        page = target;
        cursor = target == Page.Difficulty ? (int)difficulty : 0;
        details = false;
        menuPointer = -1;
        game.Sound.Click(target == Page.Hangar);
    }

    void Choose(int i)
    {
        if (page == Page.Difficulty)
        {
            difficulty = (RaceDifficulty)i;
            PlayerPrefs.SetInt(DifficultyKey,i);
            PlayerPrefs.Save();
            Open(Page.Home);
            return;
        }
        if (page == Page.Home) { Open(i == 0 ? Page.Single : i == 1 ? Page.Sets : Page.Custom); return; }
        if (page==Page.Single || page==Page.Custom) i=CoursesInClass[i];
        if (page == Page.Custom)
        {
            if (order.Count >= RacePlan.MaxRounds) return;
            order.Add(i);
            game.Sound.Click();
            return;
        }
        if (page == Page.Single) course = i;
        else set = i;
        setup = page;
        Open(Page.Hangar);
    }

    void Launch()
    {
        game.Sound.Click(true);
        int ship = game.selected;
        game.Begin(setup == Page.Custom ? new RacePlan(Mode.Custom,ship,difficulty,order.ToArray()) :
            setup == Page.Sets ? new RacePlan(set==0?Mode.CupA:Mode.CupB,ship,difficulty) :
            new RacePlan(Mode.Single,ship,difficulty,course));
    }

    void HandleMenus()
    {
        bool enter = EnterPressed();
        bool back = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace);
        bool pause = Input.GetKeyDown(KeyCode.P);
        bool space = Input.GetKeyDown(KeyCode.Space);
        if (game.ChangingScene) return;
        if (confirmExit)
        {
            if (Hit(PauseItem(1))) { game.Restart(); return; }
            if (back || Hit(PauseItem(0))) confirmExit = false;
            return;
        }
        if (Input.GetKeyDown(KeyCode.R) && game.phase != GameBootstrap.Phase.Select)
        {
            if (game.Plan.Count == 1 || (game.phase == GameBootstrap.Phase.Results && !game.Plan.HasNext))
                game.Restart();
            else
            {
                if (!game.Paused && (game.phase == GameBootstrap.Phase.Countdown || game.phase == GameBootstrap.Phase.Race))
                    TogglePause();
                confirmExit = true;
            }
            return;
        }
        if (game.phase == GameBootstrap.Phase.Finish)
        {
            if (enter || Hit(ResultsRect)) game.ShowResults();
            return;
        }
        if (game.phase == GameBootstrap.Phase.Results)
        {
            if (Hit(HomeRect) || back)
            {
                if (game.Plan.HasNext) confirmExit = true;
                else game.Restart();
            }
            else if (enter || Hit(ContinueRect)) game.ContinueSeries();
            return;
        }
        if (page == Page.Options || page == Page.Guide)
        {
            if (back || Hit(BackRect) || enter || (page == Page.Guide && space)) Open(returnPage);
            else if (page == Page.Options) HandleOptions();
            return;
        }
        if (game.Paused)
        {
            if (back || pause || enter || Hit(PauseItem(0))) { TogglePause(); return; }
            if (Hit(PauseItem(1))) { Open(Page.Options); return; }
            if (Hit(PauseItem(2))) { game.RetryRound(); return; }
            if (Hit(PauseItem(3))) confirmExit = true;
            return;
        }
        if (game.phase != GameBootstrap.Phase.Select)
        {
            if (back || pause || Hit(PauseRect)) TogglePause();
            return;
        }
        if (page != Page.Title && (back || Hit(BackRect)))
        {
            if (back && details) { details = false; return; }
            Open(page switch {
                Page.Hangar => setup,
                Page.Home => Page.Difficulty,
                Page.Difficulty => Page.Title,
                _ => Page.Home
            });
            if (page == Page.Single) cursor = Mathf.Max(0,System.Array.IndexOf(CoursesInClass,course));
            if (page == Page.Sets) cursor = set;
            return;
        }
        int dx=0, dy=0;
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) dx++;
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) dx--;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) dy++;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) dy--;
        if (page == Page.Title)
        {
            HandleTitle(dx+dy,enter || space);
            return;
        }
        if (page == Page.Difficulty)
        {
            int n = CpuSettings.Levels.Length;
            cursor = (cursor+dx+dy+n)%n;
            if (enter || space) { Choose(cursor); return; }
            for (int i=0;i<n;i++) if (Hit(DifficultyRect(i))) { Choose(i); return; }
            return;
        }
        if (page == Page.Hangar)
        {
            if (Hit(DetailsRect) || Input.GetKeyDown(KeyCode.Tab)) { details = !details; game.Sound.Click(); return; }
            if (Hit(StartRect) || enter || space) { Launch(); return; }
            if (!details && Hit(PreviewRect)) dx=1;
            int pick = game.selected + dx + dy*2;
            for (int i=0;i<ShipSpec.All.Length;i++) if (Hit(CardHitRect(i))) pick = i;
            if (pick != game.selected) { game.SelectShip(pick); game.Sound.Click(); }
            return;
        }
        if (page == Page.Home)
        {
            if (Hit(ExtraRect(0))) { Open(Page.Guide); return; }
            if (Hit(ExtraRect(1))) { Open(Page.Options); return; }
        }
        if (page == Page.Custom)
        {
            if (order.Count >= 2 && (Hit(StartRect) || space)) { setup = page; Open(Page.Hangar); return; }
            for (int i=0;i<order.Count;i++)
            {
                if (Hit(DeleteRect(i))) { order.RemoveAt(i); game.Sound.Click(); return; }
                if (i > 0 && Hit(UpRect(i)))
                {
                    (order[i], order[i-1]) = (order[i-1], order[i]);
                    game.Sound.Click();
                    return;
                }
            }
        }
        if(page==Page.Single || page==Page.Custom)
        {
            for(int i=0;i<Classes.Length;i++)
                if(Hit(ClassTab(i))) { SelectClass(i); return; }
            if(Input.GetKeyDown(KeyCode.Q)) { SelectClass(flight-1); return; }
            if(Input.GetKeyDown(KeyCode.E)) { SelectClass(flight+1); return; }
        }
        int count = page == Page.Home ? Modes.Length :
            page == Page.Sets ? RacePlan.Sets.Length : CoursesInClass.Length;
        cursor = (cursor + dx + dy*(page==Page.Custom || page==Page.Single?2:1) + count) % count;
        if (enter || (space && page != Page.Custom)) { Choose(cursor); return; }
        for (int i=0;i<count;i++)
            if (Hit(page == Page.Sets ? SetRect(i) : page == Page.Home ? ModeRect(i) : CourseRect(i))) { Choose(i); return; }
    }

    void TogglePause()
    {
        keyStick = touchStick = Vector2.zero;
        fingerButton.Clear();
        stickId = menuPointer = -1;
        ShipInput.Steer = ShipInput.Lift = 0;
        ShipInput.BoostPressed = ShipInput.FirePressed = ShipInput.Boost = ShipInput.Fire = ShipInput.Brake = false;
        game.SetPaused(!game.Paused);
        game.Sound.Click();
    }

    void Text(Rect r,string value,float size,Color color,bool italic=false,TextAnchor align=TextAnchor.MiddleLeft)
        => Label(r,value,size*Fit,align,color,italic);
    void Button(Rect r,string title,bool active=false,float size=.036f,bool enabled=true)
    {
        bool pressed=menuHeld && r.Contains(menuOrigin);
        Fill(r,!enabled ? Tint : pressed ? Highlight : active ? new Color(.014f,.603f,.781f) : Panel);
        if (active && enabled) Fill(new Rect(r.x,r.yMax-Unit*.006f,r.width,Unit*.006f),Frost);
        r.x+=r.width*.045f;
        r.width*=.91f;
        Label(r,title,size*Fit,TextAnchor.MiddleCenter,enabled?Color.white:new Color(.58f,.69f,.79f),true,true);
    }

    void Header(string label)
    {
        Text(Box(.524f,.044f,.301f,.095f),label,.049f,Color.white,true);
        Button(BackRect,"BACK",false,.033f);
    }

    void Banner(Rect r,int number,string title,string summary,Color color,bool focus)
    {
        Fill(r,menuHeld && r.Contains(menuOrigin) ? Highlight : focus ? new Color(.023f,.234f,.38f,.96f) : Tint);
        Fill(new Rect(r.x,r.y,Unit*.009f,r.height),color);
        var badge=new Rect(r.x+r.width*.05f,r.y+r.height*.13f,r.width*.12f,r.height*.39f);
        Text(badge,number.ToString("00"),.034f,color,true);
        Text(new Rect(r.x+r.width*.19f,r.y+r.height*.065f,r.width*.78f,r.height*.52f),
            title,.046f,Color.white,true);
        Text(new Rect(badge.x,r.y+r.height*.56f,r.width*.93f,r.height*.34f),summary,.0305f,Frost);
    }

    readonly Texture2D[] previews=new Texture2D[Track.Courses.Length];

    void CourseList(bool enabled)
    {
        for(int k=0;k<Classes.Length;k++)
            Button(ClassTab(k),Classes[k],flight==k,.026f);
        for(int i=0;i<CoursesInClass.Length;i++)
        {
            int id=CoursesInClass[i];
            var course=Track.Courses[id];
            Rect r=CourseRect(i);
            Color color=enabled?RouteColor[id]:Color.gray;
            Fill(r,menuHeld && r.Contains(menuOrigin) ? Highlight : cursor==i ? new Color(.023f,.234f,.38f,.96f) : Tint);
            Fill(new Rect(r.x,r.y,Unit*.007f,r.height),color);
            Rect Cell(float x,float y,float w,float h) => new Rect(r.x+r.width*x,r.y+r.height*y,r.width*w,r.height*h);
            if(previews[id]==null) previews[id]=CourseMap.Preview(id);
            GUI.DrawTexture(Cell(.576f,.017f,.414f,.645f),previews[id],ScaleMode.ScaleToFit);
            Label(Cell(.059f,.045f,.518f,.245f),(flight+1)+"-"+(i+1)+"   /   "+course.tunnels.Length+" TUBES",
                .023f*Fit,TextAnchor.MiddleLeft,color,true,true);
            Label(Cell(.059f,.285f,.555f,.33f),course.name,.036f*Fit,TextAnchor.MiddleLeft,Color.white,true,true);
            Label(Cell(.059f,.645f,.91f,.29f),course.description,.027f*Fit,TextAnchor.MiddleLeft,Frost,false,true);
        }
    }

    static readonly Color[] LevelColors = {
        new(.31f,1,.69f), new(.26f,.89f,1), new(1,.74f,.22f), new(1,.34f,.37f)
    };
    static readonly string[] LevelTips = {
        "ゆるい追撃。先行するCPUが速度を落とす",
        "標準の操縦と射撃。差が開くと補正あり",
        "素早い旋回と正確な射撃。速度補正は弱め",
        "最高の操縦と射撃精度。CPU速度補正なし"
    };
    static readonly string[] LevelFallback = {
        "Gentle rivals slow down if you fall behind.",
        "Standard rivals. Close races.",
        "Sharper turns and aim. Less speed assist.",
        "Best pilots and aim. No CPU speed assist."
    };

    void DrawDifficulty()
    {
        Header("DIFFICULTY");
        int focus=cursor;
        for (int i=0;i<CpuSettings.Levels.Length;i++)
            if (menuHeld && DifficultyRect(i).Contains(menuOrigin)) focus=i;
        Text(Box(.044f,.036f,.41f,.063f),"RIVAL PILOTS",.035f,Frost,true);
        Label(Box(.038f,.082f,.425f,.134f),CpuSettings.Levels[focus].name,.103f*Fit,
            TextAnchor.MiddleLeft,LevelColors[focus],true,true);
        Fill(Box(.04f,.776f,.413f,.156f),Navy);
        Fill(Box(.04f,.776f,.006f,.156f),LevelColors[focus]);
        Caption(Box(.06f,.791f,.38f,.056f),"難易度は全モードに適用","Applies to all race modes",.033f,Color.white);
        Caption(Box(.06f,.854f,.38f,.056f),"ベスト記録は難易度別に保存","Separate records for each level",.031f,Frost);
        for (int i=0;i<CpuSettings.Levels.Length;i++)
        {
            var rect=DifficultyRect(i);
            var color=LevelColors[i];
            Fill(rect,focus==i ? new Color(.023f,.234f,.38f,.96f) : Tint);
            Fill(new Rect(rect.x,rect.y,Unit*.009f,rect.height),color);
            Text(Box(.546f,.18f+i*.20f,.071f,.079f),"0"+(i+1),.034f,color,true);
            Text(Box(.606f,.18f+i*.20f,.319f,.079f),CpuSettings.Levels[i].name,.048f,Color.white,true);
            Caption(Box(.546f,.26f+i*.20f,.399f,.068f),LevelTips[i],LevelFallback[i],.031f,Frost);
        }
    }

    void DrawSelect()
    {
        if (page==Page.Title) { DrawTitle(); return; }
        if (page==Page.Guide) { DrawGuide(); return; }
        Fill(Box(.487f,0,.513f,1),Navy);
        if (page==Page.Difficulty) { DrawDifficulty(); return; }
        if (page==Page.Hangar) { DrawHangar(); return; }
        var s=game.ship.spec;
        if (page==Page.Home)
        {
            Text(Box(.044f,.03f,.405f,.066f),"DIFFICULTY    /    "+LevelName,.035f,Frost,true);
            Label(Box(.041f,.081f,.423f,.139f),GameTitle,.091f*Fit,TextAnchor.MiddleLeft,Color.white,true,true);
            Fill(Box(.04f,.78f,.413f,.149f),Navy);
            Fill(Box(.04f,.78f,.006f,.149f),s.color);
            Text(Box(.062f,.792f,.35f,.06f),s.name+"    /    "+s.line,.038f,Color.white,true);
            Text(Box(.062f,.856f,.36f,.045f),s.tip,.030f,Frost);
            Header("RACE MODE");
            for(int i=0;i<Modes.Length;i++)
                Banner(ModeRect(i),i+1,Modes[i],Summaries[i],RouteColor[i],cursor==i);
            Button(ExtraRect(0),"HOW TO PLAY");
            Button(ExtraRect(1),"OPTIONS");
            return;
        }

        if (page==Page.Custom)
        {
            Fill(Box(0,0,.487f,1),Panel);
            Text(Box(.044f,.052f,.4f,.078f),"RACE ORDER",.053f,Color.white,true);
            Text(Box(.044f,.136f,.413f,.06f),LevelName+"    /    2 TO 5 RACES",.031f,Frost);
            for(int i=0;i<RacePlan.MaxRounds;i++)
            {
                Rect r=OrderRect(i);
                Fill(r,Tint);
                bool filled=i<order.Count;
                Text(Box(.054f,.225f+.132f*i,.05f,.115f),(i+1).ToString("00"),.032f,filled?RouteColor[order[i]]:Frost,true);
                Text(Box(.11f,.225f+.132f*i,.184f,.115f),filled?Track.Courses[order[i]].name:"--",.035f,Color.white,true);
                if (!filled) continue;
                if (i>0) Button(UpRect(i),"UP",false,.029f);
                Button(DeleteRect(i),"DEL",false,.029f);
            }
            Text(Box(.044f,.899f,.418f,.06f),order.Count==RacePlan.MaxRounds?"Full. Use DEL to replace a race.":"UP  Move earlier       DEL  Remove",.029f,Frost);
            Header("ADD COURSE");
            CourseList(order.Count<RacePlan.MaxRounds);
            Button(StartRect,order.Count<2?"ADD "+(2-order.Count)+" MORE": "SELECT SHIP     /     "+order.Count+" RACES",
                true,.039f,order.Count>=2);
            return;
        }

        bool single=page==Page.Single;
        Text(Box(.042f,.037f,.422f,.105f),single?"SINGLE RACE":"GRAND PRIX",.078f,Color.white,true);
        Text(Box(.045f,.142f,.427f,.06f),LevelName+(single?"    /    3 LAPS":"    /    TOTAL POINTS"),.035f,Frost,true);
        Header(single?"FLIGHT CLASS":"CHOOSE SET");
        if (single)
        {
            CourseList(true);
            Fill(Box(.028f,.467f,.432f,.5f),Panel);
            Text(Box(.04f,.469f,.116f,.045f),"RECORDS",.027f,Frost,true);
            for (int col=0;col<3;col++)
                Text(Box(.156f+.098f*col,.469f,.092f,.045f),col==0?"TIME":col==1?"LAP":"PTS",.026f,Frost,false,TextAnchor.MiddleRight);
            for (int j=0;j<CoursesInClass.Length;j++)
            {
                int i=CoursesInClass[j];
                float row=.451f/CoursesInClass.Length;
                float y=.51f+j*row;
                Label(Box(.04f,y,.12f,row),Track.Courses[i].name,.027f*Fit,TextAnchor.MiddleLeft,RouteColor[i],true,true);
                float time=RaceRecords.Time(i,difficulty),lap=RaceRecords.Lap(i,difficulty);
                int pts=RaceRecords.Score(i,difficulty);
                Text(Box(.156f,y,.092f,row),time>0?LapTime(time):"--",.027f,Color.white,false,TextAnchor.MiddleRight);
                Text(Box(.254f,y,.092f,row),lap>0?LapTime(lap):"--",.027f,Color.white,false,TextAnchor.MiddleRight);
                Text(Box(.352f,y,.092f,row),pts>0?pts.ToString("N0"):"--",.028f,Lemon,false,TextAnchor.MiddleRight);
            }
        }
        else
        {
            for (int i=0;i<2;i++)
            {
                Rect r=SetRect(i);
                Fill(r,cursor==i?new Color(.03f,.238f,.4f,.9f):Tint);
                Fill(new Rect(r.x,r.y,Unit*.009f,r.height),RouteColor[i]);
                float y=.19f+i*.314f;
                int score=RaceRecords.Cup(i+1,difficulty);
                Text(Box(.548f,y+.017f,.38f,.085f),i==0?"SET A    /    2 RACES":"SET B    /    3 RACES",.047f,Color.white,true);
                Text(Box(.548f,y+.11f,.39f,.062f),SetNames(i),.031f,Frost);
                Text(Box(.548f,y+.191f,.385f,.061f),"BEST     "+(score>0?score.ToString("N0")+" PTS":"--"),.032f,Lemon,true);
            }
            Fill(Box(.04f,.773f,.415f,.162f),Navy);
            Text(Box(.06f,.783f,.386f,.066f),"Keep your ship for the whole set.",.033f,Color.white);
            Text(Box(.06f,.851f,.386f,.066f),"Most points over all races wins.",.033f,Frost);
            Text(StartRect,"Pick a set to select your ship",.032f,Frost,false,TextAnchor.MiddleCenter);
        }
    }

    static string SetNames(int i)
    {
        var names=System.Array.ConvertAll(RacePlan.Sets[i],id=>Track.Courses[id].name);
        return string.Join("  /  ",names);
    }

    void DrawHangar()
    {
        var ship = game.ship;
        var s = ship.spec;
        var gun = s.Weapon;
        Header("SELECT SHIP");
        for(int i=0;i<ShipSpec.All.Length;i++)
        {
            var entry=ShipSpec.All[i];
            var r=CardRect(i);
            bool sel=i==game.selected;
            Fill(r,sel?Highlight:Tint);
            Fill(new Rect(r.x,r.y,r.width*.034f,r.height),entry.color);
            if(sel) Fill(new Rect(r.x,r.yMax-Unit*.006f,r.width,Unit*.006f),Frost);
            var brief=Brief(entry.hull);
            Text(new Rect(r.x+r.width*.08f,r.y+r.height*.055f,r.width*.56f,r.height*.44f),entry.name,.037f,Color.white,true);
            Text(new Rect(r.x+r.width*.55f,r.y+r.height*.085f,r.width*.395f,r.height*.40f),entry.Weapon.name,.022f,Frost,false,TextAnchor.MiddleRight);
            Caption(new Rect(r.x+r.width*.08f,r.y+r.height*.51f,r.width*.88f,r.height*.43f),brief.role,brief.shortEnglish,.028f,Color.white);
        }
        string title = setup==Page.Single ? Track.Courses[course].name :
            setup==Page.Sets ? "SET "+(set==0?"A":"B")+"  /  "+RacePlan.Sets[set].Length+" RACES" :
            "CUSTOM  /  "+order.Count+" RACES";
        Button(StartRect,"START   /   "+title+"   /   "+LevelName,true,.039f);

        if (details) Fill(Box(0,0,.487f,1),Panel);
        Text(Box(.037f,.009f,.411f,.096f),s.name,.080f,Color.white,true);
        if(!details)
        {
            var info=Brief(s.hull);
            Fill(Box(.031f,.107f,.425f,.113f),Panel);
            Fill(Box(.031f,.107f,.005f,.113f),s.color);
            Caption(Box(.047f,.113f,.396f,.05f),info.flight,s.tip,.033f,Color.white);
            Caption(Box(.047f,.164f,.396f,.05f),info.weapon,gun.description,.033f,Frost);
        }
        else Text(Box(.041f,.137f,.414f,.054f),gun.description,.034f,Color.white,true);
        if (details)
        {
            Row(0,"TOP SPEED",Mathf.RoundToInt(ship.maxSpeed*3.6f)+" km/h");
            Row(1,"BOOST SPEED",Mathf.RoundToInt(ship.boostMaxSpeed*3.6f)+" km/h");
            Row(2,"BOOST / SHIELD",(ship.maxEnergy/ship.boostDrain).ToString("0.00")+" s");
            string power=gun==WeaponSpec.Spread ? "5 x "+(gun.damage/gun.Pellets).ToString("0.##") :
                gun.damage.ToString("0.0#")+(gun==WeaponSpec.Beam?" full":" / shot");
            Row(3,gun.name+" POWER",power);
            if (gun==WeaponSpec.Heavy) Row(4,"FIRE DELAY",WeaponSpec.Delay.ToString("0.00")+" s");
            else if (gun==WeaponSpec.Beam) Row(4,"BEAM", "60% + 40% / 0.3 s");
            else if (gun==WeaponSpec.Spread) Row(4,"HITS / TARGET","5 pellets");
            else Row(4,"SHOTS / TARGET",Mathf.CeilToInt(TargetField.MaxHp/gun.damage).ToString());
            Row(5,"FIRE RATE",(1f/gun.interval).ToString("0.0")+" / s");
            Row(6,"GUN ENERGY",gun.energy.ToString("0.#")+" per shot");
            Row(7,gun.Missile?"LOCK":"AIM ASSIST",gun.assistCone+" deg  /  "+gun.assistRange+" m");
        }
        Text(Box(.04f,.695f,.255f,.09f),details?"NOVA-A  =  100":s.line+"   /   "+gun.name,.031f,details?Frost:Color.white,true);
        Button(DetailsRect,details?"VIEW SHIP":"DETAILS",true,.029f);

        Fill(Box(.031f,.801f,.425f,.171f),Panel);
        Stat(0,"SPEED",s.speed);
        Stat(1,"ACCEL",s.accel);
        Stat(2,"TURN",s.handling);
        Stat(3,"ARMOR",s.armor);
        Stat(4,"ENERGY",s.capacity);
        Stat(5,"POWER",Mathf.RoundToInt(100*gun.damage));
    }

    void Row(int n,string key,string value)
    {
        float y=.208f+.059f*n;
        if (n%2==0) Fill(Box(.031f,y,.425f,.058f),Tint);
        Text(Box(.042f,y,.205f,.058f),key,.0295f,Frost);
        Text(Box(.227f,y,.216f,.058f),value,.033f,n==3?Lemon:Color.white,false,TextAnchor.MiddleRight);
    }

    // 100 が基準。5段の目盛りは機体間で比較し、値は実際の設定を表示。
    void Stat(int i,string key,int value)
    {
        float x=.044f+.207f*(i%2), y=.807f+.053f*(i/2);
        int grade = i==5 ? (value<90?1:value<100?2:value<150?3:value<260?4:5) :
            value>=112 ? 5 : value>101 ? 4 : value>=99 ? 3 : value>=94 ? 2 : 1;
        Text(Box(x,y,.072f,.05f),key,.026f,Frost);
        for(int k=0;k<5;k++) Fill(Box(x+.074f+k*.014f,y+.017f,.0108f,.016f),
            k<grade?(value>=100?Frost:Lemon):new Color(.28f,.38f,.49f,.76f));
        Text(Box(x+.142f,y,.046f,.05f),value.ToString(),.03f,Color.white,false,TextAnchor.MiddleRight);
    }

    static readonly string[] Topics = { "FLY", "TUBES", "BOOST", "BRAKE", "FIRE", "SCORE" };
    static readonly string[] Keys = { "WASD", "A / D", "SPACE", "SHIFT", "J", "POINTS" };
    static readonly string[] Tips = {
        "Drag on the left. Follow the blue arches and arrows.\nMap shows your heading. Rival tags show race rank.",
        "Steer along the wall. The camera levels out at the exit.",
        "Tap on GO for a shield. Gold gates boost for free.\nBrake to shield your rear. Both drain ENERGY. Refill at zero.",
        "Brake + steer hard above 216 km/h to drift.\nTake the inner APEX ring. Release to boost.",
        "Hold to fire. LANCE and SWARM track a locked rival.\nHull lost? 4 s out, then 2 s of shielded boost.",
        "Targets +"+TargetField.Points+"    /    Rival KOs +"+Racer.KnockoutPoints+"\nLead at checkpoints. Finish 1st for "+GameBootstrap.FinishBonus[0].ToString("N0")+" pts."
    };

    void DrawGuide()
    {
        if (backdrop!=null) DrawTitleArt();
        Fill(Box(0,0,1,1),Panel);
        Text(Box(.056f,TallMenu?.019f:.04f,.65f,.105f),"HOW TO PLAY",.061f,Color.white,true);
        Text(TallMenu ? Box(.056f,.1f,.76f,.056f) : Box(.389f,.04f,.421f,.105f),
            "3 LAPS   /   HIGHEST SCORE WINS",.031f,Lemon,true);
        Button(BackRect,"BACK");
        for(int i=0;i<Tips.Length;i++)
        {
            float y=.19f+.128f*i;
            Fill(Box(.047f,y,.905f,.117f),Tint);
            if (TallMenu)
            {
                Text(Box(.072f,y,.55f,.042f),Topics[i],.041f,Lemon,true);
                Text(Box(.65f,y,.27f,.042f),Keys[i],.035f,Frost,false,TextAnchor.MiddleRight);
                Label(Box(.072f,y+.039f,.855f,.071f),Tips[i],.033f,TextAnchor.MiddleLeft,Color.white,false,true);
                continue;
            }
            if (i!=1 && i!=5)
                Icon(i==0?3:i==2?1:i==3?2:0,new Vector2(.091f*Screen.width,(y+.059f)*Screen.height),Unit*.097f);
            Text(Box(.14f,y+.004f,.128f,.061f),Topics[i],.035f,Lemon,true);
            Text(Box(.14f,y+.06f,.128f,.047f),Keys[i],.025f,Frost);
            Text(Box(.272f,y,.672f,.117f),Tips[i],.032f,Color.white);
        }
    }

    Rect SampleRect(int i) => TallMenu ? Box(.031f+.316f*(i%3),.725f+.085f*(i/3),.302f,.076f)
        : Box(.026f+.102f*i,.835f,.096f,.113f);
    Rect RestoreAudioRect => TallMenu ? SampleRect(8) : Box(.842f,.835f,.132f,.113f);

    void DrawAudio()
    {
        for(int i=0;i<SoundFx.Samples.Length;i++)
            Button(SampleRect(i),SoundFx.Samples[i],false,TallMenu?.035f:.026f);
        for(int i=0;i<SoundFx.Channels.Length;i++)
        {
            var row=VolumeRect(i,0);
            row.x=Screen.width*(TallMenu?.047f:.097f);
            row.width=Screen.width*.269f;
            Text(row,SoundFx.Channels[i],.049f,Frost,true);
            for(int k=0;k<=4;k++)
                Button(VolumeRect(i,k),k==0?"OFF":(25*k)+"%",game.Sound.Level(i)==k,.032f);
        }
        Button(RestoreAudioRect,TallMenu?"RESTORE\nAUDIO":"RESTORE AUDIO",false,TallMenu?.035f:.026f);
        Label(Box(.097f,.153f,.799f,.062f),game.Sound.SampleMessage,.03f*Fit,TextAnchor.MiddleLeft,Frost,false,true);
    }

    void DrawPause()
    {
        Fill(Box(0,0,1,1),Navy);
        Rect head=Box(.05f,.083f,.9f,.129f);
        Rect sub=Box(.05f,.208f,.9f,.086f);
        if (confirmExit)
        {
            Text(head,"LEAVE RACE?",.071f,Color.white,true,TextAnchor.MiddleCenter);
            Text(sub,game.Plan.Count>1?"Your current cup progress will be lost.":"Your current race will be lost.",.036f,Lemon,false,TextAnchor.MiddleCenter);
            Button(PauseItem(0),"KEEP PLAYING",true);
            Button(PauseItem(1),"LEAVE");
            return;
        }
        Text(head,"PAUSED",.075f,Color.white,true,TextAnchor.MiddleCenter);
        Text(sub,game.Interrupted || game.Sound.Blocked ? "Tap RESUME to restore sound and flight" :
            game.Plan.Name+"    /    "+game.track.Route.name+"    /    "+game.Plan.Cpu.name,.038f,Frost,true,TextAnchor.MiddleCenter);
        Button(PauseItem(0),"RESUME",true);
        Button(PauseItem(1),"OPTIONS");
        Button(PauseItem(2),"RESTART RACE");
        Button(PauseItem(3),"MAIN MENU");
    }

    static readonly float[] CupColumns={0f,.078f,.256f,.422f,.526f,.66f,.79f,.887f,1f};
    static readonly float[] SoloColumns={0f,.09f,.287f,.465f,.57f,.721f,.863f,.863f,1f};
    static readonly string[] Headings={"RANK","SHIP","FINISH   PTS","CP PTS","TARGETS","RIVAL KO","RACE","TOTAL"};

    void DrawResults()
    {
        var p=game.Plan;
        bool cup=p.Count>1;
        var columns=cup ? CupColumns : SoloColumns;
        var rank=game.SeriesRanking();
        int mine=rank.IndexOf(game.player)+1;
        string title = !p.Counted ? "LIVE RESULTS" : cup && !p.HasNext ? "FINAL STANDINGS" :
            cup ? "CUP STANDINGS" : "RESULTS";
        Fill(Box(0,0,1,1),new Color(.009f,.035f,.091f,.89f));
        Text(Box(.053f,.012f,.52f,.08f),title,.06f,Color.white,true);
        Label(Box(.053f,.09f,.525f,.054f),p.Name+"   /   "+game.track.Route.name+
            (cup ? "   "+(p.Round+1)+" OF "+p.Count : "")+"   /   "+p.Cpu.name,
            .029f*Fit,TextAnchor.MiddleLeft,Frost,false,true);
        Text(Box(.592f,.019f,.355f,.08f),GameBootstrap.Ordinal(mine)+"    "+p.Points(game.player).ToString("N0")+" PTS",
            .054f,Lemon,true,TextAnchor.MiddleRight);
        if (game.NewRecord) Text(Box(.64f,.093f,.307f,.045f),"NEW PERSONAL BEST",.031f,Frost,true,TextAnchor.MiddleRight);
        else if (cup && p.HasNext)
            Text(Box(.58f,.093f,.366f,.045f),"NEXT    /    "+Track.Courses[p.NextCourse].name,.029f,Frost,true,TextAnchor.MiddleRight);

        for(int i=-1;i<rank.Count;i++)
        {
            var racer=i<0?null:rank[i];
            bool me=i>=0 && racer.isPlayer;
            float y=.157f+(i+1)*.07f;
            Fill(Box(.047f,y,.906f,.066f),i<0?Tint:me?Highlight:new Color(.02f,.13f,.225f,.65f));
            if (racer!=null) Fill(Box(.047f,y,.006f,.066f),racer.ship.spec.color);
            for (int k=0;k<Headings.Length;k++)
            {
                if (!cup && k==6) continue;
                string value=i<0?Headings[k]:k switch {
                    0 => GameBootstrap.Ordinal(i+1),
                    1 => (me?"YOU  ":"")+racer.ship.spec.name,
                    2 => racer.finished?GameBootstrap.Ordinal(racer.finishPos)+"  +"+racer.finishBonus.ToString("N0"):"--",
                    3 => racer.cpScore.ToString("N0"),
                    4 => racer.targetsDestroyed+"  +"+racer.targetScore.ToString("N0"),
                    5 => racer.Knockouts+"  +"+racer.KnockoutScore.ToString("N0"),
                    6 => racer.Score.ToString("N0"),
                    _ => p.Points(racer).ToString("N0")
                };
                float a=columns[k], b=columns[k+1];
                Rect cell=Box(.062f+.885f*a,y,.885f*(b-a)-.009f,.066f);
                bool compact=(k==1 && me) || k==2 || k==4 || k==5;
                Text(cell,value,i<0?.026f:k==7?.038f:compact?.0295f:.033f,
                    i<0?Frost:k==7?Lemon:Color.white,k==7 && i>=0,
                    k<2?TextAnchor.MiddleLeft:k==2?TextAnchor.MiddleCenter:TextAnchor.MiddleRight);
            }
        }
        var finish=GameBootstrap.FinishBonus;
        Caption(Box(.058f,.784f,.89f,.042f),
            $"ゴール順位点　1位 {finish[0]:N0}点 ～ 8位 {finish[7]:N0}点　　的1個 {TargetField.Points}点　　撃墜1機 {Racer.KnockoutPoints}点",
            $"Finish {finish[7]} - {finish[0]:N0} pts   /   Target {TargetField.Points} pts each   /   Rival KO {Racer.KnockoutPoints} pts each",.028f,Frost);
        for (int i=0;i<2;i++)
        {
            float x=.055f+i*.212f;
            Text(Box(x,.821f,.196f,.046f),i==0?"RACE TIME":"BEST LAP",.027f,Frost);
            float time=i==0?game.raceTime:game.bestLap;
            Text(Box(x,.864f,.196f,.076f),time>0?LapTime(time):"--",.047f,Color.white,true);
        }
        Button(HomeRect,"MENU");
        Button(ContinueRect,!p.Counted?"WAITING...":p.HasNext?"NEXT RACE":cup?"REPLAY CUP":"RETRY",true,.042f,p.Counted);
    }
}
