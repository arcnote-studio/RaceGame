using System;
using UnityEngine;

// レースの点数とは別に、達成した条件とコース・機体の個人記録を端末に残す。
public static class FlightLog
{
    public readonly struct Award
    {
        public readonly string name, condition;
        public readonly int id, group, goal;
        public Award(int id,int group,string name,string condition,int goal=1)
        {
            this.id=id; this.group=group; this.name=name; this.condition=condition; this.goal=goal;
        }
    }

    public static readonly string[] Groups={"飛行","順位","得点","射撃","操縦","連戦","マスター","チャレンジ","最高難度"};
    // 第1引数は保存用の固定番号（A01〜）。削除した番号は再利用しない。第2引数は表示ジャンル。
    public static readonly Award[] Awards={
        new(1,0,"初フライト","初めて完走"),
        new(2,0,"常連パイロット","通算10レース完走",10),
        new(3,0,"空のベテラン","通算50レース完走",50),
        new(4,0,"遠征隊","6コースを完走",6),
        new(5,0,"世界一周","24コースを完走",24),
        new(6,0,"乗りこなし","全8機で完走",8),

        new(7,1,"表彰台","得点3位以内"),
        new(8,1,"得点王","得点1位"),
        new(9,1,"一番乗り","走行1位でゴール"),
        new(10,1,"二冠","走行・得点ともに1位"),
        new(11,1,"逆転勝利","走行2位以下で得点1位"),
        new(12,1,"大逆転","走行4着以下で得点1位"),
        new(51,1,"先頭の常連","通算50回、走行1位でゴール",50),
        new(52,1,"最速の翼","通算100回、走行1位でゴール",100),
        new(53,1,"勝利の常連","通算50回、得点1位",50),
        new(54,1,"百勝のエース","通算100回、得点1位",100),

        new(14,2,"高得点","1レースで12,000点",12000),
        new(15,2,"スコアマスター","1レースで16,000点",16000),
        new(16,2,"十万点突破","通算100,000点",100000),
        new(55,2,"百万点突破","通算1,000,000点",1000000),
        new(18,2,"メダルコレクター","24コースでメダル獲得",24),

        new(19,3,"最初の一撃","的を1個破壊"),
        new(20,3,"狙い撃ち","1レースで的を10個破壊",10),
        new(21,3,"千個突破","通算で的を1,000個破壊",1000),
        new(22,3,"初撃墜","ライバルを1機撃墜"),
        new(23,3,"ハットトリック","1レースで3機撃墜",3),
        new(24,3,"エース","通算で100機撃墜",100),

        new(25,4,"発進成功","ロケットスタートに成功"),
        new(26,4,"リング収集","1レースで加速リングを30回通過",30),
        new(27,4,"連続加速","加速リングを3連続で通過",3),
        new(28,4,"切り返し","ドリフト後の加速に成功"),
        new(29,4,"イン攻め","カーブ内側の加速リングを通過"),
        new(30,4,"鉄壁","バリアで攻撃を防ぐ"),
        new(56,4,"コーナーの覇者","HARD以上の1戦でドリフトターボ5回以上・走行1位"),

        new(36,5,"総合チャンピオン","クラス連戦で総合1位"),
        new(58,5,"五冠王","全5クラスの連戦でそれぞれ総合1位",5),

        new(38,6,"全コース踏破","全30コースを完走",30),
        new(39,6,"宝石ハンター","PRISM SEAで的の得点6,000点",6000),
        new(40,6,"マスター王者","マスター6連戦で総合1位"),
        new(41,6,"岩穴の達人","DUNE ARCHの1戦で岩穴のリングを12回通過",12),
        new(42,6,"壁を駆ける","INFINITY TUBEの1戦で加速リングを40回通過",40),

        new(43,7,"五百個突破","通算で的を500個破壊",500),
        new(44,7,"機体マスター","全8機でそれぞれ15,000点",8),
        new(45,7,"整備いらず","回復リングの満タンボーナスを1レースで3回獲得",3),
        new(46,7,"攻防一体","1レースで3機撃墜し、バリアで3回防ぐ"),
        new(47,7,"無事帰還","HARD以上で撃墜されずに得点1位"),
        new(57,7,"分岐探検家","HIGHRISE・SPLIT FALLS・NIGHT RAIDの全12ルート",12),

        new(49,8,"限界突破","VERY HARDのマスター6連戦で総合1位"),
        new(50,8,"全空域制覇","VERY HARDで全30コースの金メダルを獲得",30),
        new(59,8,"天空の覇者","全30コース・全4難易度で走行と得点が同時に1位",120)
    };

