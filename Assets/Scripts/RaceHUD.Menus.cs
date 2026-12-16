using System.Collections.Generic;
using UnityEngine;
using Mode = RacePlan.Mode;

// メニューも飛行中と同じタッチ経路を使う。1回の押下で進めるのは1画面だけ。
public partial class RaceHUD
{
    enum Page { Home, Title, Difficulty, Single, Series, Sets, Custom, Hangar, Options, Guide, Practice, Saves, Replace }
    bool CoursePicker => page==Page.Single || page==Page.Practice;
    Page page, setup, returnPage;
    const string DifficultyKey = "race.difficulty";
    RaceDifficulty difficulty;
    static readonly string[] Levels={"やさしい","ふつう","むずかしい","とてもむずかしい"};
    static readonly string[] LevelNames={"EASY","NORMAL","HARD","VERY HARD"};
    string LevelName => Levels[(int)difficulty];
    int cursor, course, set;
    bool details, confirmExit, exitSelected;
    readonly List<int> order = new List<int>(RacePlan.MaxRounds);
    static readonly Color[] RouteColor = { new(.32f,.95f,1), new(1,.64f,.27f), new(.77f,.65f,1), new(1,.46f,.71f), new(.32f,1,.73f), new(1,.72f,.27f), new(.31f,.87f,1), new(.88f,.63f,1), new(.23f,1,.82f), new(.5f,.85f,1), new(1,.49f,.23f), new(.74f,.71f,1), new(1,.63f,.41f),
        new(1,.79f,.37f),new(.25f,1,.78f),new(.78f,1,.49f),new(1,.39f,.65f),
        new(.26f,.8f,1),new(.62f,.93f,1),new(1,.67f,.34f),new(.7f,.96f,.96f),
        new(.66f,.55f,1),new(1,.37f,.14f),new(.84f,.62f,1) };
    static readonly string[] Tabs={"1  直線","2  左右","3  急カーブ","4  しかけ"};
    static readonly string[] ClassTips={"ゆるいカーブで的をねらおう","左右に曲がってすりぬけよう","内側を飛んで差をつけよう","動くしかけをよけよう"};
    static readonly string[] CourseTips={
        "空の上で３連ブースト","ふたつの山をこえる","雪原のＳ字カーブ","夜のビルと低い橋","滝の奥のトンネル","らせんをのぼって急降下",
        "海の上でジグザグ","大きな洞くつの中","海底のガラス通路","ビルの谷間を飛ぶ","工場の熱い風に注意","宇宙港で的をねらう",
        "いん石をよけよう","白い平原をかけぬける","海の上で８の字","空の庭を上下に飛ぶ","港で直角に曲がる","水門のすき間を通る",
        "雪山の３連急カーブ","夜空に光るネオン街","空港でＵターン","回転するバーをよける","飛んでくる溶岩に注意","雷の予告を見てよける"
    };
    int flight;
    int[] CoursesInClass => RacePlan.Flights[flight];
    Rect ClassTab(int i) => Box(.524f+.111f*i,.157f,.104f,.093f);
    void SelectClass(int i)
    {
        flight=(i+RacePlan.Flights.Length)%RacePlan.Flights.Length;
        cursor=0;
        game.Sound.Click();
    }
    static readonly Color Panel = new(.012f,.055f,.138f,.96f), Highlight = new(.006f,.176f,.325f,.99f);
    static readonly Color Accent = new(.19f,.90f,1), StartGold = new(1,.79f,.085f);
    static readonly string[] Modes = { "シングルレース", "クラス６連戦", "カスタムレース", "ショートカップ" };
    static readonly string[] Summaries = { "好きな１コースで勝負", "同じクラスの６コースで合計点を競う", "２～５コースを選んで好きな順に飛ぶ", "決まった２戦か３戦に挑戦" };
    bool TallMenu => Screen.height>Screen.width && (page==Page.Options || page==Page.Guide);
    float MenuSide => Mathf.Max(0,SidePad-.015f*Screen.width);
    float MenuWidth => Screen.width-2*MenuSide;
    float MenuHeight => Screen.height-BottomPad;
    float Fit => TallMenu ? 1f : Mathf.Min(1,MenuWidth/(MenuHeight*1.68f));
    Rect Box(float x,float y,float w,float h)
    {
        // 全面の下地と左右パネルは画面端まで塗り、文字とボタンだけを安全領域に配置する。
        if (y==0 && h==1) return new Rect(Screen.width*x,0,Screen.width*w,Screen.height);
        float width=MenuWidth, height=MenuHeight;
        return new Rect(MenuSide+width*x,height*y,width*w,height*h);
    }
    Rect BackRect => Box(.836f,.042f,.125f,.101f);
    Rect DetailsRect => Box(.306f,.696f,.15f,.093f);
    Rect PauseRect => new(Screen.width*.5f-Unit*.089f,Unit*.024f,Unit*.178f,Unit*.088f);
    Rect ModeRect(int i) => Box(.524f,.163f+i*.164f,.437f,.147f);
    Rect SeriesRect(int i) => Box(.036f,.245f+i*.18f,.414f,.163f);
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
        if (target == Page.Home) ReadSaves();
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
        if (page == Page.Home)
        {
            if (i==5) { OpenBook(0); return; }
            Open(i switch { 0=>Page.Single, 1=>Page.Series, 2=>Page.Custom, 3=>Page.Sets,
                4=>Page.Practice, _=>Page.Saves });
            return;
        }
        if (CoursePicker || page==Page.Custom) i=CoursesInClass[i];
        if (page == Page.Custom)
        {
            if (order.Count >= RacePlan.MaxRounds) return;
            order.Add(i);
            game.Sound.Click();
            return;
        }
        if (CoursePicker) course = i;
        else set = i;
        setup = page;
        Open(Page.Hangar);
    }

    void Launch()
    {
        game.Sound.Click(true);
        int ship = game.selected;
        var plan=setup == Page.Custom ? new RacePlan(Mode.Custom,ship,difficulty,order.ToArray()) :
            setup == Page.Series ? new RacePlan(RacePlan.ClassMode(flight),ship,difficulty) :
            setup == Page.Sets ? new RacePlan(set==0?Mode.CupA:Mode.CupB,ship,difficulty) :
            new RacePlan(setup==Page.Practice?Mode.Practice:Mode.Single,ship,difficulty,course);
        previousRun=plan.Count>1?RacePlan.LoadProgress(plan.mode):null;
        if (previousRun!=null)
        {
            replacement=plan;
            Open(Page.Replace);
        }
        else game.Begin(plan);
    }

    void AskToLeave()
    {
        confirmExit = true;
        exitSelected = false;
    }

    void HandleMenus()
    {
        bool enter = EnterPressed();
        bool back = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace);
        bool pause = Input.GetKeyDown(KeyCode.P);
        bool space = Input.GetKeyDown(KeyCode.Space);
        if (game.ChangingScene) return;
        int dx=0, dy=0;
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) dx++;
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) dx--;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) dy++;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) dy--;
        if (bookOpen) { HandleBook(back,enter || space,dx,dy); return; }
        if (game.phase==GameBootstrap.Phase.Select && (page==Page.Saves || page==Page.Replace))
        {
            HandleSaves(back,enter || space,dx+dy);
            return;
        }
        if (confirmExit)
        {
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) exitSelected = true;
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) exitSelected = false;
            if (Hit(PauseItem(1)) || (enter && exitSelected)) { game.Restart(); return; }
            if (back || enter || Hit(PauseItem(0))) confirmExit = false;
            return;
        }
        if (Input.GetKeyDown(KeyCode.R) && game.phase != GameBootstrap.Phase.Select)
        {
            if (game.player.finished ? game.Plan.Counted && !game.Plan.HasNext : game.Plan.Count == 1)
                game.Restart();
            else
            {
                if (!game.Paused && (game.phase == GameBootstrap.Phase.Countdown || game.phase == GameBootstrap.Phase.Race))
                    TogglePause();
                AskToLeave();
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
            if (game.NewAwards!=0 && (Hit(AwardRect) || Input.GetKeyDown(KeyCode.Tab))) { OpenBook(2); return; }
            if (Hit(HomeRect) || back)
            {
                if (!game.Plan.Counted || (game.Plan.HasNext && !game.ProgressSaved)) AskToLeave();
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
            if (Hit(PauseItem(3))) AskToLeave();
            return;
        }
        if (game.phase != GameBootstrap.Phase.Select)
        {
            if (back || pause || Hit(PauseRect)) TogglePause();
            return;
        }
        if (page != Page.Title && (back || Hit(BackRect)))
        {
            if (details) { details = false; return; }
            Page previous=page;
            Open(page switch {
                Page.Hangar => setup,
                Page.Home => Page.Difficulty,
                Page.Difficulty => Page.Title,
                _ => Page.Home
            });
            if (CoursePicker) cursor = Mathf.Max(0,System.Array.IndexOf(CoursesInClass,course));
            if (page == Page.Sets) cursor = set;
            if (page == Page.Home) cursor=previous switch { Page.Series=>1,Page.Custom=>2,Page.Sets=>3,Page.Practice=>4,Page.Saves=>6,_=>0 };
            return;
        }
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
            if (Hit(PracticeRect)) { Choose(4); return; }
            if (Hit(LogRect)) { Choose(5); return; }
            if (saves.Count>0 && Hit(ResumeRect)) { Choose(6); return; }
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
        if(page==Page.Series)
        {
            if(enter || space || Hit(StartRect))
            {
                setup=page;
                Open(Page.Hangar);
                return;
            }
            for(int i=0;i<Tabs.Length;i++)
                if(Hit(SeriesRect(i))) { SelectClass(i); return; }
            if(dx+dy!=0) SelectClass(flight+dx+dy);
            return;
        }
        if(CoursePicker || page==Page.Custom)
        {
            for(int i=0;i<Tabs.Length;i++)
                if(Hit(ClassTab(i))) { SelectClass(i); return; }
            if(Input.GetKeyDown(KeyCode.Q)) { SelectClass(flight-1); return; }
            if(Input.GetKeyDown(KeyCode.E)) { SelectClass(flight+1); return; }
        }
        int count = page == Page.Home ? Modes.Length :
            page == Page.Sets ? RacePlan.Sets.Length : CoursesInClass.Length;
        int choices=page==Page.Home?count+(saves.Count>0?3:2):count;
        cursor = (cursor + dx + dy*(page==Page.Custom || CoursePicker?2:1) + choices) % choices;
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
        => Label(r,value,size*Fit,align,color,italic,true);

    // タイトルと同じ傾きのパネル。文字とタップ判定の座標は変えない。
    void MenuBar(Rect r,Color fill,Color edge,bool selected)
    {
        float inset=Mathf.Min(r.height*.09f,r.width*.05f);
        r.x+=inset;
        r.width-=2*inset;
        var before=GUI.matrix;
        var slant=Matrix4x4.identity;
        slant.m01=-2*inset/r.height;
        slant.m03=-slant.m01*r.center.y;
        GUI.matrix=before*slant;
        Fill(r,fill);
        Fill(new Rect(r.x,r.y,r.width,Mathf.Max(1,Unit*.0025f)),new Color(edge.r,edge.g,edge.b,selected?.8f:.3f));
        Fill(new Rect(r.x,r.y,Unit*(selected?.011f:.005f),r.height),edge);
        GUI.matrix=before;
    }

    void Button(Rect r,string title,bool active=false,float size=.036f,bool enabled=true)
    {
        bool pressed=menuHeld && r.Contains(menuOrigin);
        bool selected=enabled && (pressed || active);
        bool primary=selected && (r.width>.31f*MenuWidth || page==Page.Options);
        Color fill=primary?(pressed?new Color(1,.62f,.05f):StartGold):selected?Highlight:enabled?Tint:Panel;
        if (r.height>=Unit*.074f && r.width>=Unit*.22f)
            MenuBar(r,fill,primary?new Color(1,.96f,.68f):selected?Accent:new Color(.31f,.57f,.72f),selected);
        else
        {
            Fill(r,fill);
            if (selected) Fill(new Rect(r.x,r.yMax-Unit*.006f,r.width,Unit*.006f),primary?Color.white:Accent);
        }
        r.x+=r.width*.045f;
        r.width*=.91f;
        Label(r,title,size*Fit,TextAnchor.MiddleCenter,primary?new Color(.01f,.045f,.13f):enabled?Color.white:new Color(.58f,.69f,.79f),true,true,false);
    }

    void Header(string label)
    {
        Fill(Box(.524f,.137f,.436f,.0025f),new Color(.28f,.67f,.86f,.52f));
        Fill(Box(.524f,.134f,.076f,.006f),Accent);
        Text(Box(.524f,.03f,.301f,.095f),label,.052f,Color.white,true);
        Button(BackRect,"もどる",false,.033f);
    }

    void Banner(Rect r,int number,string title,string summary,Color color,bool focus)
    {
        focus=menuHeld ? r.Contains(menuOrigin) : focus;
        MenuBar(r,focus?Highlight:Tint,color,focus);
        Rect Cell(float x,float y,float w,float h) => new Rect(r.x+x*r.width,r.y+y*r.height,w*r.width,h*r.height);
        Label(Cell(.046f,.10f,.127f,.77f),number.ToString("00"),.058f*Fit,
            TextAnchor.MiddleCenter,focus?Color.white:color,true,true,false);
        Fill(Cell(.183f,.20f,.002f,.6f),new Color(.69f,.89f,1,.4f));
        Text(Cell(.216f,.057f,.747f,.50f),title,.044f,Color.white,true);
        Text(Cell(.216f,.542f,.758f,.37f),summary,.0295f,Frost);
    }

    readonly Texture2D[] previews=new Texture2D[Track.Courses.Length];

    void CourseList(bool enabled)
    {
        for(int k=0;k<Tabs.Length;k++)
            Button(ClassTab(k),Tabs[k],flight==k,.032f);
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
            Label(Cell(.059f,.045f,.518f,.245f),(flight+1)+"-"+(i+1)+"   /   "+"チューブ "+course.tunnels.Length,
                .023f*Fit,TextAnchor.MiddleLeft,color,true,true);
            Label(Cell(.059f,.285f,.555f,.33f),course.name,.036f*Fit,TextAnchor.MiddleLeft,Color.white,true,true);
            Label(Cell(.059f,.645f,.91f,.29f),CourseTips[id],.030f*Fit,TextAnchor.MiddleLeft,Frost,false,true);
        }
    }

    static readonly Color[] LevelColors = {
        new(.31f,1,.69f), new(.26f,.89f,1), new(1,.74f,.22f), new(1,.46f,.45f)
    };
    static readonly string[] LevelTips = {
        "相手は控えめ。操作の練習にも",
        "速さと射撃のバランスが標準",
        "相手の反応が速く、射撃も正確",
        "速度補正なし。最強のライバルに挑戦"
    };

    void DrawDifficulty()
    {
        Header("難易度");
        int focus=cursor;
        for (int i=0;i<CpuSettings.Levels.Length;i++)
            if (menuHeld && DifficultyRect(i).Contains(menuOrigin)) focus=i;
        Text(Box(.044f,.036f,.41f,.063f),"ライバルの強さ　／　"+Levels[focus],.033f,Frost,true);
        Label(Box(.042f,.082f,.416f,.134f),LevelNames[focus],.092f*Fit,
            TextAnchor.MiddleLeft,LevelColors[focus],true,true);
        Fill(Box(.04f,.776f,.413f,.156f),Navy);
        Fill(Box(.04f,.776f,.006f,.156f),LevelColors[focus]);
        Caption(Box(.06f,.791f,.38f,.056f),"どの難易度でも全コースで遊べます",.033f,Color.white);
        Caption(Box(.06f,.854f,.38f,.056f),"自己ベストは難易度ごとに記録",.031f,Frost);
        for (int i=0;i<CpuSettings.Levels.Length;i++)
        {
            var rect=DifficultyRect(i);
            var color=LevelColors[i];
            MenuBar(rect,focus==i?Highlight:Tint,color,focus==i);
            Text(Box(.554f,.18f+i*.20f,.235f,.079f),LevelNames[i],.05f,focus==i?Color.white:color,true);
            Text(Box(.784f,.18f+i*.20f,.144f,.079f),Levels[i],.036f,Color.white,true,TextAnchor.MiddleRight);
            Caption(Box(.55f,.257f+i*.20f,.38f,.066f),LevelTips[i],.031f,Frost);
        }
    }

    void DrawSelect()
    {
        if (page==Page.Title) { DrawTitle(); return; }
        if (page==Page.Guide) { DrawGuide(); return; }
        if (page==Page.Saves || page==Page.Replace) { DrawSaves(); return; }
        Fill(Box(.487f,0,.513f,1),Navy);
        // 雲の明るさにかかわらず、左上の見出しも同じ濃さで読めるようにする。
        if (page==Page.Home || CoursePicker || page==Page.Sets || page==Page.Difficulty)
            Fill(Box(.026f,.022f,.437f,.204f),Navy);
        if (page==Page.Difficulty) { DrawDifficulty(); return; }
        if (page==Page.Hangar) { DrawHangar(); return; }
        if (page==Page.Series) { DrawSeries(); return; }
        if (page==Page.Home)
        {
            Text(Box(.044f,.03f,.405f,.066f),"難易度　"+LevelNames[(int)difficulty],.035f,Frost,true);
            Label(Box(.041f,.081f,.423f,.139f),GameTitle,.091f*Fit,TextAnchor.MiddleLeft,Color.white,true,true);
            DrawHomeExtras();
            Header("モード選択");
            for(int i=0;i<Modes.Length;i++)
                Banner(ModeRect(i),i+1,Modes[i],Summaries[i],RouteColor[i],cursor==i);
            Button(ExtraRect(0),"遊び方");
            Button(ExtraRect(1),"オプション");
            return;
        }

        if (page==Page.Custom)
        {
            Fill(Box(0,0,.487f,1),Panel);
            Text(Box(.044f,.052f,.4f,.078f),"飛ぶ順番",.053f,Color.white,true);
            Text(Box(.044f,.136f,.413f,.06f),LevelName+"　　２～５コース",.031f,Frost);
            for(int i=0;i<RacePlan.MaxRounds;i++)
            {
                Rect r=OrderRect(i);
                Fill(r,Tint);
                bool filled=i<order.Count;
                Text(Box(.054f,.225f+.132f*i,.05f,.115f),(i+1).ToString("00"),.032f,filled?RouteColor[order[i]]:Frost,true);
                Text(Box(.11f,.225f+.132f*i,.184f,.115f),filled?Track.Courses[order[i]].name:"--",.035f,Color.white,true);
                if (!filled) continue;
                if (i>0) Button(UpRect(i),"上へ",false,.032f);
                Button(DeleteRect(i),"はずす",false,.032f);
            }
            Text(Box(.044f,.899f,.418f,.06f),order.Count==RacePlan.MaxRounds?"５つまで。入れかえるなら「はずす」":"「上へ」で順番をひとつ早める",.029f,Frost);
            Header("コースを追加");
            CourseList(order.Count<RacePlan.MaxRounds);
            Button(StartRect,order.Count<2?"あと"+(2-order.Count)+"つえらぼう": "機体をえらぶ　　全"+order.Count+"戦",
                true,.039f,order.Count>=2);
            return;
        }

        bool single=CoursePicker, practice=page==Page.Practice;
        Text(Box(.042f,.037f,.422f,.105f),practice?"練習":single?Modes[0]:Modes[3],.078f,Color.white,true);
        Text(Box(.045f,.142f,.427f,.06f),practice?"１機で１周　／　記録・実績の対象外":LevelName+(single?"　　３周":"　　合計点で勝負"),.035f,Frost,true);
        Header(single?"コース選択":"セット選択");
        if (single)
        {
            CourseList(true);
            if (practice)
            {
                Fill(Box(.04f,.713f,.414f,.226f),Navy);
                Text(Box(.057f,.728f,.38f,.077f),"ライバルなし・全24コース",.037f,Color.white,true);
                Text(Box(.057f,.803f,.38f,.053f),"的の破壊、リング、ドリフトを練習",.031f,Frost);
                Text(Box(.057f,.856f,.38f,.053f),"「休む」から何度でもやり直せます",.031f,Frost);
                return;
            }
            Fill(Box(.028f,.467f,.432f,.5f),Panel);
            Text(Box(.04f,.469f,.116f,.045f),"自己ベスト",.027f,Frost,true);
            for (int col=0;col<3;col++)
                Text(Box(.156f+.098f*col,.469f,.092f,.045f),col==0?"タイム":col==1?"１周":"得点",.026f,Frost,false,TextAnchor.MiddleRight);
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
                Text(Box(.548f,y+.017f,.38f,.085f),i==0?"セットＡ　２連戦":"セットＢ　３連戦",.047f,Color.white,true);
                Text(Box(.548f,y+.11f,.39f,.062f),SetNames(i),.031f,Frost);
                Text(Box(.548f,y+.191f,.385f,.061f),"最高得点　"+(score>0?score.ToString("N0")+"点":"--"),.032f,Lemon,true);
            }
            Fill(Box(.04f,.773f,.415f,.162f),Navy);
            Text(Box(.06f,.783f,.386f,.066f),"同じ機体で最後まで飛ぼう",.033f,Color.white);
            Text(Box(.06f,.851f,.386f,.066f),"合計点がいちばん高い人が勝ち",.033f,Frost);
            Text(StartRect,"セットの次は、機体をえらぼう",.032f,Frost,false,TextAnchor.MiddleCenter);
        }
    }

    static string SetNames(int i)
    {
        var names=System.Array.ConvertAll(RacePlan.Sets[i],id=>Track.Courses[id].name);
        return string.Join("  /  ",names);
    }

    void DrawSeries()
    {
        Fill(Box(0,0,.487f,1),Panel);
        Text(Box(.038f,.03f,.417f,.092f),"クラス６連戦",.067f,Color.white,true);
        Text(Box(.04f,.13f,.412f,.074f),LevelName+"　／　６戦の合計点で勝負",.036f,Frost);
        Header("飛ぶ順番");
        for(int i=0;i<Tabs.Length;i++)
        {
            Rect r=SeriesRect(i);
            bool current=i==flight;
            var accent=LevelColors[i];
            Fill(r,current?Highlight:Tint);
            Fill(new Rect(r.x,r.y,Unit*.009f,r.height),accent);
            if(current) Fill(new Rect(r.x,r.yMax-Unit*.007f,r.width,Unit*.007f),Frost);
            Text(Box(.052f,.256f+i*.18f,.212f,.065f),RacePlan.Classes[i],.042f,Color.white,true);
            int record=RaceRecords.Cup((int)RacePlan.ClassMode(i),difficulty);
            Text(Box(.263f,.256f+i*.18f,.17f,.065f),record>0?"最高 "+record.ToString("N0")+"点":"記録なし",.030f,Lemon,false,TextAnchor.MiddleRight);
            Text(Box(.052f,.33f+i*.18f,.379f,.061f),ClassTips[i],.034f,Frost);
        }
        for(int i=0;i<CoursesInClass.Length;i++)
        {
            int id=CoursesInClass[i];
            float y=.17f+i*.104f;
            var r=Box(.524f,y,.437f,.095f);
            Fill(r,Tint);
            Text(Box(.538f,y,.052f,.095f),(i+1).ToString("00"),.036f,RouteColor[id],true);
            previews[id]??=CourseMap.Preview(id);
            GUI.DrawTexture(Box(.58f,y+.004f,.084f,.087f),previews[id],ScaleMode.ScaleToFit);
            Label(Box(.679f,y,.264f,.095f),Track.Courses[id].name,.041f*Fit,TextAnchor.MiddleLeft,Color.white,true,true);
        }
        Button(StartRect,"機体をえらぶ　／　"+RacePlan.Classes[flight],true,.041f);
    }

    void DrawHangar()
    {
        var ship = game.ship;
        var s = ship.spec;
        var gun = s.Weapon;
        bool beam=gun==WeaponSpec.Beam;
        int power=PowerIndex(beam?gun.PowerPerSecond:gun.damage);
        Header("機体選択");
        for(int i=0;i<ShipSpec.All.Length;i++)
        {
            var entry=ShipSpec.All[i];
            var r=CardRect(i);
            bool sel=i==game.selected;
            Fill(r,sel?Highlight:Tint);
            Fill(new Rect(r.x,r.y,r.width*.034f,r.height),entry.color);
            if(sel) Fill(new Rect(r.x,r.yMax-Unit*.006f,r.width,Unit*.006f),Frost);
            Text(new Rect(r.x+r.width*.075f,r.y+r.height*.055f,r.width*.53f,r.height*.44f),entry.name,.037f,Color.white,true);
            Text(new Rect(r.x+r.width*.607f,r.y+r.height*.075f,r.width*.34f,r.height*.41f),entry.Weapon.name,.023f,Frost,false,TextAnchor.MiddleRight);
            Caption(new Rect(r.x+r.width*.075f,r.y+r.height*.51f,r.width*.89f,r.height*.43f),
                entry.role+"・"+entry.Weapon.label,.030f,Color.white);
        }
        string title = setup==Page.Practice ? "練習　"+Track.Courses[course].name :
            setup==Page.Single ? Track.Courses[course].name :
            setup==Page.Series ? RacePlan.Classes[flight]+" ６連戦" :
            setup==Page.Sets ? "セット"+(set==0?"Ａ":"Ｂ")+"　全"+RacePlan.Sets[set].Length+"戦" :
            "自由に組む　全"+order.Count+"戦";
        Button(StartRect,"START　　"+title+(setup==Page.Practice?"　１周":"　／　"+LevelName),true,.039f);

        Fill(details ? Box(0,0,.487f,1) : Box(.031f,.009f,.425f,.211f),Panel);
        Fill(Box(.031f,.009f,.005f,details?.19f:.211f),s.color);
        string speed=Mathf.RoundToInt(ship.maxSpeed*3.6f)+" km/h";
        Text(Box(.048f,.012f,.237f,.089f),s.name,.073f,Color.white,true);
        Text(Box(.28f,.018f,.158f,.08f),details?s.role:"最高速  "+speed,.032f,Frost,true,TextAnchor.MiddleRight);
        if (!details)
        {
            Caption(Box(.048f,.107f,.059f,.05f),"特性",.029f,Frost);
            Caption(Box(.11f,.107f,.332f,.05f),s.traits,.035f,Color.white);
        }
        float weaponY=details?.125f:.161f;
        Caption(Box(.048f,weaponY,.059f,.05f),"武装",.029f,Frost);
        Caption(Box(.11f,weaponY,.332f,.05f),gun.label+"　／　"+WeaponFeature(gun),.033f,Color.white);

        if (details)
        {
            Row(0,"最高速",speed);
            Row(1,"ブースト最高速",Mathf.RoundToInt(ship.boostMaxSpeed*3.6f)+" km/h");
            Row(2,"ブースト・バリア",(ship.maxEnergy/ship.boostDrain).ToString("0.00")+"秒");
            Row(3,beam?"１秒の威力":"１回の最大威力",gun.Pellets>1
                ? $"{PowerIndex(gun.damage/gun.Pellets)} × {gun.Pellets}発" : power.ToString());
            Row(4,"的の破壊（最少）",TargetHits(gun));
            Row(5,beam?"連続照射": "連射速度",beam?$"約{MainCannon.MaxGunEnergy/gun.EnergyPerSecond:0.00}秒":$"毎秒{1f/gun.interval:0.#}回");
            Row(6,"射撃ゲージ消費",beam?$"毎秒{gun.EnergyPerSecond:0.#} / {MainCannon.MaxGunEnergy:0}":$"{gun.energy:0.##} / {MainCannon.MaxGunEnergy:0}");
            Row(7,gun.Missile?"ロック範囲":beam?"照射開始時の補助":"照準補助",$"±{gun.assistCone:0.#}度 ／ {gun.assistRange:0} m");
        }
        if (!details) Fill(Box(.031f,.696f,.269f,.093f),Navy);
        Text(Box(.045f,.695f,.246f,.09f),"機体性能　NOVA-A ＝ 100",.030f,Frost);
        Button(DetailsRect,details?"機体を見る":"くわしく",true,.031f);

        Fill(Box(.031f,.801f,.425f,.171f),Panel);
        Stat(0,"最高速",s.speed);
        Stat(1,"加速",s.accel);
        Stat(2,"旋回",s.handling);
        Stat(3,"耐久",s.armor);
        Stat(4,"エネルギー",s.capacity);
        Stat(5,beam?"威力/秒":"最大威力",power);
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
        int grade = i==5 ? (value>=400?5:value>=320?4:value>=250?3:value>=200?2:1) :
            value>=112 ? 5 : value>101 ? 4 : value>=99 ? 3 : value>=94 ? 2 : 1;
        Text(Box(x,y,.072f,.05f),key,.026f,Frost);
        for(int k=0;k<5;k++) Fill(Box(x+.074f+k*.014f,y+.017f,.0108f,.016f),
            k<grade?(value>=100?Frost:Lemon):new Color(.28f,.38f,.49f,.76f));
        Text(Box(x+.142f,y,.046f,.05f),value.ToString(),.03f,Color.white,false,TextAnchor.MiddleRight);
    }

    static readonly string[] Topics = { "飛ぶ", "チューブ", "ブースト", "ブレーキ", "うつ", "得点" };
    static readonly string[] Keys = { "WASD", "A / D", "SPACE", "SHIFT", "J", "" };
    static readonly string[] Tips = {
        "左側を指で動かして、青い矢印の先に飛ぼう。\n右上の地図で自分の場所がわかるよ。",
        "チューブの中は、左右に動かすと壁にそって回れるよ。\n天井にも加速リングがあるよ。",
        "「GO!」で押すとロケットスタート。金色の輪でも加速！\nバリアと同じエネルギーを使うよ。空になったら満タンまで待とう。",
        "後ろからねらわれたら押してバリア！　時速216kmをこえて\n左右に大きく曲がりながら押すとドリフト。内側の輪で指をはなそう。",
        "右の照準を長押しで連射。ミサイルはロック音が合図。\nWISP-B は長押しでビーム照射。機首で相手を追い続けよう。",
        "的をこわすと"+TargetField.Points+"点。相手を落とすと"+Racer.KnockoutPoints+"点。\n途中のチェックポイントとゴールでも順位に応じて点が入るよ。"
    };

    void DrawGuide()
    {
        if (backdrop!=null) DrawTitleArt();
        Fill(Box(0,0,1,1),Panel);
        Text(Box(.056f,TallMenu?.019f:.04f,.65f,.105f),"遊び方",.061f,Color.white,true);
        Text(TallMenu ? Box(.056f,.1f,.76f,.056f) : Box(.389f,.04f,.421f,.105f),
            "３周して、合計点がいちばん高い人が勝ち",.031f,Lemon,true);
        Button(BackRect,"もどる");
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
                Icon(i==0?3:i==2?1:i==3?2:0,new Vector2(MenuSide+.091f*MenuWidth,(y+.059f)*MenuHeight),Unit*.097f);
            Text(Box(.14f,y+.004f,.128f,.061f),Topics[i],.035f,Lemon,true);
            Text(Box(.14f,y+.06f,.128f,.047f),Keys[i],.025f,Frost);
            Text(Box(.272f,y,.672f,.117f),Tips[i],.032f,Color.white);
        }
    }

    Rect SampleRect(int i) => TallMenu ? Box(.022f+.245f*(i%4),.699f+.095f*(i/4),.222f,.082f)
        : Box(.022f+.086f*i,.835f,.080f,.113f);
    Rect RestoreAudioRect => TallMenu ? Box(.512f,.889f,.455f,.082f) : Box(.886f,.835f,.095f,.113f);

    void DrawAudio()
    {
        for(int i=0;i<SoundFx.Samples.Length;i++)
            Button(SampleRect(i),SoundFx.Samples[i],false,TallMenu?.035f:.031f);
        for(int i=0;i<SoundFx.Channels.Length;i++)
        {
            var row=VolumeRect(i,0);
            row.x=MenuSide+MenuWidth*(TallMenu?.047f:.097f);
            row.width=MenuWidth*.269f;
            Text(row,SoundFx.Channels[i],.049f,Frost,true);
            for(int k=0;k<=4;k++)
                Button(VolumeRect(i,k),k==0?"なし":(25*k)+"%",game.Sound.Level(i)==k,.032f);
        }
        Button(RestoreAudioRect,"音を戻す",false,TallMenu?.035f:.031f);
        Label(Box(.097f,.153f,.799f,.062f),game.Sound.SampleMessage,.03f*Fit,TextAnchor.MiddleLeft,Frost,false,true);
    }

    void DrawPause()
    {
        Fill(Box(0,0,1,1),Navy);
        Rect head=Box(.05f,.083f,.9f,.129f);
        Rect sub=Box(.05f,.208f,.9f,.086f);
        if (confirmExit)
        {
            Text(head,"レースをやめる？",.071f,Color.white,true,TextAnchor.MiddleCenter);
            string warning=game.Practice?"練習を終了してメニューへ":
                game.player.finished && !game.Plan.Counted?"集計中です。今やめると順位や実績が残りません":
                game.ProgressSaved?"次のレースから再開できます":
                game.Plan.Counted?"今回の結果は保存済み":
                game.Plan.Round>0?"直前のレースまで保存済み。今のレースは最初から":
                "今のレースの記録は残りません";
            Text(sub,warning,.034f,Lemon,false,TextAnchor.MiddleCenter);
            Button(PauseItem(0),"やめない",!exitSelected);
            Button(PauseItem(1),"やめてメニューへ",exitSelected);
            return;
        }
        Text(head,"PAUSE",.077f,Color.white,true,TextAnchor.MiddleCenter);
        Text(sub,game.Interrupted || game.Sound.Blocked ? "「レースに戻る」で音も再開" :
            game.Plan.Name+"　　"+game.track.Route.name+(game.Practice?"　１周":"　　"+Levels[(int)game.Plan.difficulty]),.038f,Frost,true,TextAnchor.MiddleCenter);
        Button(PauseItem(0),"レースに戻る",true);
        Button(PauseItem(1),"オプション");
        Button(PauseItem(2),"このレースをやり直す");
        Button(PauseItem(3),"メニューに戻る");
    }

    static readonly float[] CupColumns={0f,.078f,.256f,.422f,.526f,.66f,.79f,.887f,1f};
    static readonly float[] SoloColumns={0f,.09f,.287f,.465f,.57f,.721f,.863f,.863f,1f};
    static readonly string[] Headings={"得点順","機体","着順・得点","通過点","的","撃墜","今回","合計"};

    void DrawResults()
    {
        if (game.Practice) { DrawPracticeResults(); return; }
        var p=game.Plan;
        bool cup=p.Count>1;
        var columns=cup ? CupColumns : SoloColumns;
        var rank=game.SeriesRanking();
        int mine=rank.IndexOf(game.player)+1;
        string title = !p.Counted ? "集計中" : cup && !p.HasNext ? "最終結果" :
            cup ? "ここまでの順位" : "レース結果";
        Fill(Box(0,0,1,1),new Color(.009f,.035f,.091f,.89f));
        Text(Box(.053f,.012f,.289f,.08f),title,.054f,Color.white,true);
        int place=game.ScorePlace;
        if (p.Counted && place<=3)
        {
            int medal=4-place;
            Text(Box(.354f,.02f,.205f,.069f),"今回　"+MedalName(medal)+"メダル",.036f,MedalColor(medal),true);
        }
        Label(Box(.053f,.09f,.525f,.054f),p.Name+"   /   "+game.track.Route.name+
            (cup ? "　"+(p.Round+1)+" / "+p.Count+"戦" : "")+"　　"+Levels[(int)p.difficulty],
            .029f*Fit,TextAnchor.MiddleLeft,Frost,false,true);
        Text(Box(.592f,.019f,.355f,.08f),mine+"位　"+p.Points(game.player).ToString("N0")+"点",
            .054f,Lemon,true,TextAnchor.MiddleRight);
        if (game.NewRecord) Text(Box(.64f,.093f,.307f,.045f),"自己ベスト！",.031f,Frost,true,TextAnchor.MiddleRight);
        else if (cup && p.HasNext)
            Text(Box(.58f,.093f,.366f,.045f),(game.ProgressSaved?"保存済み　":"")+"次は　"+Track.Courses[p.NextCourse].name,.029f,Frost,true,TextAnchor.MiddleRight);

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
                    0 => (i+1)+"位",
                    1 => (me?"自分  ":"")+racer.ship.spec.name,
                    2 => racer.finished?racer.finishPos+"位  +"+racer.finishBonus.ToString("N0"):"--",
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
            $"ゴール順位点　1位 {finish[0]:N0}点 ～ 8位 {finish[7]:N0}点　　的1個 {TargetField.Points}点　　撃墜1機 {Racer.KnockoutPoints}点",.028f,Frost);
        if (game.NewAwards!=0)
        {
            int n=0, first=-1;
            for(int i=0;i<FlightLog.Awards.Length;i++) if (NewAward(i)) { if (first<0) first=i; n++; }
            Button(AwardRect,$"実績 {n}件　{FlightLog.Awards[first].name}　›",true,.033f);
            Text(Box(.054f,.944f,.416f,.047f),"タイム "+LapTime(game.raceTime)+"　最速の１周 "+LapTime(game.bestLap),.027f,Frost);
        }
        else for (int i=0;i<2;i++)
        {
            float x=.055f+i*.212f;
            Text(Box(x,.821f,.196f,.046f),i==0?"タイム":"最速の１周",.027f,Frost);
            float time=i==0?game.raceTime:game.bestLap;
            Text(Box(x,.864f,.196f,.076f),time>0?LapTime(time):"--",.047f,Color.white,true);
        }
        Button(HomeRect,"メニューへ");
        Button(ContinueRect,!p.Counted?"集計中…":p.HasNext?"次のレースへ":cup?"もう一度はじめる":"もう一度",true,.042f,p.Counted);
    }
}
