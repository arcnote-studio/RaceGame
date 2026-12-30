using UnityEngine;

// 機体。コースの空間の中を、左右だけでなく上下にも自由に飛ぶ。
// 位置は「コース上の距離 Progress」「左右のずれ X」「上下のずれ Y」で管理する。
//
// 操作の考え方（自分で操縦している感覚を優先）:
// ・スティック左右で機首が左右に回り（機体も傾く）、上下で機首が上下する。自動で向きを直す力は基本なし。
//   コースが曲がれば、自分で機首を向けないと外側へ流れていく。
// ・見えない壁には止められず、浅い角度なら壁に沿って滑る（少し減速）。正面から突っ込んだときだけ大きく減速。
//   壁のすぐ近くでだけ、機首を少しコースの向きへ戻す弱いアシストがある。
// ・バリアの展開中は加速を中断し、減速する。
// ・バリア＋左右いっぱいでドリフト（速く曲がれる）。
// ・筒内では底面を内壁に固定し、左右操縦で周方向へ。出口では機体とカメラを一緒に水平に戻す。
public partial class HoverShip : MonoBehaviour
{
    [Header("速度 (m/s)  ※ 1 m/s = 3.6 km/h")]
    public float maxSpeed = ShipSpec.BaseMax;       // 基準機で約654 km/h
    public float boostMaxSpeed = ShipSpec.BaseBoostMax;  // 基準機で約949 km/h
    public float accelRate = 0.45f;
    public float brakePower = 150f * Track.Pace;     // バリアの減速量（m/s を1秒で減らす量）

    [Header("操縦（機首の回る速さ）")]
    public float turnRate = 1.5f;       // スティック左右いっぱいで、機首が1秒に回る角度（ラジアン）
    public float pitchRate = 1.2f;      // スティック上下いっぱいで、機首が1秒に上下する角度
    public float maxYaw = 1.2f;         // コースの向きから機首がずれられる最大（約70度）
    public float maxPitch = 0.9f;
    public float wallAssist = 2.5f;     // 壁のすぐ近くで機首をコースの向きへ戻す強さ

    [Header("ドリフト（バリア＋左右いっぱい）")]
    public float driftSideBonus = 1.3f; // ドリフト中は機首が速く回る
    public float driftBrakeScale = .175f; // 通常のバリア減速の17.5%
    public float driftExitBoost = 80f / 3.6f; // km/h → m/s
    internal const float DriftChargeTime = .30f;
    internal const float DriftTurboCost = 15f;
    internal const float DriftTurboDuration = 1.5f;
    const float DriftBrakeGrace = .15f;

    [Header("ブースト・バリア共通エネルギー")]
    public float maxEnergy = 100f;
    public float boostDrain = 30f;
    public float regen = 12f;
    public float regenDelay = 0.6f;
    internal float RechargeAssist { get; set; } // 1〜3位は0、4位から段階的に増えて8位で1
    float BoostRegenRate => regen * (1f + .20f * RechargeAssist);

    [Header("チューブ（磁力で壁に張り付く）")]
    public float rideGap = .54f;
    public float orbitRate = 2.12f; // 周方向の最大角速度（rad/s）

    [HideInInspector] public Track track;
    public int LapLimit { get; set; } = GameBootstrap.Laps;
    float FinishDistance => track.Length * LapLimit;
    [HideInInspector] public bool controlEnabled;

    // レース用
    [HideInInspector] public ShipControl input;   // CPU はここに操作を入れる
    [HideInInspector] public bool usePlayerInput; // true なら画面の操作で動く
    [HideInInspector] public ShipSpec spec;
    [HideInInspector] public float speedMul = 1f; // CPU の速さの調整（離れすぎないように）
    [HideInInspector] public float slip;          // スリップストリーム（前の機体の真後ろ）0～1
    public float Armor { get; private set; } = 1f;
    public int HitsTaken { get; private set; }    // 撃たれた回数（音の合図）
    internal ImpactKind LastHitKind { get; private set; }
    void RecordHit(ImpactKind kind)
    {
        LastHitKind = kind;
        HitsTaken++;
    }
    public float HitFlash { get; private set; }
    float volleyStart=-10f, lastWound=-10f;
    internal float HullBeforeVolley { get; private set; }
    internal float VolleyAge => Time.time-volleyStart;
    internal float LossDisplay => 1-Mathf.SmoothStep(0,1,(Time.time-lastWound-.52f)/.32f);
    // 機関銃やビームは最初の衝撃だけ強く光り、連続命中中は弱い赤を保つ。
    internal float WeaponFlash
    {
        get
        {
            float age=Time.time-lastWound;
            if (age>=.46f) return 0;
            float peak=1-Mathf.SmoothStep(0,1,(VolleyAge-.055f)/.23f);
            return (.60f+.40f*peak)*(1-Mathf.SmoothStep(0,1,(age-.12f)/.34f));
        }
    }

    void ClearWounds()
    {
        lastWound=volleyStart=-10f;
        model.SetHeat(0);
    }

    // 基準機の値（特性の割合をかける元）
    const float BaseAccel = 0.45f, BaseTurn = 1.5f, BasePitch = 1.2f;
    const float SlipBonus = 0.08f;   // スリップストリーム中は最高速が8%上がる
    const float HitSlow = 2.2f * Track.Pace;      // 被弾1ダメージあたりの失速（m/s、装甲100のとき）

