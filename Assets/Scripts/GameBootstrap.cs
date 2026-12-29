using System.Collections.Generic;
using UnityEngine;

// ゲーム全体の準備と、レースの進行を受け持つ。
// 流れ: 難易度 → モード・コース選択 → 機体選択 → スタート隊列 → カウントダウン → 3周のレース → ゴール演出 → リザルト。
// シーンにはこのスクリプトとカメラ・ライトだけを置き、コースや機体は起動時にプログラムで作る。
// HUD の入力 (-100) を読んでから全機の移動より前に一斉にスタートする。
[DefaultExecutionOrder(-80)]
public class GameBootstrap : MonoBehaviour
{
    public enum Phase { Select, Countdown, Race, Finish, Results, Grid }

    public Track track;
    public HoverShip ship;          // プレイヤーの機体
    public TargetField targets;
    public MainCannon cannon;       // プレイヤーの砲
    public readonly List<Racer> racers = new List<Racer>();
    public Racer player;

    // シーンを切り替える1回だけ引き継ぐ。GameObject や古いレースの入力は保持しない。
    static RacePlan pending;
    public RacePlan Plan { get; private set; }
    public bool NewRecord { get; private set; }
    public bool Paused { get; private set; }
    public bool Interrupted { get; private set; }
    public bool ChangingScene { get; private set; }
    public SoundFx Sound { get; private set; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal bool AutoStart { get; private set; }
    bool quickResult;
    bool TestRun => AutoStart || quickResult;
#else
    const bool TestRun = false;
#endif

    public Phase phase = Phase.Select;
    public int selected;            // 選んでいる機体（ShipSpec.All の番号）
    public float countdown = 3f;    // 0 になったらスタート（マイナスはスタート後の経過）
    public int lap;
    public float lastLap = -1f, bestLap = -1f;
    public float lapFlash;          // 周回したときの表示時間
    public float raceTime;
    public const float FlybyDuration = 5.5f;
    public float FinishElapsed => player.finished ? Time.time - player.finishTime : 0;
    public bool StandingsFinal => finishedCount == racers.Count;
    public int Signal => phase == Phase.Countdown ? Mathf.Clamp(Mathf.CeilToInt(countdown), 1, 3) :
        phase == Phase.Race && countdown > -.52f ? 0 : -1;
    public const float RocketEarly = .15f, RocketLate = .22f;
    bool readyToLaunch, rocketUsed;
    public const float GridDuration = 2.5f, GridTapGuard = .1f;
    double gridStart = -1;
    bool skipGrid;
    public float GridElapsed => gridStart<0 ? 0 : (float)(Time.timeAsDouble-gridStart);
    public bool CanPause => phase is Phase.Grid or Phase.Countdown or Phase.Race;
    float raceClock; // 自機のゴール後も後続の計測を続ける
    public bool Practice => Plan!=null && Plan.Practice;
    public int LapCount => Practice ? 1 : Laps;
    public int CpTotal => LapCount * CpPerLap;
    // 単戦の得点順位を求めるとき、結果画面で使う連戦の並びは変更しない。
    public int ScorePlace
    {
        get
        {
            int place=1, score=player.Score;
            foreach (var other in racers)
                if (other.Score>score || (other.Score==score && other.position<player.position)) place++;
            return place;
        }
    }
    public long NewAwards { get; private set; }
    public bool ProgressSaved { get; private set; }

    public const int Laps = 3, CpPerLap = 4, ShipCount = 8, PlayerSlot = 4;
    public const float StartProgress = -25f;
    // 先頭から後ろへ絞る逆V字。全機の射線をずらし、GO直後も通常の操作で飛べる。
    public static Vector2 GridSlot(int slot)
    {
        int row=slot/2, side=slot%2;
        return new Vector2((side==0?-1:1)*(56-16*row), StartProgress-24*row-10*side);
    }
    // チェックポイントを通過した順の点（1位～8位）
    public static readonly int[] CpPoints = { 1000, 800, 650, 550, 450, 350, 250, 150 };
    // ゴールした順のボーナス
    public static readonly int[] FinishBonus = { 3000, 2400, 2000, 1600, 1300, 1000, 700, 400 };
    readonly int[] cpArrivals = new int[Laps * CpPerLap + 1];
    int finishedCount;

    public float CurrentLapTime => phase == Phase.Race && !player.finished ?
        Mathf.Max(0f, raceTime - player.TotalCentis / 100f) : 0f;

#if UNITY_ANDROID && !UNITY_EDITOR && SGR_ANDROID_ADS
    readonly ResultExit resultExit = new ResultExit();
    internal void ResultsPainted() => resultExit.Presented(player.finished, TestRun);
#endif

    void Awake()
    {
        FlightLog.Load();
#if UNITY_ANDROID && !UNITY_EDITOR && SGR_GOOGLE_PLAY
        RaceSales.Bind();
#endif
        Plan = pending;
        pending = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        AutoStart = Application.absoluteURL.Contains("autotest");
        quickResult = Application.absoluteURL.Contains("autoresult");
#endif
        int course = Plan?.Course ?? 0;
        RaceArt.Init(course);
        var bg = new Color(.46f,.75f,1f);
        RenderSettings.fog=true;
        RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogColor=bg;
        RenderSettings.fogStartDistance=350;
        RenderSettings.fogEndDistance=1490;
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.71f,.79f,.96f);

        var trackGo = new GameObject("Track");
        track = trackGo.AddComponent<Track>();
        track.Build(course);
        Scenery.Build(track, trackGo.transform);

        targets = new GameObject("Targets").AddComponent<TargetField>();
        targets.Init(track);

        for (int i = 0; i < ShipCount; i++)
        {
            if (Practice && i!=PlayerSlot) continue;
            var slot=Practice ? new Vector2(0,StartProgress) : GridSlot(i);
            var go = new GameObject(i == PlayerSlot ? "Player" : "CPU" + i);
            var s = go.AddComponent<HoverShip>();
            var r = new Racer { ship = s, isPlayer = i == PlayerSlot };
            s.LapLimit=LapCount;
            s.Init(track, slot.y, slot.x);
            s.Effects = targets;
            s.usePlayerInput = r.isPlayer;
            var gun = new GameObject("Cannon" + i).AddComponent<MainCannon>();
            gun.Init(r, targets, racers);
            r.gun = gun;
            if (!r.isPlayer)
            {
                var ai = go.AddComponent<AIPilot>();
                ai.ship = s; ai.gun = gun; ai.game = this;
                ai.skill = Random.Range(0.985f, 1.005f);
                ai.aggression = Random.Range(0.7f, 1.3f);
                gun.aimError = Random.Range(2f, 4f);
                r.ai = ai;
            }
            racers.Add(r);
        }
        player = racers[Practice?0:PlayerSlot];
        UpdatePositions();
        ship = player.ship;
        cannon = player.gun;

        selected = Plan?.shipIndex ?? Mathf.Clamp(PlayerPrefs.GetInt("ship", 0), 0, ShipSpec.All.Length - 1);
        ApplySpecs();

        var cam = Camera.main;
        if (cam == null) cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.backgroundColor = bg;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 2200f;
        var chase=cam.gameObject.AddComponent<ChaseCamera>();
        chase.ship=ship; chase.game=this;
        if(course==Track.Prism) gameObject.AddComponent<PrismCavern>().Init(this,cam);

        new GameObject("SpeedLines").AddComponent<SpeedLines>().Init(ship);

        gameObject.AddComponent<RaceHUD>().game = this;
        Sound = gameObject.AddComponent<SoundFx>();
        Sound.Init(this);
        gameObject.AddComponent<RaceBursts>().Init(this,cam);
        gameObject.AddComponent<ShotTrails>().Init(this,cam);
        SurfaceWake.Install(this,cam);
        if (Plan != null) StartRace();
#if UNITY_ANDROID && !UNITY_EDITOR && SGR_ANDROID_ADS
        else if (!TestRun) AndroidRaceAds.EnterMenu();
#endif
    }

