using System.Collections.Generic;
using UnityEngine;
using Mode=RacePlan.Mode;

public partial class RaceHUD
{
    readonly List<RacePlan> saves=new();
    RacePlan replacement, previousRun;
    bool bookOpen;
    int bookTab, group, awardPage;
    const int AwardsPerPage = 6;
    int AwardPages(int genre) => (FlightLog.GroupSize(genre)+AwardsPerPage-1)/AwardsPerPage;
    Rect GenreButton(int genre)
    {
        float step=.906f/FlightLog.Groups.Length;
        return Box(.049f+genre*step,.25f,step-.004f,.088f);
    }
    RaceDifficulty bookLevel;

    Rect PracticeRect => Box(.04f,.83f,.193f,.112f);
    Rect LogRect => Box(.246f,.83f,.207f,.112f);
    Rect ResumeRect => Box(.04f,.685f,.413f,.117f);
    Rect SaveRect(int i) => Box(.051f,.163f+i*.101f,.898f,.096f);
    Rect AwardRect => Box(.29f,.009f,.294f,.093f);
    Rect LogTab(int i) => Box(.049f+i*.201f,.145f,.192f,.089f);
    Rect LogLevel => Box(.687f,.145f,.264f,.089f);
    Rect GroupButton(int i) => Box(i==0?.049f:.792f,.858f,.158f,.098f);

    void ReadSaves()
    {
        saves.Clear();
        for (int i=(int)Mode.CupA;i<=(int)Mode.Master;i++)
        {
            var plan=RacePlan.LoadProgress((Mode)i);
            if (plan!=null) saves.Add(plan);
        }
    }

    void DrawHomeExtras()
    {
        if (saves.Count>0)
            Button(ResumeRect,"連戦の続き　"+saves.Count+"件",false,.039f);
        Button(PracticeRect,"練習　１周",false,.036f);
        Button(LogRect,"記録・実績",false,.036f);
    }

    void HandleSaves()
    {
        if (page==Page.Replace)
        {
            if (Hit(BackRect)) { Open(Page.Hangar); return; }
            if (Hit(PauseItem(1))) game.Begin(previousRun);
            else if (Hit(PauseItem(2))) game.Begin(replacement);
            return;
        }
        if (Hit(BackRect) || saves.Count==0) { Open(Page.Home); return; }
        for(int i=0;i<saves.Count;i++)
            if (Hit(SaveRect(i))) { game.Begin(saves[i]); return; }
    }

    void DrawSaves()
    {
        Fill(Box(0,0,1,1),Panel);
        Button(BackRect,"もどる");
        if (page==Page.Replace)
        {
            var old=previousRun;
            Text(Box(.068f,.12f,.864f,.098f),"前回の続きから始めますか？",.054f,Color.white,true,TextAnchor.MiddleCenter);
            Text(Box(.078f,.246f,.844f,.084f),
                $"{old.Name}　{Levels[(int)old.difficulty]}　{ShipSpec.All[old.shipIndex].name}　次は第{old.Round+1}戦　{old.SavedPoints:N0}点",
                .037f,Frost,false,TextAnchor.MiddleCenter);
            Button(PauseItem(1),"続きから",true,.041f);
            Button(PauseItem(2),"新しく始める",false,.041f);
            Text(Box(.064f,.783f,.872f,.073f),"新しく始めると、第１戦の終了時に上書きされます",.031f,Lemon,false,TextAnchor.MiddleCenter);
            return;
        }
        Text(Box(.056f,.031f,.36f,.099f),"連戦の続き",.06f,Color.white,true);
        for(int i=0;i<saves.Count;i++)
        {
            var p=saves[i];
            float y=SaveRect(i).y/MenuHeight;
            var ship=ShipSpec.All[p.shipIndex];
            Fill(SaveRect(i),menuHeld && SaveRect(i).Contains(menuOrigin)?Highlight:Tint);
            Fill(Box(.051f,y,.005f,.096f),ship.color);
            Text(Box(.067f,y,.158f,.096f),p.Name,.032f,Color.white,true);
            Text(Box(.226f,y,.122f,.096f),Levels[(int)p.difficulty],.030f,Frost);
            Text(Box(.352f,y,.112f,.096f),ship.name,.032f,Color.white,true);
            Text(Box(.47f,y,.106f,.096f),$"第{p.Round+1} / {p.Count}戦",.031f,Lemon);
            Label(Box(.592f,y,.196f,.096f),Track.Courses[p.Course].name,.034f*Fit,TextAnchor.MiddleLeft,Color.white,true,true);
            Text(Box(.796f,y,.132f,.096f),p.SavedPoints.ToString("N0")+"点",.035f,Lemon,true,TextAnchor.MiddleRight);
        }
    }

