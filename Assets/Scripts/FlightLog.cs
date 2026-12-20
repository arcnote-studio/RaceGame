using System;
using UnityEngine;

// レースの点数とは別に、達成した条件とコース・機体の個人記録を端末に残す。
public static class FlightLog
{
    public readonly struct Award
    {
        public readonly string name, condition;
        public readonly int goal;
        public Award(string name,string condition,int goal=1)
        {
            this.name=name; this.condition=condition; this.goal=goal;
        }
    }

    public static readonly string[] Groups={"飛行","順位","得点","射撃","操縦","連戦","マスター","チャレンジ","最高難度"};
    public const int PerGroup=6;
    // 保存済みの番号と対応するので並べ替えない。
    public static readonly Award[] Awards={
        new("初フライト","初めて完走"),
        new("常連パイロット","通算10レース完走",10),
        new("空のベテラン","通算50レース完走",50),
        new("遠征隊","6コースを完走",6),
        new("世界一周","24コースを完走",24),
        new("乗りこなし","全8機で完走",8),

        new("表彰台","得点3位以内"),
        new("得点王","得点1位"),
        new("一番乗り","走行1位でゴール"),
        new("二冠","走行・得点ともに1位"),
        new("逆転勝利","走行2位以下で得点1位"),
        new("大逆転","着順より得点順位が3つ以上上",3),

        new("好スタート","1レースで8,000点",8000),
        new("高得点","1レースで12,000点",12000),
        new("スコアマスター","1レースで16,000点",16000),
        new("十万点突破","通算100,000点",100000),
        new("オールラウンダー","4機でそれぞれ10,000点",4),
        new("メダルコレクター","24コースでメダル獲得",24),

        new("最初の一撃","的を1個破壊"),
        new("狙い撃ち","1レースで的を10個破壊",10),
        new("百個突破","通算で的を100個破壊",100),
        new("初撃墜","ライバルを1機撃墜"),
        new("ハットトリック","1レースで3機撃墜",3),
        new("エース","通算で20機撃墜",20),

        new("発進成功","ロケットスタートに成功"),
        new("リング収集","1レースで加速リングを10回通過",10),
        new("連続加速","加速リングを3連続で通過",3),
        new("切り返し","ドリフト後の加速に成功"),
        new("イン攻め","カーブ内側の加速リングを通過"),
        new("鉄壁","後方バリアで攻撃を防ぐ"),

        new("クルーズ制覇","クルーズ6連戦を完走"),
        new("スラローム制覇","スラローム6連戦を完走"),
        new("テクニカル制覇","テクニカル6連戦を完走"),
        new("極限飛行","エクストリーム6連戦を完走"),
        new("４クラス完走","４つの６連戦を完走",4),
        new("総合チャンピオン","クラス連戦で総合1位"),
        new("マスター制覇","マスター6連戦を完走"),
        new("全コース踏破","全30コースを完走",30),
        new("宝石ハンター","PRISM SEAで的の得点6,000点",6000),
        new("マスター王者","マスター6連戦で総合1位"),
        new("岩穴の達人","DUNE ARCHの1戦で岩穴のリングを12回通過",12),
        new("壁を駆ける","INFINITY TUBEの1戦で加速リングを40回通過",40),

        new("五百個突破","通算で的を500個破壊",500),
        new("機体マスター","全8機でそれぞれ15,000点",8),
        new("整備いらず","回復リングの満タンボーナスを1レースで3回獲得",3),
        new("攻防一体","1レースで3機撃墜し、後方バリアで3回防ぐ"),
        new("無事帰還","HARD以上で撃墜されずに得点1位"),
        new("伏兵","HARD以上で4着以下から得点1位"),

        new("限界突破","VERY HARDのマスター6連戦で総合1位"),
        new("全空域制覇","VERY HARDで全30コースの金メダルを獲得",30)
    };

    const string Key="flight.log.1";
    [Serializable]
    sealed class Data
    {
        public int[] scores, medals, ships, values;
    }
    static Data data;
    static int Levels => CpuSettings.Levels.Length;
    static int Index(int id,RaceDifficulty difficulty) => id*Levels+(int)difficulty;
    public static int Value(int i) => data.values[i];
    public static bool Earned(int i) => Value(i)>=Awards[i].goal;
    public static int EarnedCount { get; private set; }
    public static int BestScore(int course,RaceDifficulty level) => data.scores[Index(course,level)];
    // 1=銅、2=銀、3=金。確定した1レースごとの得点順位が基準。
    public static int Medal(int course,RaceDifficulty level) => data.medals[Index(course,level)];
    public static int ShipScore(int ship,RaceDifficulty level) => data.ships[Index(ship,level)];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => data=null;