    void OnDestroy()
    {
        if (Paused) SetPaused(false);
        RaceArt.Release();
    }

    public void SetPaused(bool pause)
    {
        if (pause && !CanPause) return;
        Paused = pause;
        Time.timeScale = pause ? 0 : 1;
        if (pause) Sound?.Silence();
        else Interrupted = false;
        readyToLaunch = false;
    }

    public void Begin(RacePlan plan)
    {
        if (phase != Phase.Select || ChangingScene) return;
        if (plan.Practice || plan.Round>0 || plan.Course != track.CourseId) { Reload(plan); return; }
        Plan = plan;
        StartRace();
    }

    public void RetryRound()
    {
        if (Paused && !Plan.Counted) Reload(Plan);
    }

    public void ContinueSeries()
    {
        if (phase != Phase.Results || ChangingScene || !Plan.Counted) return;
        if (Plan.HasNext)
        {
            if (Plan.Advance()) Reload(Plan);
        }
        else Reload(Plan.Replay());
    }

    // 選んだ機体をプレイヤーに、残りの7種をCPUに割り当てる
    void ApplySpecs()
    {
        int k = 0;
        for (int i = 0; i < racers.Count; i++)
        {
            var r = racers[i];
            ShipSpec spec;
            if (r.isPlayer) spec = ShipSpec.All[selected];
            else
            {
                if (k == selected) k++;
                spec = ShipSpec.All[k % ShipSpec.All.Length];
                k++;
            }
            r.ship.ApplySpec(spec,r.isPlayer);
            r.gun.ApplyWeapon(spec.Weapon);
            r.name = r.isPlayer ? "YOU" : spec.name;
        }
    }