    public float Progress { get; private set; }
    public float X { get; private set; }
    public float Y { get; private set; }
    public float Yaw { get; private set; }     // 進む向きの左右の傾き（見た目・照準用）
    public float Pitch { get; private set; }   // 進む向きの上下の傾き（見た目・照準用）
    public float Speed { get; private set; }   // 前へ進む速さ
    public float Energy { get; private set; }
    bool manualBoost;
    internal bool BoostButtonActive => manualBoost || RocketActive;
    public bool Boosting => BoostButtonActive || GateActive || DriftTurboActive;
    // 実際に点火した時だけ、カメラ・噴射・風圧を同じタイミングで動かす。
    float launchTime=-1;
    float jetStart=-1; // リング通過やロケット発進では放射を再生しない。
    public float LaunchAge => Time.time-launchTime;
    internal bool JetLaunch => jetStart>=0 && jetStart==launchTime;
    public float ThrustPulse
    {
        get
        {
            float t=LaunchAge;
            if(t>=.52f || Recovering) return 0;
            return Mathf.SmoothStep(0,1,t/.088f)*(1-Mathf.SmoothStep(0,1,(t-.088f)/.432f));
        }
    }
    public bool BoostOverheated { get; private set; }
    public const float GateDuration = 1.25f;
    const float GateStep = .05f; // 2個目以降、機体のブースト最高速の5％ずつ加算
    const float RingBoostBonus = .10f; // 黄・赤とも、手動噴射中だけ同じ基準の10％を加算
    const float SuperPitch = 1.26f;
    static readonly float Semitone = Mathf.Pow(2f,1f/12f);
    float gateEnd = -1f, superEnd = -1f;
    bool lastWasRing;
    public bool GateActive => Time.time < gateEnd;
    internal float RingRemaining => lastWasRing ? Mathf.Max(0,gateEnd-Time.time) : 0;
    internal bool BoostStacked => manualBoost && lastWasRing && GateActive;
    internal bool AutoBoostOnly => RocketActive || DriftTurboActive || (GateActive && !lastWasRing);
    public bool SuperActive => GateActive && Time.time < superEnd;
    public bool LastGateSuper { get; private set; }
    public float GatePitch { get; private set; } = 1f;
    public int GatePasses { get; private set; }
    public int ArchPasses { get; private set; }
    public int GateStreak { get; private set; }
    public int BestGateStreak { get; private set; }
    float TargetSpeed
    {
        get
        {
            float limit=Boosting ? boostMaxSpeed : maxSpeed;
            if(GateActive) limit*=1f+GateStep*(GateStreak-1)+(BoostStacked ? RingBoostBonus : 0);
            return limit*speedMul*(1f+SlipBonus*slip);
        }
    }
    public const float RocketDuration = 1.5f;
    float rocketEnd = -1f, rocketLength = RocketDuration;
    public float RocketFraction => Mathf.Clamp01(RocketRemaining/rocketLength);
    public float RocketRemaining => Mathf.Max(0, rocketEnd - Time.time);
    public bool RocketActive => Time.time < rocketEnd;
    LaunchShield shield;
    public bool BarrierActive { get; private set; }
    bool requireBarrierRelease;
    public bool BarrierReady => Energy>0 && !BoostOverheated && !requireBarrierRelease;
    public const float AlertWindow=.72f;
    float threatUntil=-1, arrival;
    int threatFrame=-1;
    // ロール後の残光や、赤リングの加速だけが残る時間は防御に含めない。
    bool RollCovers(float seconds) => model.Rolling && model.RollAge+seconds < Airframe.RollDuration;
    internal bool RollGuard => RollCovers(0);
    public bool Incoming => Time.time<threatUntil && Time.time<arrival && !Recovering && !RocketActive &&
                            controlEnabled && !RollCovers(arrival-Time.time);
    public float TimeToContact => Incoming ? Mathf.Max(0,arrival-Time.time) : float.PositiveInfinity;

    // 飛行中の弾だけが通知する。複数の相手から届く警告は最も近い一発にまとめる。
    internal void AlertIncoming(float seconds)
    {
        if (seconds<=0 || seconds>AlertWindow || !controlEnabled || Recovering || RocketActive || RollCovers(seconds)) return;
        if (threatFrame!=Time.frameCount) arrival=Time.time+seconds;
        else arrival=Mathf.Min(arrival,Time.time+seconds);
        threatFrame=Time.frameCount;
        threatUntil=Time.time+Mathf.Max(.075f,Time.deltaTime*1.5f);
    }

