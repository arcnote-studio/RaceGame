using System.Collections.Generic;
using UnityEngine;

public enum RaceDifficulty { Easy, Normal, Hard, VeryHard }

// 機体性能を変えず、CPUの操縦と狙い方を調整する。距離補正は前後で別々に制限する。
public readonly struct CpuSettings
{
    public readonly string name;
    public readonly float response, spread, activity;
    public readonly int rocketPercent;
    public readonly float boostRest, gateLook;
    public readonly float targetLookDot, targetReaction;
    readonly float slowAhead, boostBehind;

    CpuSettings(string name, float response, float spread, float activity, float slowAhead, float boostBehind,
        int rocketPercent, float boostRest, float gateLook, float targetDegrees, float targetReaction)
    {
        this.name=name;
        this.response=response;
        this.spread=spread;
        this.activity=activity;
        this.slowAhead=slowAhead;
        this.boostBehind=boostBehind;
        this.rocketPercent=rocketPercent;
        this.boostRest=boostRest;
        this.gateLook=gateLook;
        targetLookDot=Mathf.Cos(targetDegrees*Mathf.Deg2Rad);
        this.targetReaction=targetReaction;
    }

    public static readonly CpuSettings[] Levels = {
        //                 操舵   ぶれ   頻度    先行時減速  後方時加速  GO成功％  休止秒  リング先読みm  的の探索角度 反応秒
        new("EASY",       .86f, 1.30f,  .82f,    .10f,       .04f,        0,    6.2f,    175,      4,  .24f),
        new("NORMAL",    1.00f, 1.00f, 1.00f,    .07f,       .07f,       30,    5.0f,    245,      8,  .10f),
        new("HARD",      1.08f,  .84f, 1.08f,    .035f,      .035f,      50,    3.6f,    315,     12,  .06f),
        new("VERY HARD", 1.16f,  .68f, 1.16f,    0,          0,          90,    2.1f,    385,     16,  .02f)
    };

    public float GapFactor(float gap)
    {
        // NORMAL は従来の1 mあたり0.015%、約467 mで上限。
        float weight=Mathf.Clamp(gap*(.00015f/.07f),-1f,1f);
        return 1f + weight * (gap>0 ? boostBehind : slowAhead);
    }
}

// 機体とコース順を確定した後だけ生成。集計はグリッドの並びに依存しない。
public sealed partial class RacePlan
{
    // 先頭4モードの値は保存済みの記録と互換。クラス別の連戦は独立して記録する。
    public enum Mode { Single, CupA, CupB, Custom, Cruise, Slalom, Technical, Extreme, Practice, Master }
    public static readonly int[][] Flights = {
        new[]{0,1,8,11,13,14}, new[]{2,6,4,3,15,16},
        new[]{7,9,17,18,19,20}, new[]{5,10,12,21,22,23},
        new[]{Track.Split,Track.Driver,Track.Prism,Track.Infinity,Track.Dunes,Track.Night}
    };
    public static readonly string[] Classes={"クルーズ","スラローム","テクニカル","エクストリーム","マスター"};
    // Practice の既存IDを含め保存番号を変えない。
    public const int MasterClassIndex=4;
    public static Mode ClassMode(int index) => index==MasterClassIndex ? Mode.Master : (Mode)((int)Mode.Cruise+index);
    public int ClassIndex => mode==Mode.Master ? MasterClassIndex : (int)mode-(int)Mode.Cruise;
    public const int MaxRounds = 5;
    public static readonly string[] Names = { "シングル", "セットＡ", "セットＢ", "カスタムレース" };
    public static readonly int[][] Sets = { new[]{0, 1}, new[]{1, 0, 2} };