    public void SelectShip(int index)
    {
        if (phase != Phase.Select) return;
        selected = (index + ShipSpec.All.Length) % ShipSpec.All.Length;
        ApplySpecs();
    }

    public void StartRace()
    {
        if (phase != Phase.Select) return;
        Plan ??= new RacePlan(RacePlan.Mode.Single, selected, RaceDifficulty.Normal, track.CourseId);
        selected = Plan.shipIndex;
        var cpu = Plan.Cpu;
        foreach (var racer in racers)
        {
            if (racer.ai == null || racer.isPlayer) continue;
            racer.ai.response = cpu.response;
            racer.ai.aggression *= cpu.activity;
            racer.gun.aimError *= cpu.spread;
            // VERY HARD は進行差による補正も、CPUごとのランダムな速度差も使わない。
            if (Plan.difficulty == RaceDifficulty.VeryHard) racer.ai.skill = 1f;
            racer.ship.speedMul = racer.ai.skill;
        }
        PlayerPrefs.SetInt("ship", selected);
        PlayerPrefs.Save();
        ApplySpecs();
        phase = Phase.Grid;
        RaceArt.BeginRace(track.CourseId);
        Sound.PrepareStart();
#if UNITY_ANDROID && !UNITY_EDITOR && SGR_ANDROID_ADS
        if (!TestRun) AndroidRaceAds.Preload();
#endif
        countdown = 3f;
        readyToLaunch = rocketUsed = false;
    }