    public static readonly int[] GroupStart=new int[Groups.Length+1];
    public static int GroupSize(int group) => GroupStart[group+1]-GroupStart[group];
    static readonly int[] Goals=new int[60]; // 添字は保存番号。0は使わない。
    static FlightLog()
    {
        foreach (var award in Awards)
        {
            Goals[award.id]=award.goal;
            GroupStart[award.group+1]++;
        }
        for(int i=1;i<GroupStart.Length;i++) GroupStart[i]+=GroupStart[i-1];
    }

    const string Key="flight.log.1";
    [Serializable]
    sealed class Data
    {
        public int[] scores, medals, ships, values;
        public int revision, unlocked;
        public int routes, classWins;
        public bool[] doubleWins; // コース×難易度。金メダルだけでは走行1位を証明できない。
    }
    static Data data;
    static int Levels => CpuSettings.Levels.Length;
    static int Index(int id,RaceDifficulty difficulty) => id*Levels+(int)difficulty;
    static int Saved(int id) => data.values[id-1];
    public static int Value(int i) => Saved(Awards[i].id);
    public static int Unlocked => data.unlocked;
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
            data.values[37]=Goals[38];
        if(oldCount==29 && data.values?.Length>49 && data.values[49]>=29)
            data.values[49]=Goals[50];
        Array.Resize(ref data.scores,Track.Courses.Length*Levels);
        Array.Resize(ref data.medals,data.scores.Length);
        Array.Resize(ref data.ships,ShipSpec.All.Length*Levels);
        Array.Resize(ref data.doubleWins,data.scores.Length);
        Array.Resize(ref data.values,Goals.Length-1);
        bool from46=data.revision==3;
        if (data.revision<3) UpgradeLegacy();
        // 旧シングルには機体・着順の情報がないため、点数で確認できる条件だけ引き継ぐ。
        for (int i=0;i<data.scores.Length;i++)
        {
            data.scores[i]=Math.Max(data.scores[i],RaceRecords.Score(i/Levels,(RaceDifficulty)(i%Levels)));
            PersonalBest(data.scores[i]);
        }
        Recount();
        if (data.revision<4)
        {
            // 46件版には全達成と、旧条件で解放したクラウンの両方がある。
            if (from46 && (data.unlocked>=46 || EarnedCount>=46)) data.unlocked=Awards.Length;
            // 旧「総合チャンピオン」にはクラス名が残っていない。特定できるマスターだけを移行。
            if (Saved(40)>0 || Saved(49)>0)
            {
                data.classWins|=1<<RacePlan.MasterClassIndex;
                Best(58,1);
            }
            data.revision=4;
        }
    }

    // 旧版は達成値で記録が止まる。残っている数値だけを移し、解放済み特典は維持する。
    static void UpgradeLegacy()
    {
        // A01から保存番号順。旧50件版と、A13を除いた54件版の解放数を条件変更前に復元。
        bool original=data.revision==0;
        int[] oldGoals=original ? new int[] {
            1,10,50,6,24,8, 1,1,1,1,1,3, 8000,12000,16000,100000,4,24,
            1,10,100,1,3,20, 1,10,3,1,1,1, 1,1,1,1,4,1,
            1,30,6000,1,12,40, 500,8,3,1,1,1, 1,30
        } : new int[] {
            1,10,50,6,24,8, 1,1,1,1,1,3, 0,12000,16000,100000,8,24,
            1,10,1000,1,3,100, 1,30,3,1,1,1, 1,1,1,1,4,1,
            1,30,6000,1,12,40, 500,8,3,1,1,1, 1,30, 50,100,50,100,1000000
        };
        // 改訂2で「大逆転」が順位差から勝利条件になり、クラウンは全54件で解放。
        bool revised=data.revision==2;
        if (revised) oldGoals[12-1]=1;
        int count=0;
        for(int i=0;i<oldGoals.Length;i++)
            if(oldGoals[i]>0 && data.values[i]>=oldGoals[i]) count++;
        // 削除した実績は旧特典の判定にだけ含める。クラウンは当時の解放条件で引き継ぐ。
        int crown=revised ? 54 : 50;
        int previous=Math.Max(count,data.unlocked);
        data.unlocked=previous>=crown ? Awards.Length : Math.Min(40,previous/10*10);
        // 旧「伏兵」は現「大逆転」の条件を満たす。改訂1以前の順位差だけでは判定できない。
        if (!revised) data.values[12-1]=0;
        Best(12,Saved(48));
        if (!original)
        {
            Best(44,Saved(17));
            return;
        }
        // 初版のA17は条件が異なるので、機体マスターにはA44と機体別ベストだけを使う。
        Best(21,Saved(43));
        Best(43,Saved(21));
        Best(26,Saved(42));
        Best(55,Saved(16));
        int wins=0;
        foreach(int medal in data.medals) if(medal==3) wins++;
        Best(54,Math.Max(wins,Saved(8)));
        Best(53,Saved(54));
        Best(52,Saved(9));
        Best(51,Saved(52));
    }

    static void Best(int id,int amount) => data.values[id-1]=Math.Max(Saved(id),Math.Min(amount,Goals[id]));
    static void Add(int id,int amount=1) => Best(id,Saved(id)+amount);
    static void PersonalBest(int pts)
    {
        if (pts>0) Best(1,1);
        Best(14,pts); Best(15,pts);
    }

    static int Qualified(int[] values,int minimum)
    {
        int count=0;
        for (int i=0;i<values.Length;i+=Levels)
            for (int level=0;level<Levels;level++)
                if (values[i+level]>=minimum) { count++; break; }
        return count;
    }

    static int CountBits(int mask)
    {
        int count=0;
        for(;mask!=0;mask&=mask-1) count++;
        return count;
    }

    static void Recount()
    {
        int courses=Qualified(data.scores,1);
        Best(4,courses); Best(5,courses); Best(38,courses);
        Best(6,Qualified(data.ships,1));
        Best(18,Qualified(data.medals,1));
        Best(44,Qualified(data.ships,15000));
        int gold=0;
        for(int c=0;c<Track.Courses.Length;c++) if (Medal(c,RaceDifficulty.VeryHard)==3) gold++;
        Best(50,gold);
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

        Add(1); Add(2); Add(3);
        if (place<=3) Best(7,1);
        if (place==1) { Best(8,1); Add(53); Add(54); }
        if (player.finishPos==1) { Best(9,1); Add(51); Add(52); }
        if (place==1) Best(player.finishPos==1?10:11,1);
        if (place==1 && player.finishPos==1 && !data.doubleWins[c])
        {
            data.doubleWins[c]=true;
            Add(59);
        }
        if (player.finishPos>=4 && place==1) Best(12,1);
        PersonalBest(player.Score);
        Add(16,player.Score); Add(55,player.Score);

        Best(19,player.targetsDestroyed); Best(20,player.targetsDestroyed); Add(21,player.targetsDestroyed);
        Best(22,player.Knockouts); Best(23,player.Knockouts); Add(24,player.Knockouts);
        var s=player.ship;
        if (rocket) Best(25,1);
        Best(26,s.GatePasses); Best(27,s.BestGateStreak);
        Best(28,s.DriftBoosts); Best(29,s.ApexPasses); Best(30,s.Blocks);
        if (plan.Course==Track.Prism) Best(39,player.targetScore);
        if (plan.Course==Track.Dunes) Best(41,s.ArchPasses);
        if (plan.Course==Track.Infinity) Best(42,s.GatePasses);
        Add(43,player.targetsDestroyed);
        Best(45,s.FullHullPasses);
        if (player.Knockouts>=3 && s.Blocks>=3) Best(46,1);
        if (plan.difficulty is RaceDifficulty.Hard or RaceDifficulty.VeryHard)
        {
            if (place==1 && s.Losses==0) Best(47,1);
            if (player.finishPos==1 && s.DriftBoosts>=5) Best(56,1);
        }
        data.routes|=s.RouteMask;
        Best(57,CountBits(data.routes));
        if (plan.ClassSeries && !plan.HasNext && overall==1)
        {
            Best(36,1);
            data.classWins|=1<<plan.ClassIndex;
            Best(58,CountBits(data.classWins));
            if (plan.mode==RacePlan.Mode.Master)
            {
                Best(40,1);
                if (plan.difficulty==RaceDifficulty.VeryHard) Best(49,1);
            }
        }
        Recount();
        long added=0;
        for (int i=0;i<Awards.Length;i++) if (Earned(i)) added|=1L<<i;
        PlayerPrefs.SetString(Key,JsonUtility.ToJson(data));
        PlayerPrefs.Save();
        return added & ~before;
    }
}