    public int Blocks { get; private set; }
    int lastBeamBlockFrame=-2;
    float ricochetAt=-1;
    internal bool BlockWeapon(Vector3 approach, WeaponSpec weapon)
    {
        // ロールとロケットの自動防御は、手動バリアの実績には加算しない。
        if (RollGuard)
        {
            if (!weapon.Missile) ricochetAt=Time.time;
            return true;
        }
        if (RocketActive)
        {
            shield.Contact(approach);
            return true;
        }
        // 手動バリアも全方向を防ぐ。着弾方向は球面の発光位置だけに使う。
        if (!BarrierActive) return false;
        bool continuous=weapon==WeaponSpec.Beam;
        // ビームを防ぎ続けている間は演出を更新し、実績には最初の1回だけ加算。
        if (!continuous || Time.frameCount-lastBeamBlockFrame>1) Blocks++;
        if (continuous) lastBeamBlockFrame=Time.frameCount;
        shield.Contact(approach);
        return true;
    }
    // 基地の砲撃は全方向を防ぐ。ライバルの攻撃を防ぐ実績には加算しない。
    bool BlockBattery(Vector3 approach)
    {
        if(!BarrierActive && !RocketActive) return false;
        shield.Contact(approach);
        return true;
    }
    // 残量があれば短押し1回分で再始動。使い切った時だけ満充電までロックする。
    const float TapDuration = .25f;
    float StartEnergy => Mathf.Min(maxEnergy, boostDrain * TapDuration);
    public bool BoostReady => !BoostOverheated && Energy > 0f && (manualBoost || Energy >= StartEnergy);
    public float BoostRecoverySeconds => BoostReady ? 0f : Mathf.Max(0, regenWait) +
        Mathf.Max(0, (BoostOverheated ? maxEnergy : StartEnergy) - Energy) / BoostRegenRate;
    public float SteerVisual { get; private set; }
    public float Impact { get; private set; }
    public float KmH => Speed * 3.6f;
    public bool Drifting { get; private set; }
    public float DriftAngle { get; private set; }
    public bool Braking { get; private set; }
    public int WallHits { get; private set; }
    public int DriftBoosts { get; private set; }
    public float hoverHeight => 0f;

    public Vector3 MoveDir { get; private set; } = Vector3.forward;
    public Vector3 Velocity => MoveDir * Speed;
    public float TubeAmount { get; private set; }   // 1ならチューブの中
    public Vector3 ShipUp { get; private set; } = Vector3.up;
    // 操縦の基準の傾き（ラジアン）。筒では内壁に合わせ、出口から最短方向にロールする。
    public float ControlRoll { get; private set; }
    public bool OnWall { get; private set; }

    float entryAngle, exitRoll, exitElapsed, exitDuration, exitBankYaw;
    float regenWait, boostTapLeft;
    bool queuedBoost;
    float driftDir, driftTime, driftEntry, driftArc;
    bool driftReady;
    float driftCueAt=-1;
    float driftGrace;
    float apexUntil=-1;
    public bool ApexQueued => Time.time<apexUntil;
    public int ApexPasses { get; private set; }
    // 中断しても元の終了までは再点火しない。バリアの防御入力は常に受け付ける。
    public float DriftExitUntil { get; private set; } = -1;
    float driftTurn, driftTurboSpeed;
    bool waitDriftRelease;
    internal bool DriftLocked => Time.time<DriftExitUntil || waitDriftRelease;
    internal bool DriftTurboActive => driftTurboSpeed>0 && Time.time<DriftExitUntil;
    internal float DriftTurboLight => DriftTurboActive ? Mathf.Clamp01((DriftExitUntil-Time.time)/.22f) : 0;

    // 旋回半径が小さいほど中心線の同じ角度を短い距離で回れる。
    // 極小半径やコース外の異常値で進行が発散しないよう、倍率を制限する。
    public float ArcFactor => OnWall ? 1 : 1/(1-Mathf.Clamp(track.CurvatureH(Progress)*X,-.34f,.38f));
    float pitchVisual;
    Airframe model;
    internal Color ExhaustColor => model.ExhaustColor;
    internal MeshFilter Body => model.Body;
    internal void DrawProtection(ShotTrails trails, bool player)
    {
        shield?.DrawArcs(trails,player);
        if (player)
        {
            float charge=DriftChargeLight;
            if (charge>=1 && driftCueAt<0) driftCueAt=Time.time;
            if (charge>0) trails.DriftCharge(model,charge,charge>=1 ? Time.time-driftCueAt : -1);
        }
        if (model.Ignition>0) trails.IgnitionBurst(model,DriftTurboActive,player);
        if (DriftTurboActive) trails.DriftWake(this,model.WingTip,player);
        if (model.Rolling) trails.RollWake(transform, model, player);
        float age=Time.time-ricochetAt;
        if (model.Rolling && age<.14f) trails.Ricochet(transform,model,age);
    }

    public void ApplySpec(ShipSpec s,bool isPlayer)
    {
        spec = s;
        float ac = s.accel / 100f, ha = s.handling / 100f;
        maxSpeed = s.maxSpeed;
        boostMaxSpeed = s.boostMaxSpeed;
        accelRate = BaseAccel * ac;
        turnRate = BaseTurn * ha;
        pitchRate = BasePitch * ha;
        Armor = s.armor / 100f;
        maxEnergy = s.capacity;
        if (!controlEnabled) { Energy = maxEnergy; Hull = MaxHull; BoostOverheated = false; }
        model.Select(s,isPlayer ? FlightRewards.Paint(s.hull) : 0);
        if (usePlayerInput && shield == null) shield = new LaunchShield(transform);
    }

    internal void RefreshPaint() => model.Paint(spec,FlightRewards.Paint(spec.hull));

    public void StartRocket() => IgniteRocket(RocketDuration);

    // GOと再出撃で加速・防御の開始およびキャンセル条件を共用する。
    void IgniteRocket(float duration)
    {
        shield ??= new LaunchShield(transform);
        BarrierActive=false;
        threatUntil=-1;
        manualBoost = false;
        launchTime=Time.time;
        driftTurboSpeed=0;
        rocketLength = duration;
        rocketEnd = Time.time + duration;
        Speed = Mathf.Max(Speed, boostMaxSpeed * .43f);
        boostTapLeft = 0;
        queuedBoost = false;
    }