    // 押し始めたフレームだけ受け付ける。残りの指も処理し終えてからカウントへ移る。
    internal void SkipGrid()
    {
        if (phase==Phase.Grid && !Paused && GridElapsed>=GridTapGuard) skipGrid=true;
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) Interrupt();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) Interrupt();
    }

    public void Interrupt()
    {
        readyToLaunch = false;
        if (ChangingScene || Sound == null) return;
        if (!Paused && CanPause)
        {
            Interrupted = true;
            SetPaused(true);
        }
        else Sound.Silence();
    }

    // GO の少し前に離した短いタップも拾う。長押しの継続だけでは成立させない。
    void StartSignal(float dt, bool pressed, bool canceled)
    {
        countdown -= dt;
        if (canceled) readyToLaunch = false;
        else if (pressed && countdown <= RocketEarly && countdown >= -RocketLate)
            readyToLaunch = true;
        if (phase == Phase.Countdown && countdown <= 0)
        {
            // GOをまたいだ1フレームだけ、CPUごとに独立して判定。自機の受付時間とは別。
            foreach (var r in racers)
            {
                r.ship.controlEnabled = true;
                if (!r.isPlayer && r.ai!=null) r.ai.Launch(Plan.Cpu);
            }
            raceClock = 0f;
            lap = 1;
            phase = Phase.Race;
        }
        if (phase == Phase.Race && readyToLaunch && !rocketUsed && ship.usePlayerInput)
        {
            readyToLaunch = false;
            rocketUsed = true;
            ship.StartRocket();
        }
    }

    public void ShowResults()
    {
        if (phase == Phase.Finish && FinishElapsed >= 1f) phase = Phase.Results;
    }

    void Update()
    {
        if (Paused || ChangingScene) return;
        float dt = Time.deltaTime;
        lapFlash -= dt;
        foreach (var r in racers) { r.popupTime -= dt; r.smallPopupTime -= dt; }

        if (phase == Phase.Select)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (AutoStart) { StartRace(); EnableAutopilot(player); }
#endif
            return;
        }
        if (phase == Phase.Grid)
        {
            // コースの組み立てにかかった時間は含めない。ポーズ中はゲーム時計も止まる。
            if (gridStart<0)
            {
                gridStart=Time.timeAsDouble;
                GetComponent<RaceHUD>().PrepareGrid();
            }
            if (skipGrid || GridElapsed>=GridDuration)
            {
                phase=Phase.Countdown;
                countdown=3f;
            }
            // 「3」を出すフレームでは、直前のカメラ移動に使った時間を引かない。
            return;
        }
        if (phase == Phase.Countdown || (phase == Phase.Race && countdown >= -RocketLate))
        {
            bool waiting = phase == Phase.Countdown;
            StartSignal(dt, ShipInput.BoostPressed, ShipInput.Barrier || ShipInput.LeftBoostButton);
            if (waiting) return;
        }
        else countdown -= dt;
        if (!StandingsFinal) raceClock += dt;
        if (!player.finished) raceTime = raceClock;

        UpdateCheckpoints();
        UpdatePositions();
        UpdateInteractions(dt);
        UpdateRubberBand();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (quickResult && player.cp >= 1 && !player.finished) ForceFinishAll();