    void OpenBook(int tab)
    {
        bookOpen=true;
        bookLevel=game.Plan?.difficulty??difficulty;
        bookTab=tab;
        group=awardPage=0;
        if (tab==2 && game.NewAwards!=0)
            for(int i=0;i<FlightLog.Awards.Length;i++)
                if (NewAward(i))
                {
                    group=FlightLog.Awards[i].group;
                    awardPage=(i-FlightLog.GroupStart[group])/AwardsPerPage;
                    break;
                }
        game.Sound.Click();
    }

    bool NewAward(int i) => (game.NewAwards & (1L<<i))!=0;
    int GroupCount => bookTab==2 ? FlightLog.Groups.Length : bookTab==0 ? RacePlan.Classes.Length : 1;
    void HandleBook()
    {
        if (Hit(BackRect)) {bookOpen=false; game.Sound.Click(); return;}
        int tab=bookTab;
        for (int i=0;i<3;i++) if (Hit(LogTab(i))) tab=i;
        if (tab!=bookTab) { bookTab=tab; group=awardPage=0; game.Sound.Click(); return; }
        if (bookTab==2)
            for (int i=0;i<GroupCount;i++)
                if (Hit(GenreButton(i))) { group=i; awardPage=0; game.Sound.Click(); return; }
        if (bookTab!=2 && Hit(LogLevel))
        {
            bookLevel=(RaceDifficulty)(((int)bookLevel+1)%Levels.Length);
            game.Sound.Click();
        }
        int delta=Hit(GroupButton(0))?-1:Hit(GroupButton(1))?1:0;
        if (GroupCount<=1 || delta==0) return;
        if (bookTab==2 && awardPage+delta>=0 && awardPage+delta<AwardPages(group))
            awardPage+=delta;
        else
        {
            group=(group+delta+GroupCount)%GroupCount;
            awardPage=bookTab==2 && delta<0 ? AwardPages(group)-1 : 0;
        }
        game.Sound.Click();
    }

    static string MedalName(int medal) => medal==3?"金":medal==2?"銀":medal==1?"銅":"―";
    static Color MedalColor(int medal) => medal==3?Lemon:medal==2?new Color(.81f,.9f,1):medal==1?new Color(1,.65f,.41f):Frost;

    void DrawBook()
    {
        Fill(Box(0,0,1,1),Panel);
        Text(Box(.05f,.015f,.456f,.115f),"記録・実績",.059f,Color.white,true);
        Text(Box(.48f,.02f,.319f,.10f),$"達成　{FlightLog.EarnedCount} / {FlightLog.Awards.Length}",.043f,Lemon,true,TextAnchor.MiddleRight);
        Button(BackRect,"もどる");
        Button(LogTab(0),"コース別",bookTab==0);
        Button(LogTab(1),"機体別",bookTab==1);
        Button(LogTab(2),"実績",bookTab==2);
        if (bookTab==2)
        {
            Text(LogLevel,FlightRewards.Progress(FlightLog.EarnedCount),.031f,Frost,true,TextAnchor.MiddleRight);
            DrawAwards();
        }
        else
        {
            Button(LogLevel,"難易度　"+Levels[(int)bookLevel]+"　›",false,.032f);
            if (bookTab==0) DrawCourseScores();
            else DrawShipScores();
        }
        if (GroupCount>1)
        {
            Button(GroupButton(0),"前へ");
            Button(GroupButton(1),"次へ");
            string caption;
            if (bookTab==2)
            {
                int count=0;
                for(int i=FlightLog.GroupStart[group];i<FlightLog.GroupStart[group+1];i++)
                    if (FlightLog.Earned(i)) count++;
                caption=$"{FlightLog.Groups[group]}　達成 {count} / {FlightLog.GroupSize(group)}";
                if (AwardPages(group)>1) caption+=$"　（{awardPage+1} / {AwardPages(group)}）";
            }
            else caption=RacePlan.Classes[group]+"　"+(group+1)+" / "+GroupCount;
            Text(Box(.215f,.858f,.57f,.098f),caption,.037f,Frost,true,TextAnchor.MiddleCenter);
        }
    }