    // バリアで吸収した場合は、失速・振動・命中の通知を発生させない。
    public bool TakeHit(float damage,bool keepFraction=false,bool feedback=true,WeaponSpec source=null)
    {
        if (RocketActive || Recovering || damage <= 0 || Progress >= FinishDistance) return false;
        Speed = Mathf.Max(0f, Speed - HitSlow * damage / Armor);
        if (feedback)
        {
            RecordHit(source?.HitKind ?? ImpactKind.Projectile);
            HitFlash = 1f;
            Impact = Mathf.Max(Impact, 0.25f);
        }
        // 機関銃は1発3.5、ビームは照射時間分の端数を保持し、丸めで総ダメージが変わるのを防ぐ。
        float loss=damage*DamagePerPoint;
        float before=Hull;
        Hull = Mathf.Max(0,Hull - (keepFraction?loss:Mathf.RoundToInt(loss)));
        if (Hull <= 0) BeginRecovery();
        else if (Hull<before)
        {
            if (Time.time-lastWound>.36f)
            {
                volleyStart=Time.time;
                HullBeforeVolley=before;
            }
            lastWound=Time.time;
            model.SetHeat(WeaponFlash*(usePlayerInput ? 1 : .64f));
        }
        return true;
    }

    // 機体同士がぶつかったときの押し合い
    public void Push(float dx, float dy, float speedScale)
    {
        if (OnWall)
        {
            ControlRoll += Vector2.Dot(new Vector2(dx,dy), ControlRight)/(Track.TubeR-rideGap);
            var p = -ControlUp*(Track.TubeR-rideGap);
            X=p.x; Y=p.y;
        }
        else
        {
            if(track.ForkAt(Progress,out var fork))
            {
                if(fork.vertical) dy=Mathf.Sign(Y)*Mathf.Max(fork.Span+10,Mathf.Sign(Y)*(Y+dy))-Y;
                else dx=Mathf.Sign(X)*Mathf.Max(fork.Span+10,Mathf.Sign(X)*(X+dx))-X;
            }
            if(track.CourseId==Track.Night && Branch!=0)
            {
                var bounds=track.FlightBounds(Progress,Y,out float center);
                dy=Mathf.Clamp(Y+dy,center-bounds.y,center+bounds.y)-Y;
            }
            float min=track.Divider(Progress);
            X=min>0 ? Mathf.Sign(X)*Mathf.Max(min,Mathf.Sign(X)*(X+dx)) : X+dx;
            Y+=dy;
        }
        Speed *= speedScale;
    }

    public void Init(Track t, float startProgress, float startX = 0f)
    {
        track = t;
        Progress = startProgress;
        X = startX;
        Y = t.CourseId switch { Track.HighriseId=>-4, Track.Night=>-26-Track.NightLift, Track.Dunes=>-16, _=>-40 };
        if(t.CourseId==Track.HighriseId) t.RegisterFlyer(this);
        Energy = maxEnergy;
        model = new Airframe(transform);
        UpdateTransform();
    }

    // 操縦の基準（傾き込み）での右と上を、コースの左右・上下の成分で返す
    static Vector2 RightOf(float roll) => new Vector2(Mathf.Cos(roll), Mathf.Sin(roll));
    static Vector2 UpOf(float roll) => new Vector2(-Mathf.Sin(roll), Mathf.Cos(roll));
    public Vector2 ControlRight => RightOf(ControlRoll);
    public Vector2 ControlUp => UpOf(ControlRoll);

    void OnApplicationFocus(bool focused)
    {
        if (!focused) { boostTapLeft = 0; queuedBoost = false; }
    }

    void UpdateBoost(float dt)
    {
        if (BarrierActive || !controlEnabled) rocketEnd = gateEnd = -1f;
        if (BarrierActive || !controlEnabled || Progress>=FinishDistance) driftTurboSpeed=0;
        // ロケット発進と都市の加速レーンは自動噴射のみ。リング中は通常どおり入力を受ける。
        if (BarrierActive || AutoBoostOnly || BoostOverheated)
        {
            manualBoost = queuedBoost = false;
            boostTapLeft = 0;
            return;
        }
        bool held = controlEnabled && input.boost;
        if (!controlEnabled || !usePlayerInput)
        {
            boostTapLeft = 0;
            queuedBoost = false;
            manualBoost = held && BoostReady;
            return;
        }

        // 回復間際だけ入力を予約。早く離した後に時間をおいて勝手に加速させない。
        if (ShipInput.BoostPressed && BoostRecoverySeconds <= .15f) queuedBoost = true;
        if (!held && ShipInput.LeftBoostButton)
        {
            boostTapLeft = 0;
            queuedBoost = false;
        }
        if (!BoostReady)
        {
            manualBoost = false;
            boostTapLeft = 0;
            return;
        }
        if (queuedBoost || (held && !manualBoost))
        {
            boostTapLeft = TapDuration;
            queuedBoost = false;
        }
        manualBoost = held || boostTapLeft > .0001f;
        boostTapLeft = Mathf.Max(0, boostTapLeft - dt);
    }

    void SpendEnergy(float amount)
    {
        Energy=Mathf.Max(0,Energy-amount);
        regenWait=regenDelay;
        if (Energy>.0001f) return;
        Energy=boostTapLeft=0;
        BoostOverheated=true;
        requireBarrierRelease=BarrierActive;
        BarrierActive=manualBoost=queuedBoost=false;
    }