#endif

        if (phase == Phase.Finish && FinishElapsed >= FlybyDuration) ShowResults();
        // 最後の機体がなかなかゴールしないときは、プレイヤーのゴールから20秒で打ち切る
        if (player.finished && finishedCount < racers.Count && raceTime > 0f && Time.time - player.finishTime > 20f)
            ForceFinishAll();

        if (StandingsFinal && !Plan.Counted)
        {
            UpdatePositions();
            Plan.Complete(racers);
            if (Plan.Counted && !Practice && !TestRun)
            {
                if (Plan.Count>1)
                {
                    NewRecord=RaceRecords.Save(Plan,raceTime,bestLap,Plan.Points(player));
                    Plan.SaveProgress();
                    ProgressSaved=Plan.HasNext;
                }
                int place=ScorePlace;
                int overall=SeriesRanking().IndexOf(player)+1;
                NewAwards=FlightLog.Record(Plan,player,place,overall,rocketUsed);
            }
        }
    }

    float CpProgress(int n) => n * track.Length / CpPerLap;

    void UpdateCheckpoints()
    {
        foreach (var r in racers)
        {
            while (!r.finished && r.ship.Progress >= CpProgress(r.cp + 1))
            {
                r.cp++;
                int rank = cpArrivals[r.cp]++;
                if (r.cp % CpPerLap == 0)
                {
                    int completed = r.cp / CpPerLap;
                    r.RecordLap(completed - 1, raceClock);
                    if (r.isPlayer)
                    {
                        lastLap = r.lapCentis[completed - 1] / 100f;
                        if (bestLap < 0f || lastLap < bestLap) bestLap = lastLap;
                        if (completed < LapCount)
                        {
                            lap = completed + 1;
                            lapFlash = 3f;
                        }
                    }
                    if (rank == 0 && completed < LapCount)
                    {
                        targets.BeginLap(completed + 1);
                        track.RestoreMeteors(racers);
                    }
                }
                int pts = Practice ? 0 : CpPoints[Mathf.Min(rank, CpPoints.Length - 1)];
                r.cpScore += pts;
                if (r.cp >= CpTotal) Finish(r);
                else if (r.isPlayer)
                {
                    r.popup = Practice ? $"CP {r.cp}/{CpTotal}":string.Format("CP {0}/{1}   {2}   +{3}", r.cp, CpTotal, Ordinal(rank + 1), pts);
                    r.popupTime = 2.2f;
                }
            }
        }
    }

    void Finish(Racer r)
    {
        r.finished = true;
        if (r.ai != null) r.ai.gun=null;
        r.ship.input.fire=false;
        r.finishPos = ++finishedCount;
        r.finishTime = Time.time;
        r.finishBonus = Practice ? 0 : FinishBonus[Mathf.Min(r.finishPos - 1, FinishBonus.Length - 1)];
        if (r.isPlayer)
        {
            // 単独戦の自己記録は後続を待たず、メニューへ戻る前に確定する。
            if (Plan?.mode == RacePlan.Mode.Single && !TestRun)
                NewRecord = RaceRecords.Save(Plan, raceTime, bestLap, r.Score);
            phase = Phase.Finish;
            r.popupTime = lapFlash = 0;
            // ゴールした後は自動で飛ぶ（撃たない）
            EnableAutopilot(r);
            r.ai.gun = null;
            ship.input = default;
        }
    }

    void EnableAutopilot(Racer r)
    {
        r.ship.usePlayerInput = false;
        if (r.ai != null) return;
        var ai = r.ship.gameObject.AddComponent<AIPilot>();
        ai.ship = r.ship; ai.gun = r.gun; ai.game = this;
        r.ai = ai;
    }

    // まだゴールしていない機体を、いまの順位でゴール扱いにする
    void ForceFinishAll()
    {
        var rest = racers.FindAll(r => !r.finished);
        rest.Sort((a, b) => b.ship.Progress.CompareTo(a.ship.Progress));
        foreach (var r in rest) Finish(r);
    }

    readonly List<Racer> order = new List<Racer>(ShipCount);
    readonly List<Racer> scoreOrder = new List<Racer>(ShipCount);

    void UpdatePositions()
    {
        order.Clear(); order.AddRange(racers);
        order.Sort((a, b) =>
        {
            if (a.finished != b.finished) return a.finished ? -1 : 1;
            if (a.finished) return a.finishPos.CompareTo(b.finishPos);
            return b.ship.Progress.CompareTo(a.ship.Progress);
        });
        for (int i = 0; i < order.Count; i++)
        {
            var racer=order[i];
            racer.position=i+1;
            // 得点順位やCPUの速度補正とは別に、全難易度で自機とCPUに同じ回復補正を使う。
            racer.ship.RechargeAssist = racer.finished ? 0f : Mathf.InverseLerp(3, ShipCount, racer.position);
            if(racer.ai!=null) racer.ai.place=racer.position;
        }
    }

    // スリップストリーム（前の機体の真後ろにつくと最高速が上がる）と、機体同士の押し合い
    void UpdateInteractions(float dt)
    {
        const float SlipMin = 4f, SlipMax = 45f, SlipWidth = 7f;
        const float BodyLen = 5f, BodyWidth = 4.5f;
        for (int i = 0; i < racers.Count; i++)
        {
            var a = racers[i].ship;
            if (a.Recovering) continue;
            float want = 0f;
            for (int j = 0; j < racers.Count; j++)
            {
                if (i == j) continue;
                var b = racers[j].ship;
                if (b.Recovering) continue;
                float dp = b.Progress - a.Progress;
                if (dp < SlipMin || dp > SlipMax) continue;
                float lat = new Vector2(b.X - a.X, b.Y - a.Y).magnitude;
                if (lat < SlipWidth) { want = 1f; break; }
            }
            a.slip = Mathf.MoveTowards(a.slip, want, dt * (want > a.slip ? 1.5f : 0.8f));
        }

        for (int i = 0; i < racers.Count; i++)
        for (int j = i + 1; j < racers.Count; j++)
        {
            var a = racers[i].ship;
            var b = racers[j].ship;
            if (a.RocketActive || b.RocketActive || a.Recovering || b.Recovering) continue;
            float dp = b.Progress - a.Progress;
            if (Mathf.Abs(dp) > BodyLen) continue;
            Vector2 d = new Vector2(b.X - a.X, b.Y - a.Y);
            float dist = d.magnitude;
            if (dist > BodyWidth) continue;
            Vector2 n = dist > 0.01f ? d / dist : new Vector2(i % 2 == 0 ? 1f : -1f, 0f);
            float push = (BodyWidth - dist) * 0.5f;
            // 後ろからぶつかった方が少しだけ遅くなる
            bool aBehind = dp > 0f;
            a.Push(-n.x * push, -n.y * push, aBehind ? 1f - 0.3f * dt : 1f);
            b.Push(n.x * push, n.y * push, aBehind ? 1f : 1f - 0.3f * dt);
        }
    }

    // CPU がプレイヤーから離れすぎないように速さを少し調整する（接戦にするため）
    void UpdateRubberBand()
    {
        if (Plan.difficulty == RaceDifficulty.VeryHard) return;
        foreach (var r in racers)
        {
            if (r.ai == null || r.isPlayer) continue;
            float gap = ship.Progress - r.ship.Progress; // プラスなら CPU が後ろ
            float band = player.finished ? 1f : Plan.Cpu.GapFactor(gap);
            r.ship.speedMul = r.ai.skill * band;
        }
    }

    public static string Ordinal(int n)
    {
        string suf = (n % 100 >= 11 && n % 100 <= 13) ? "th" : (n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th");
        return n + suf;
    }

    public List<Racer> SeriesRanking()
    {
        scoreOrder.Clear();
        scoreOrder.AddRange(racers);
        scoreOrder.Sort(Plan.Compare);
        return scoreOrder;
    }

    public void Restart() => Reload(null);

    void Reload(RacePlan plan)
    {
        if (ChangingScene) return;
        ChangingScene = true;
        Sound.Silence();
#if UNITY_ANDROID && !UNITY_EDITOR && SGR_ANDROID_ADS
        if (phase == Phase.Results)
        {
#if SGR_GOOGLE_PLAY
            bool free=RaceSales.CanAdvertise;
#else
            const bool free=true;
#endif
            resultExit.Leave(player.finished && !TestRun, free,
                resume => AndroidRaceAds.TryShow(this,resume), () => LoadRound(plan));
            return;
        }
#endif
        LoadRound(plan);
    }

    void LoadRound(RacePlan plan)
    {
        pending = plan;
        if (Paused) SetPaused(false);
        UnityEngine.SceneManagement.SceneManager.LoadScene(0);
    }
}