    public static void Load()
    {
        if (data!=null) return;
        var json=PlayerPrefs.GetString(Key,"");
        if (json.Length>0)
        {
            try { data=JsonUtility.FromJson<Data>(json); }
            catch (ArgumentException) { data=null; }
        }
        data??=new Data();
        // 追加前に獲得した全コース実績と、解放済みの報酬を維持する。
        int oldCount=(data.scores?.Length??0)/Levels;
        if((oldCount is 28 or 29) && data.values?.Length>37 && data.values[37]>=oldCount)
            data.values[37]=Awards[37].goal;
        if(oldCount==29 && data.values?.Length>49 && data.values[49]>=29)
            data.values[49]=Awards[49].goal;
        Array.Resize(ref data.scores,Track.Courses.Length*Levels);
        Array.Resize(ref data.medals,data.scores.Length);
        Array.Resize(ref data.ships,ShipSpec.All.Length*Levels);
        Array.Resize(ref data.values,Awards.Length);
        // 旧版で保存できた通算破壊数は100個まで。新しい累計にも引き継ぐ。
        Best(42,Value(20));
        // 旧シングルには機体・着順の情報がないため、点数で確認できる条件だけ引き継ぐ。
        for (int i=0;i<data.scores.Length;i++)
        {
            data.scores[i]=Math.Max(data.scores[i],RaceRecords.Score(i/Levels,(RaceDifficulty)(i%Levels)));
            PersonalBest(data.scores[i]);
        }
        Recount();
    }

    static void Best(int i,int amount) => data.values[i]=Math.Max(Value(i),Math.Min(amount,Awards[i].goal));
    static void Add(int i,int amount=1) => Best(i,Value(i)+amount);
    static void PersonalBest(int pts)
    {
        if (pts>0) Best(0,1);
        Best(12,pts); Best(13,pts); Best(14,pts);
    }

    static int Qualified(int[] values,int minimum)
    {
        int count=0;
        for (int i=0;i<values.Length;i+=Levels)
            for (int level=0;level<Levels;level++)
                if (values[i+level]>=minimum) { count++; break; }
        return count;
    }

    static void Recount()
    {
        int courses=Qualified(data.scores,1);
        Best(3,courses); Best(4,courses); Best(37,courses);
        Best(5,Qualified(data.ships,1));
        Best(16,Qualified(data.ships,10000));
        Best(17,Qualified(data.medals,1));
        Best(43,Qualified(data.ships,15000));
        int gold=0;
        for(int c=0;c<Track.Courses.Length;c++) if (Medal(c,RaceDifficulty.VeryHard)==3) gold++;
        Best(49,gold);
        EarnedCount=0;
        for (int i=0;i<Awards.Length;i++) if (Earned(i)) EarnedCount++;
    }

    // レース完了時だけ集計。今回の実績をビットで返し、結果画面でまとめて確認できる。
    public static long Record(RacePlan plan,Racer player,int place,int overall,bool rocket)
    {
        if (plan.Practice || !plan.Counted) return 0;
        Load();
        long before=0;
        for (int i=0;i<Awards.Length;i++) if (Earned(i)) before|=1L<<i;
        int c=Index(plan.Course,plan.difficulty), h=Index(plan.shipIndex,plan.difficulty);
        data.scores[c]=Math.Max(data.scores[c],player.Score);
        data.ships[h]=Math.Max(data.ships[h],player.Score);
        data.medals[c]=Math.Max(data.medals[c],4-place);

        Add(0); Add(1); Add(2);
        if (place<=3) Best(6,1);
        if (place==1) Best(7,1);
        if (player.finishPos==1) Best(8,1);
        if (place==1) Best(player.finishPos==1?9:10,1);
        Best(11,player.finishPos-place);
        PersonalBest(player.Score);
        Add(15,player.Score);

        Best(18,player.targetsDestroyed); Best(19,player.targetsDestroyed); Add(20,player.targetsDestroyed);
        Best(21,player.Knockouts); Best(22,player.Knockouts); Add(23,player.Knockouts);
        var s=player.ship;
        if (rocket) Best(24,1);
        Best(25,s.GatePasses); Best(26,s.BestGateStreak);
        Best(27,s.DriftBoosts); Best(28,s.ApexPasses); Best(29,s.Blocks);
        if (plan.Course==Track.Prism) Best(38,player.targetScore);
        if (plan.Course==Track.Dunes) Best(40,s.ArchPasses);
        if (plan.Course==Track.Infinity) Best(41,s.GatePasses);
        Add(42,player.targetsDestroyed);
        Best(44,s.FullHullPasses);
        if (player.Knockouts>=3 && s.Blocks>=3) Best(45,1);
        if (place==1 && (plan.difficulty is RaceDifficulty.Hard or RaceDifficulty.VeryHard))
        {
            if (s.Losses==0) Best(46,1);
            if (player.finishPos>=4) Best(47,1);
        }
        if (plan.ClassSeries && !plan.HasNext)
        {
            if (plan.mode==RacePlan.Mode.Master)
            {
                Best(36,1);
                if (overall==1) Best(39,1);
                if (overall==1 && plan.difficulty==RaceDifficulty.VeryHard) Best(48,1);
            }
            else Best(30+plan.ClassIndex,1);
            Best(34,Value(30)+Value(31)+Value(32)+Value(33));
            if (overall==1) Best(35,1);
        }
        Recount();
        long added=0;
        for (int i=0;i<Awards.Length;i++) if (Earned(i)) added|=1L<<i;
        PlayerPrefs.SetString(Key,JsonUtility.ToJson(data));
        PlayerPrefs.Save();
        return added & ~before;
    }
}