    void UpdateEnergy(float dt)
    {
        // ターボは成功時の定額払い。噴射中の二重消費と自然回復を止める。
        if (RocketActive) return;
        if (DriftTurboActive)
        {
            regenWait=Mathf.Max(0,regenWait-dt);
            return;
        }
        if (manualBoost || BarrierActive)
        {
            SpendEnergy(boostDrain*dt);
            return;
        }
        if (regenWait > 0)
        {
            float wait = Mathf.Min(dt, regenWait);
            regenWait -= wait;
            dt -= wait;
        }
        Energy = Mathf.Min(maxEnergy, Energy + BoostRegenRate * dt);
        if (Energy >= maxEnergy) BoostOverheated = false;
    }

    void CheckGate(float from, Vector2 previous)
    {
        if (!controlEnabled || from >= FinishDistance) return;
        int index=track.CrossedBoostIndex(from,Progress,previous,new Vector2(X,Y));
        if(index<0) return;
        var gate=track.BoostGates[index];
        if(BarrierActive && !gate.apex) return;
        if(gate.arch) ArchPasses++;
        if(gate.apex)
        {
            ApexPasses++;
            // イン側のリングは、通過と同時にバリアを解除できなくても立ち上がりに使える。
            if(BarrierActive) { apexUntil=Time.time+.65f; return; }
        }
        IgniteGate(gate.super);
        if(track.CourseId==Track.Night) BreakLock(gate.s);
    }

    void IgniteGate(bool extended=false, bool ring=true)
    {
        driftTurboSpeed=0; // リングの加速に切り替え、倍率を合算しない。
        apexUntil=-1;
        // 赤から隣の黄色列へ移っても、加速中に実際に拾ったリングをつなぐ。
        bool linked=ring && lastWasRing && GateActive;
        lastWasRing=ring;
        GateStreak=linked ? GateStreak+1 : 1;
        BestGateStreak=Mathf.Max(BestGateStreak,GateStreak);
        GatePasses++;
        LastGateSuper=extended;
        GatePitch=linked ? GatePitch*Semitone : 1f;
        if(extended) GatePitch=Mathf.Max(SuperPitch,GatePitch);

        launchTime=Time.time;
        if(!linked) superEnd=-1f;
        if(extended)
        {
            superEnd=Time.time+GateDuration*2.5f;
            model.StartRoll(input.steer, OnWall);
        }
        gateEnd=Mathf.Max(superEnd,Time.time+GateDuration);
        // 押したままの通過や、通過直前の短押しもリングに重ねる。
        if(!ring)
        {
            manualBoost = queuedBoost = false;
            boostTapLeft = 0;
        }
        // 連続通過の瞬間に新しい最高速まで押し上げ、次のフレームでもその速度を維持。
        Speed=Mathf.Max(Speed,linked ? TargetSpeed : .90f*boostMaxSpeed*speedMul);
    }

    void UpdateDrift(float steer,float dt)
    {
        if (!input.barrier) waitDriftRelease=false;
        else if (Time.time<DriftExitUntil) waitDriftRelease=true;
        if (DriftLocked || !controlEnabled || BoostOverheated || Speed<40f || Progress>=FinishDistance)
        {
            Drifting=driftReady=false;
            driftGrace=0;
            return;
        }
        if (!Drifting && !driftReady && BarrierActive && Mathf.Abs(steer)>.6f && Speed>60f)
        {
            Drifting=true;
            driftCueAt=-1;
            driftDir=Mathf.Sign(steer);
            driftTime=driftArc=driftTurn=0;
            driftEntry=Speed;
        }
        if (Drifting)
        {
            if (BarrierActive && Mathf.Abs(steer)>=.3f)
            {
                driftTime+=dt;
                float k=track.CurvatureH(Progress);
                if (!OnWall && k*steer>0)
                {
                    float angle=Mathf.Abs(k)*Speed*dt;
                    driftTurn+=angle;
                    if (k*X>.10f) driftArc+=angle;
                }
                return;
            }
            // スティックが先に戻っても成立を保持し、指を離す時間差による急減速を防ぐ。
            driftReady |= DriftCharged || CleanDrift;
            Drifting=false;
            driftGrace=driftReady ? DriftBrakeGrace : 0;
        }
        if (BarrierActive) return;
        if (driftReady && CanIgniteDrift) ExitDrift();
        driftReady=false;
        driftGrace=0;
    }

    internal bool DriftCharged => Drifting && driftTime+.00001f>=DriftChargeTime;
    bool CleanDrift => driftArc>.24f && Mathf.Abs(Yaw)<.39f && driftEntry>Speed;
    bool CanIgniteDrift => !Boosting && Energy+.0001f>=DriftTurboCost;

    // 入力を離す直前の判定。スティックを先に戻した時の成立も保持する。
    // APEX待機中は解除でリングが先に点火するため、ターボの合図は出さない。
    float DriftChargeLight
    {
        get
        {
            if ((!Drifting && !driftReady) || !BarrierActive || !controlEnabled || Recovering ||
                DriftLocked || Speed<40f || Progress>=FinishDistance || ApexQueued ||
                input.boost || !CanIgniteDrift || DriftTargetSpeed()<=Speed) return 0;
            if (driftReady || DriftCharged || CleanDrift) return 1;
            return .68f*Mathf.SmoothStep(0,1,driftTime/DriftChargeTime);
        }
    }

    // 衝突したまま離しても追加消費しない。既に点火した場合は再点火の制限だけ残す。
    void InterruptDrift()
    {
        if (Drifting || driftReady) waitDriftRelease=true;
        Drifting=driftReady=false;
        driftGrace=driftTurboSpeed=0;
    }