    readonly int[] route;
    readonly int[] completedPoints = new int[GameBootstrap.ShipCount];
    readonly int[] places = new int[GameBootstrap.ShipCount];
    public readonly Mode mode;
    public readonly int shipIndex;
    public readonly RaceDifficulty difficulty;
    public CpuSettings Cpu => CpuSettings.Levels[(int)difficulty];
    public int Round { get; private set; }
    public bool Counted { get; private set; }
    public int Count => route.Length;
    public int Course => route[Round];
    public int NextCourse => route[Round + 1];
    public bool HasNext => Round + 1 < Count;
    public bool Practice => mode==Mode.Practice;
    public bool ClassSeries => mode==Mode.Master || (int)mode>=(int)Mode.Cruise && (int)mode<=(int)Mode.Extreme;
    public string Name => Practice ? "練習" : ClassSeries ? Classes[ClassIndex] : Names[(int)mode];
    public RacePlan(Mode mode, int ship, RaceDifficulty difficulty, params int[] courses)
    {
        this.mode = mode;
        this.difficulty = difficulty;
        shipIndex = ship;
        var stages = ClassSeries ? Flights[ClassIndex] :
            mode == Mode.CupA ? Sets[0] : mode == Mode.CupB ? Sets[1] : courses;
        route = (int[])stages.Clone();
    }

    public RacePlan Replay() => new RacePlan(mode, shipIndex, difficulty, route);

    public void Complete(List<Racer> racers)
    {
        if (Counted || racers.Count != (Practice ? 1 : GameBootstrap.ShipCount) || racers.Exists(r => !r.finished)) return;
        foreach (var r in racers)
        {
            int id = (int)r.ship.spec.hull;
            completedPoints[id] += r.Score;
            places[id] += r.finishPos;
        }
        Counted = true;
    }

    public bool Advance()
    {
        if (!Counted || !HasNext) return false;
        Round++;
        Counted = false;
        return true;
    }

    public int Points(Racer r) => completedPoints[(int)r.ship.spec.hull] + (Counted ? 0 : r.Score);
    int Places(Racer r) => places[(int)r.ship.spec.hull] + (Counted ? 0 : r.position);

    // 同点は着順の合計、それも同じなら直近の着順で決める。
    public int Compare(Racer a, Racer b)
    {
        int byPoints = Points(b).CompareTo(Points(a));
        if (byPoints != 0) return byPoints;
        int byPlace = Places(a).CompareTo(Places(b));
        return byPlace != 0 ? byPlace : a.position.CompareTo(b.position);
    }
}

public static class RaceRecords
{
    // 以前のセーブ先はシングルのNORMAL、セットAのEASY、セットBのHARDでそのまま読む。
    static string Key(int course, RaceDifficulty level) => "solo." + course +
        (level == RaceDifficulty.Normal ? "" : ".level." + (int)level);
    static string CupKey(int set, RaceDifficulty level)
    {
        if(set >= (int)RacePlan.Mode.Cruise) return "class."+set+".level."+(int)level;
        var previous = set == (int)RacePlan.Mode.CupA ? RaceDifficulty.Easy : RaceDifficulty.Hard;
        return "cup." + set + (level == previous ? "" : ".level." + (int)level);
    }
    public static float Time(int course, RaceDifficulty level) => PlayerPrefs.GetFloat(Key(course,level) + ".time", 0);
    public static float Lap(int course, RaceDifficulty level) => PlayerPrefs.GetFloat(Key(course,level) + ".lap", 0);
    public static int Score(int course, RaceDifficulty level) => PlayerPrefs.GetInt(Key(course,level) + ".score", 0);
    public static int Cup(int set, RaceDifficulty level) => PlayerPrefs.GetInt(CupKey(set,level), 0);

    public static bool Save(RacePlan plan, float time, float lap, int score)
    {
        if (plan.Practice || plan.mode == RacePlan.Mode.Custom) return false;
        bool improved = false;
        var level = plan.difficulty;
        if (plan.mode == RacePlan.Mode.Single)
        {
            int c = plan.Course;
            string key = Key(c,level);
            if (time > 0 && (Time(c,level) <= 0 || time < Time(c,level))) { PlayerPrefs.SetFloat(key + ".time", time); improved = true; }
            if (lap > 0 && (Lap(c,level) <= 0 || lap < Lap(c,level))) { PlayerPrefs.SetFloat(key + ".lap", lap); improved = true; }
            if (score > Score(c,level)) { PlayerPrefs.SetInt(key + ".score", score); improved = true; }
        }
        else if (!plan.HasNext && score > Cup((int)plan.mode,level))
        {
            PlayerPrefs.SetInt(CupKey((int)plan.mode,level), score);
            improved = true;
        }
        if (improved) PlayerPrefs.Save();
        return improved;
    }
}
