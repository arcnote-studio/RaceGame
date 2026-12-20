using System;
using UnityEngine;

// 各クラス・セット・自由編成ごとに、結果が確定した次のレースの開始位置を1件保存する。
public sealed partial class RacePlan
{
    [Serializable]
    sealed class SaveData
    {
        public int version, next, pilot, level;
        public int[] courses, points, finishes;
    }

    static string Slot(Mode kind) => "series.continue."+(int)kind;
    public int SavedPoints => completedPoints[shipIndex];

    // 次のレースへ進む前でも復元できる。現在のレースのやり直しで二重加算しない。
    public void SaveProgress()
    {
        if (!Counted || Count<2) return;
        if (!HasNext) PlayerPrefs.DeleteKey(Slot(mode));
        else
        {
            var data=new SaveData {
                version=1, next=Round+1, pilot=shipIndex, level=(int)difficulty,
                courses=route, points=completedPoints, finishes=places
            };
            PlayerPrefs.SetString(Slot(mode),JsonUtility.ToJson(data));
        }
        PlayerPrefs.Save();
    }

    public static RacePlan LoadProgress(Mode mode)
    {
        if ((int)mode<(int)Mode.CupA || mode==Mode.Practice || (int)mode>(int)Mode.Master) return null;
        string json=PlayerPrefs.GetString(Slot(mode),"");
        if (string.IsNullOrEmpty(json)) return null;
        SaveData data;
        try { data=JsonUtility.FromJson<SaveData>(json); }
        catch (ArgumentException) { return null; }
        const int n=GameBootstrap.ShipCount;
        if (data==null || data.version!=1 || data.pilot<0 || data.pilot>=n ||
            data.level<0 || data.level>=CpuSettings.Levels.Length ||
            data.courses==null || data.courses.Length<2 || data.courses.Length>6 ||
            (mode==Mode.Custom && data.courses.Length>MaxRounds) ||
            data.next<1 || data.next>=data.courses.Length ||
            data.points?.Length!=n || data.finishes?.Length!=n) return null;
        var plan=new RacePlan(mode,data.pilot,(RaceDifficulty)data.level,data.courses);
        // 旧マスターの途中セーブも既存区間を照合し、追加コースへ進める。
        bool oldMaster=mode==Mode.Master && (data.courses.Length is 4 or 5) && plan.Count==6;
        if (!oldMaster && plan.Count!=data.courses.Length) return null;
        for (int i=0;i<data.courses.Length;i++)
            if (plan.route[i]!=data.courses[i] || plan.route[i]<0 || plan.route[i]>=Track.Courses.Length)
                return null;
        int total=0;
        for (int i=0;i<n;i++)
        {
            if (data.points[i]<0 || data.points[i]>data.next*1000000 ||
                data.finishes[i]<data.next || data.finishes[i]>data.next*n) return null;
            total+=data.finishes[i];
        }
        if (total!=data.next*n*(n+1)/2) return null;
        plan.Round=data.next;
        data.points.CopyTo(plan.completedPoints,0);
        data.finishes.CopyTo(plan.places,0);
        return plan;
    }
}