    float DriftTargetSpeed()
    {
        // 直線の切り返しは小さく、実際に曲がった角度とイン側の走行で伸ばす。
        float bend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.055f,driftTurn));
        float bonus=CleanDrift ? 1f : 0f;
        float peak=boostMaxSpeed*(1.09f+.11f*bonus)*speedMul;
        return Mathf.Lerp(maxSpeed+driftExitBoost,peak,bend);
    }

    void ExitDrift()
    {
        float target=DriftTargetSpeed();
        if (target<=Speed) return;
        driftTurboSpeed=target;
        DriftExitUntil=Time.time+DriftTurboDuration;
        launchTime=jetStart=Time.time;
        SpendEnergy(DriftTurboCost);
        Speed=Mathf.Max(Speed,Mathf.Min(Speed+driftExitBoost,driftTurboSpeed));
        DriftBoosts++;
    }

    void UpdateSpeed(float dt)
    {
        if (BarrierActive)
        {
            float scale=Drifting || driftGrace>0 ? driftBrakeScale * (driftArc>0 ? .56f : 1) : 1f;
            driftGrace=Mathf.Max(0,driftGrace-dt);
            Speed=Mathf.Max(0,Speed-brakePower*scale*dt);
            return;
        }
        if (!controlEnabled) return;
        if (DriftTurboActive)
        {
            // 終端は巡航へ滑らかに戻す。ターボが切れた後に高速を何秒も持ち越さない。
            float weight=Mathf.SmoothStep(0,1,(DriftExitUntil-Time.time)/.30f);
            float targetSpeed=Mathf.Lerp(Mathf.Min(maxSpeed*speedMul*1.15f,driftTurboSpeed),driftTurboSpeed,weight);
            if (Speed<targetSpeed || weight<1)
                Speed=Mathf.Lerp(Speed,targetSpeed,1-Mathf.Exp(-12f*dt));
            else Speed=Mathf.MoveTowards(Speed,targetSpeed,22f*Track.Pace*dt);
            return;
        }
        float target = TargetSpeed;
        if (Speed < target)
        {
            // 黄色の短い加速中にも、重ねた分の速度まで伸ばせるようにする。
            float rate = BoostStacked ? 2.1f : Boosting ? 1.3f : accelRate;
            Speed += ((target - Speed) * rate + (Boosting ? 15f : 4f) * Track.Pace) * dt;
            Speed = Mathf.Min(Speed, target);
        }
        else Speed = Mathf.MoveTowards(Speed, target, 22f * Track.Pace * dt);
    }

    void LeaveTube()
    {
        // 何周していても半回転以内。出口で見た目だけを先に水平にしない。
        exitRoll = ControlRoll = Mathf.DeltaAngle(0, ControlRoll*Mathf.Rad2Deg)*Mathf.Deg2Rad;
        exitElapsed = 0;
        exitDuration = .32f + .78f * Mathf.Abs(exitRoll)/Mathf.PI;
        exitBankYaw = Yaw;
        Yaw = Pitch = 0;
        driftDir = DriftAngle = SteerVisual = pitchVisual = 0;
    }

    void LevelOut(float dt)
    {
        if (exitDuration <= 0) return;
        exitElapsed += dt;
        float next = Mathf.SmoothStep(exitRoll, 0, exitElapsed/exitDuration);
        // 既に飛んでいる方向を保ち、入力軸だけを画面の上下左右に合わせ直す。
        Vector2 heading = ControlRight*(Mathf.Sin(Yaw)*Mathf.Cos(Pitch)) + ControlUp*Mathf.Sin(Pitch);
        float forward = Mathf.Cos(Yaw)*Mathf.Cos(Pitch);
        ControlRoll = next;
        Yaw = Mathf.Atan2(Vector2.Dot(heading,ControlRight), forward);
        Pitch = Mathf.Asin(Mathf.Clamp(Vector2.Dot(heading,ControlUp),-1,1));
        if (exitElapsed >= exitDuration) { ControlRoll=0; exitDuration=0; }
    }

    void Update()
    {
        if (Time.timeScale == 0) return;
        if (Recovering) { UpdateRecovery(); return; }
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        RepairFlash = Mathf.Max(0, RepairFlash-Time.deltaTime);

        if (usePlayerInput)
        {
            input.steer = ShipInput.Steer; input.lift = ShipInput.Lift;
            input.boost = ShipInput.Boost; input.barrier = ShipInput.Barrier; input.fire = ShipInput.Fire;
        }
        model.SetCover(OnWall,dt);
        HitFlash = Mathf.MoveTowards(HitFlash, 0f, dt * 4f);
        model.SetHeat(WeaponFlash*(usePlayerInput ? 1 : .64f));
        Impact = Mathf.MoveTowards(Impact, 0f, dt * 3f);
        float steer = controlEnabled ? Mathf.Clamp(input.steer, -1f, 1f) : 0f;
        float lift = controlEnabled ? Mathf.Clamp(input.lift, -1f, 1f) : 0f;
        // 冷却中や再入力待ちには、減速もリングのキャンセルも発生しない。
        bool held = controlEnabled && input.barrier;
        if(!held) requireBarrierRelease=false;
        else if(BoostOverheated) requireBarrierRelease=true;
        BarrierActive=held && BarrierReady;
        if(BarrierActive) shield ??= new LaunchShield(transform);
        if(ApexQueued && !BarrierActive && controlEnabled && !RocketActive) IgniteGate();
        bool wasActive=manualBoost;
        UpdateBoost(dt);
        if (manualBoost && !wasActive) launchTime=jetStart=Time.time;
        UpdateEnergy(dt);

        UpdateDrift(steer,dt);
        Braking = BarrierActive && !Drifting;

        UpdateSpeed(dt);

        // --- 機首の向き: スティックで回す。コースが曲がると、相対的に機首がコースからずれていく ---
        float from=Progress;
        Vector2 previous=new Vector2(X,Y);
        TubeAmount = track.TubeAmount(Progress);
        if (OnWall)
        {
            // 走行方向と壁の接線を合わせ、左右を離すと現在の角度で直進する。
            float radius = Track.TubeR - rideGap;
            float lateral = Mathf.Min(Speed*.72f, radius*orbitRate*(Drifting?1.32f:1f))*steer;
            Yaw = Mathf.Asin(lateral / Mathf.Max(Speed,.01f));
            Pitch = 0;
            ControlRoll += lateral*dt/radius;
            Progress += Speed*Mathf.Cos(Yaw)*dt;
            var pinned = -ControlUp*radius;
            X=pinned.x; Y=pinned.y;
            TubeAmount=track.TubeAmount(Progress);
            OnWall=track.InTube(Progress);
            if (!OnWall) LeaveTube();
            CheckGate(from,previous);
            CheckRepair(from,previous);
            UpdateTransform();
            return;
        }
        LevelOut(dt);
        float entry=track.RideWeight(Progress);
        Vector2 rc = RightOf(ControlRoll), uc = UpOf(ControlRoll);
        float kh = track.CurvatureH(Progress), kv = track.CurvatureV(Progress);
        float advance=Speed*ArcFactor;
        Vector2 curveWorld = new Vector2(-kh, -kv) * (advance*Mathf.Cos(Yaw)*Mathf.Cos(Pitch));
        CurveYawRate = Vector2.Dot(curveWorld, rc);
        CurvePitchRate = Vector2.Dot(curveWorld, uc);
        float turn = turnRate * (Drifting ? driftSideBonus : 1f);
        float yaw = Yaw + (steer * turn + CurveYawRate) * dt;
        float pitch = Pitch + (lift * pitchRate + CurvePitchRate) * dt;

        // 壁のすぐ近くだけ、外へ向かう機首を少しコースの向きへ戻す（普段は効かない）
        Vector2 pos = new Vector2(X, Y);
        Vector2 bd = track.FlightBounds(Progress,Y,out float centerY);
        float pw = track.BoundsPower(Progress);
        Vector2 local=pos-Vector2.up*centerY;
        float q = Track.BoundsRatio(local, bd, pw);
        if (q > 0.8f)
        {
            Vector2 n = Track.BoundsNormal(local, bd, pw);
            float near = Mathf.InverseLerp(0.8f, 1f, q);
            float ny = Vector2.Dot(n, rc), np = Vector2.Dot(n, uc);
            if (yaw * ny > 0f) yaw -= yaw * wallAssist * near * Mathf.Abs(ny) * dt;
            if (pitch * np > 0f) pitch -= pitch * wallAssist * near * Mathf.Abs(np) * dt;
        }
        Yaw = Mathf.Clamp(yaw, -maxYaw, maxYaw);
        Pitch = Mathf.Clamp(pitch, -maxPitch, maxPitch);

        // --- 移動 ---
        float cp = Mathf.Cos(Pitch);
        Vector2 heading = rc * (Mathf.Sin(Yaw) * cp) + uc * Mathf.Sin(Pitch); // 横・縦へ進む割合
        pos += heading * Speed * dt;
        if(recoil.sqrMagnitude>.0001f)
        {
            Vector2 shift=recoil*(1-Mathf.Exp(-7.5f*dt));
            pos+=shift;
            recoil-=shift;
        }
        if(track.ForkAt(Progress,out var fork))
        {
            // 支流を横切る余分な距離と、右側の迂回分を進捗に反映。
            float slope=(new Track.Fork(fork.vertical,fork.distance+1)).Span-fork.Span;
            advance/=Mathf.Sqrt(1+slope*slope);
            if(!fork.vertical && X>0) advance*=.942f;
        }
        Progress += advance * Mathf.Cos(Yaw) * cp * dt;
        if(track.CourseId==Track.Split) FollowFork(from,previous,ref pos);

        // 入口の手前で最も近い内壁へ。中央から入る場合は下側を選ぶ。
        float next=track.RideWeight(Progress);
        if(next>0)
        {
            exitDuration=0;
            if (entry<=0) entryAngle = pos.magnitude>10 ? Mathf.Atan2(pos.x,-pos.y) : 0;
            float f = Mathf.InverseLerp(entry,1f,next);
            ControlRoll = entryAngle * next;
            pos = Vector2.Lerp(pos, -UpOf(entryAngle)*(Track.TubeR-rideGap),f);
            Yaw *= 1-f; Pitch *= 1-f;
            OnWall=track.InTube(Progress);
            if(OnWall)
            {
                ControlRoll=entryAngle;
                pos=-ControlUp*(Track.TubeR-rideGap);
                Yaw=Pitch=DriftAngle=0;
            }
        }
        TubeAmount=track.TubeAmount(Progress);

        // --- 見えない壁: 止めずに沿って滑らせる。浅い角度は少し、正面からは大きく減速 ---
        bd = track.FlightBounds(Progress,previous.y,out centerY);
        pw = track.BoundsPower(Progress);
        local=pos-Vector2.up*centerY;
        q = Track.BoundsRatio(local, bd, pw);
        if (q > 1f)
        {
            local /= q;
            pos=local+Vector2.up*centerY;
            Vector2 n = Track.BoundsNormal(local, bd, pw);
            rc = RightOf(ControlRoll); uc = UpOf(ControlRoll);
            Vector2 mv = rc * Mathf.Sin(Yaw) + uc * Mathf.Sin(Pitch);
            float o = Vector2.Dot(mv, n); // 壁へ向かう角度（0=沿っている、1=真正面）
            if (o > 0f)
            {
                if (!RocketActive)
                {
                    driftArc=0;
                    driftEntry=0;
                    Speed *= 1f - Mathf.Clamp01(o * o * 0.6f);
                    if (o > 0.25f)
                    {
                        InterruptDrift();
                        WallHits++; Impact = Mathf.Clamp01(o * 1.5f);
                        if(track.CourseId==Track.HighriseId && Mathf.Abs(n.x)>.8f && TubeAmount<.05f && Time.time>=wallSafe)
                        {
                            ObstacleImpact(3,.05f,-n);
                            wallSafe=Time.time+2.5f;
                            if(Recovering) return;
                        }
                    }
                }
                RemoveOutward(n);
            }
        }
        X = pos.x; Y = pos.y;
        PassFeature(from,previous);
        if(Recovering) return;
        bool hitObstacle=PassHazards(from,previous);
        if(Recovering) return;
        // 岩に弾かれた後の座標で、同じ断面のリングを拾わせない。
        if(!hitObstacle) CheckGate(from,previous);
        if(track.CourseId==Track.Night)
        {
            ScanPatrol();
            PassBattery(from,previous,dt);
            if(Recovering) return;
        }
        CheckRepair(from,previous);
        if(track.Meteors.Length!=0)
        {
            PassMeteors(from,previous);
            if(Recovering) return;
        }

        float targetDrift = Drifting ? driftDir * 0.55f : 0f;
        DriftAngle = Mathf.Lerp(DriftAngle, targetDrift, 1f - Mathf.Exp(-(Drifting ? 6f : 4f) * dt));
        SteerVisual = Mathf.Lerp(SteerVisual, steer, 1f - Mathf.Exp(-8f * dt));
        pitchVisual = Mathf.Lerp(pitchVisual, lift, 1f - Mathf.Exp(-6f * dt));
        UpdateTransform();
    }

    public float CurveYawRate { get; private set; }   // コースの曲がりで機首がずれていく速さ（CPU用）
    public float CurvePitchRate { get; private set; }

    // 機首の向きから、外向き(n: コースの左右・上下)の成分を取り除く（壁に沿う向きにする）
    void RemoveOutward(Vector2 n)
    {
        Vector2 rc = RightOf(ControlRoll), uc = UpOf(ControlRoll);
        Vector2 mv = rc * Mathf.Sin(Yaw) + uc * Mathf.Sin(Pitch);
        float o = Vector2.Dot(mv, n);
        if (o <= 0f) return;
        mv -= n * o;
        Yaw = Mathf.Asin(Mathf.Clamp(Vector2.Dot(mv, rc), -0.95f, 0.95f));
        Pitch = Mathf.Asin(Mathf.Clamp(Vector2.Dot(mv, uc), -0.95f, 0.95f));
    }

    // コースに対する角度から、世界の向きを求める（操縦の基準の傾き込み）
    public Vector3 DirFromAngles(float s, float yaw, float pitch)
    {
        track.Frame(s, out _, out var f, out var r, out var u);
        Vector2 rc = RightOf(ControlRoll), uc = UpOf(ControlRoll);
        Vector3 right = r * rc.x + u * rc.y;
        Vector3 upv = r * uc.x + u * uc.y;
        return (Mathf.Cos(pitch) * (Mathf.Cos(yaw) * f + Mathf.Sin(yaw) * right) + Mathf.Sin(pitch) * upv).normalized;
    }

    void UpdateTransform()
    {
        track.Frame(Progress, out var p, out var f, out var r, out var u);
        float bob = OnWall ? 0f : Mathf.Sin(Time.time * 2.3f) * 0.12f;
        Vector2 uc = UpOf(ControlRoll);
        Vector3 shipUp = (r * uc.x + u * uc.y).normalized;
        transform.position = p + r * X + u * Y + shipUp * bob;
        MoveDir = DirFromAngles(Progress, Yaw, Pitch);
        float turnOut = exitDuration>0 ? exitBankYaw * (1f-Mathf.SmoothStep(0,1,exitElapsed/.26f)) : 0;
        Vector3 bodyDir = DirFromAngles(Progress, Yaw + DriftAngle + turnOut, Pitch);
        float roll = OnWall ? 0 : -SteerVisual * 35f - DriftAngle * Mathf.Rad2Deg * 0.5f;
        ShipUp = shipUp;
        transform.rotation = Quaternion.LookRotation(bodyDir, shipUp) * Quaternion.Euler(OnWall ? 0 : -pitchVisual * 6f, 0f, roll);

        float jetAge=manualBoost || DriftTurboActive ? Time.time-jetStart : -1;
        model.Drive(Speed/maxSpeed,Boosting,Braking || Drifting,ThrustPulse,DriftTurboLight,jetAge);
        shield?.Draw(RocketFraction,BarrierActive);
    }
}
