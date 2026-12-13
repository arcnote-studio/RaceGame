using System.Collections.Generic;
using UnityEngine;

// 機体とコース順を確定した後だけ生成。集計はグリッドの並びに依存しない。
public sealed class RacePlan
{
    public enum Mode { Single, CupA, CupB, Custom }
    public const int MaxRounds = 5;
    public static readonly string[] Names = { "SINGLE RACE", "SET A", "SET B", "CUSTOM CUP" };
    public static readonly int[][] Sets = { new[]{0, 1}, new[]{1, 0, 2} };

    readonly int[] route;
    readonly int[] completedPoints = new int[GameBootstrap.ShipCount];
    readonly int[] places = new int[GameBootstrap.ShipCount];
    public readonly Mode mode;
    public readonly int shipIndex;
    public int Round { get; private set; }
    public bool Counted { get; private set; }
    public int Count => route.Length;
    public int Course => route[Round];
    public int NextCourse => route[Round + 1];
    public bool HasNext => Round + 1 < Count;
    public string Name => Names[(int)mode];
    public float CpuSpeed => mode == Mode.CupA ? .965f : mode == Mode.CupB ? 1.022f : 1f;
    public float CpuActivity => mode == Mode.CupA ? .76f : mode == Mode.CupB ? 1.15f : 1f;

    public RacePlan(Mode mode, int ship, params int[] courses)
    {
        this.mode = mode;
        shipIndex = ship;
        route = mode == Mode.CupA ? Sets[0] : mode == Mode.CupB ? Sets[1] : (int[])courses.Clone();
    }

    public RacePlan Replay() => new RacePlan(mode, shipIndex, route);

    public void Complete(List<Racer> racers)
    {
        if (Counted || racers.Count != GameBootstrap.ShipCount || racers.Exists(r => !r.finished)) return;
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
    static string Key(int course) => "solo." + course;
    public static float Time(int course) => PlayerPrefs.GetFloat(Key(course) + ".time", 0);
    public static float Lap(int course) => PlayerPrefs.GetFloat(Key(course) + ".lap", 0);
    public static int Score(int course) => PlayerPrefs.GetInt(Key(course) + ".score", 0);
    public static int Cup(int set) => PlayerPrefs.GetInt("cup." + set, 0);

    public static bool Save(RacePlan plan, float time, float lap, int score)
    {
        if (plan.mode == RacePlan.Mode.Custom) return false;
        bool improved = false;
        if (plan.mode == RacePlan.Mode.Single)
        {
            int c = plan.Course;
            if (time > 0 && (Time(c) <= 0 || time < Time(c))) { PlayerPrefs.SetFloat(Key(c) + ".time", time); improved = true; }
            if (lap > 0 && (Lap(c) <= 0 || lap < Lap(c))) { PlayerPrefs.SetFloat(Key(c) + ".lap", lap); improved = true; }
            if (score > Score(c)) { PlayerPrefs.SetInt(Key(c) + ".score", score); improved = true; }
        }
        else if (!plan.HasNext && score > Cup((int)plan.mode))
        {
            PlayerPrefs.SetInt("cup." + (int)plan.mode, score);
            improved = true;
        }
        if (improved) PlayerPrefs.Save();
        return improved;
    }
}