    void DrawCourseScores()
    {
        Text(Box(.058f,.242f,.432f,.064f),"得点順位　　１位 金　／　２位 銀　／　３位 銅",.029f,Frost);
        // 旧セットの最高得点は記録がある場合だけ、難易度別に残す。
        for (int i=0;i<2;i++)
        {
            int mode=(int)Mode.CupA+i;
            int score=RaceRecords.Cup(mode,bookLevel);
            if (score>0) Text(Box(.49f+.23f*i,.242f,.218f,.064f),$"{RacePlan.Names[mode]}　{score:N0}点",.029f,Lemon,false,TextAnchor.MiddleRight);
        }
        for(int row=0;row<RacePlan.Flights[group].Length;row++)
        {
            int id=RacePlan.Flights[group][row];
            int pts=FlightLog.BestScore(id,bookLevel), medal=FlightLog.Medal(id,bookLevel);
            float y=.311f+row*.088f;
            Fill(Box(.049f,y,.902f,.081f),Tint);
            Fill(Box(.049f,y,.005f,.081f),RouteColor[id]);
            Text(Box(.066f,y,.069f,.081f),$"{group+1}-{row+1}",.032f,RouteColor[id],true);
            Text(Box(.14f,y,.34f,.081f),Track.Courses[id].name,.037f,Color.white,true);
            Text(Box(.49f,y,.118f,.081f),MedalName(medal),.036f,MedalColor(medal),true,TextAnchor.MiddleCenter);
            Text(Box(.639f,y,.288f,.081f),pts>0?$"最高　{pts:N0}点":"記録なし",.035f,pts>0?Lemon:Frost,false,TextAnchor.MiddleRight);
        }
    }

    void DrawShipScores()
    {
        Text(Box(.054f,.238f,.898f,.069f),"１レースの最高得点",.031f,Frost);
        for(int i=0;i<ShipSpec.All.Length;i++)
        {
            var s=ShipSpec.All[i];
            float x=.049f+.46f*(i%2), y=.321f+i/2*.141f;
            int pts=FlightLog.ShipScore(i,bookLevel);
            Fill(Box(x,y,.442f,.124f),Tint);
            Fill(Box(x,y,.006f,.124f),s.color);
            Text(Box(x+.021f,y,.191f,.124f),s.name,.044f,Color.white,true);
            Text(Box(x+.222f,y,.196f,.124f),pts>0?$"{pts:N0}点":"記録なし",.038f,pts>0?Lemon:Frost,false,TextAnchor.MiddleRight);
        }
    }

    void DrawAwards()
    {
        for (int genre=0;genre<GroupCount;genre++)
            Button(GenreButton(genre),FlightLog.Groups[genre],genre==group,.031f);
        int first=FlightLog.GroupStart[group]+awardPage*AwardsPerPage;
        for (int row=0;row<AwardsPerPage;row++)
        {
            int i=first+row;
            if(i>=FlightLog.GroupStart[group+1]) break;
            var item=FlightLog.Awards[i];
            int progress=FlightLog.Value(i);
            bool earned=FlightLog.Earned(i);
            float y=.352f+row*.082f;
            Color color=earned?Lemon:Frost;
            Fill(Box(.049f,y,.902f,.076f),earned?new Color(.055f,.26f,.35f,.88f):Tint);
            Fill(Box(.049f,y,.005f,.076f),earned?Lemon:new Color(.17f,.39f,.54f));
            Text(Box(.067f,y,.208f,.076f),item.name,.034f,color,true);
            Text(Box(.283f,y,.439f,.076f),item.condition,.0305f,Color.white);
            string count=earned ? (NewAward(i)?"新しく達成":"達成") : item.goal==1?"未達成":$"{progress:N0} / {item.goal:N0}";
            Text(Box(.724f,y,.205f,.071f),count,.030f,color,true,TextAnchor.MiddleRight);
            if (!earned && item.goal>1)
            {
                Fill(Box(.742f,y+.061f,.185f,.006f),Panel);
                if (progress>0) Fill(Box(.742f,y+.061f,.185f*progress/item.goal,.006f),Frost);
            }
        }
    }

    void DrawPracticeResults()
    {
        Fill(Box(0,0,1,1),Panel);
        Text(Box(.054f,.065f,.44f,.116f),"練習結果",.073f,Color.white,true);
        Text(Box(.51f,.08f,.433f,.081f),game.track.Route.name,.054f,Frost,true,TextAnchor.MiddleRight);
        Text(Box(.06f,.204f,.88f,.15f),LapTime(game.raceTime),.119f,Lemon,true,TextAnchor.MiddleCenter);
        void StatLine(int i,string title,string value)
        {
            float x=.2065f+.303f*i;
            Fill(Box(x,.417f,.283f,.226f),Tint);
            Text(Box(x,.429f,.283f,.083f),title,.034f,Frost,false,TextAnchor.MiddleCenter);
            Text(Box(x,.51f,.283f,.112f),value,.062f,Color.white,true,TextAnchor.MiddleCenter);
        }
        StatLine(0,"的の破壊",game.player.targetsDestroyed+"個");
        StatLine(1,"加速リング",game.ship.GatePasses+"回");
        Button(HomeRect,"メニューへ");
        Button(ContinueRect,"もう一度練習",true,.04f);
    }
}
