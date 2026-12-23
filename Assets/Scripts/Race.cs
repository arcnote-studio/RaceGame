using UnityEngine;

// レースに出ている1機ぶんの記録（点数・通過したチェックポイント・順位）
public class Racer
{
    public string name;
    public HoverShip ship;
    public MainCannon gun;
    public AIPilot ai;
    public bool isPlayer;

    public int cp;              // 通過したチェックポイントの数（1周4つ×3周=12でゴール）
    public const int KnockoutPoints = 500, FullHullPoints = 500;
    public int cpScore, finishBonus;
    public int targetsDestroyed { get; private set; }
    public int Knockouts { get; private set; }
    public int targetScore { get; private set; }
    public int KnockoutScore => Knockouts * KnockoutPoints;
    // 回復リングを満タンで通った分も、順位点と同じ「通過点」にまとめる。
    public int PassageScore => cpScore + (ship!=null ? ship.FullHullPasses * FullHullPoints : 0);
    public int Score => PassageScore + targetScore + KnockoutScore + finishBonus;
    public bool finished;
    public int finishPos;       // ゴールした順（1から）
    public float finishTime;
    public int position;        // いまのレースの順位（1から）

    // 実際にラインを通過した周だけ記録。打ち切り時に残りのタイムは作らない。
    public readonly int[] lapCentis = new int[GameBootstrap.Laps];
    public int TotalCentis { get; private set; }

    public void RecordLap(int index, float elapsed)
    {
        // 累積タイムを先に丸め、表示する各周の和をゴールタイムと一致させる。
        int split = Mathf.RoundToInt(elapsed * 100f);
        lapCentis[index] = split - TotalCentis;
        TotalCentis = split;
    }

    // プレイヤー用の表示
    public string popup;        // CP通過などの大きめの表示
    public float popupTime;
    public int smallPopupPoints;
    public float smallPopupTime;

    public void DestroyTarget(int points)
    {
        targetsDestroyed++;
        targetScore+=points;
        ShowPoints(points);
    }

    public void KnockOutRival()
    {
        // 撃墜点は上部の撃墜通知にまとめ、照準横には的の得点だけを出す。
        Knockouts++;
    }

    void ShowPoints(int points)
    {
        // 貫通・範囲攻撃で同時に得た分は一度に見せる。
        smallPopupPoints = (smallPopupTime>1f ? smallPopupPoints : 0) + points;
        smallPopupTime = 1.2f;
    }
}

// CPU の操縦。走行順位と目前の攻撃機会から加速する進路を選ぶ。
public class AIPilot : MonoBehaviour
{
    public HoverShip ship;
    public MainCannon gun;
    public GameBootstrap game;
    public float skill = 1f;      // 速さの個性（1前後）
    public float aggression = 1f; // 撃つ頻度の個性
    public float response = 1f;   // 目標進路へ機首を戻す速さ

    float laneX, laneY, laneTimer;
    internal int place;
    internal float TargetLookDot { get; private set; } = 1;
    float boostTimer, boostCooldown;
    float burst, fireWait = 1f;
    float reactAt, barrierUntil, nextDefense;
    float driftSteer, nextDrift, driftDeadline;

    internal void Launch(CpuSettings cpu)
    {
        TargetLookDot=cpu.targetLookDot;
        if(cpu.rocketPercent>0 && Random.Range(0,100)<cpu.rocketPercent) ship.StartRocket();
        boostCooldown=cpu.boostRest*Random.Range(.23f,.37f);
    }

    // プレイヤーと同じ警告を受けてから判断する。全弾に反応せず、短いバリア展開のあと間を空ける。
    bool Defend()
    {
        float now=Time.time;
        if (ship.RocketActive || ship.BoostOverheated || ship.Energy<=0)
        {
            reactAt=barrierUntil=0;
            return false;
        }
        if (now<barrierUntil) return true;
        if (!ship.Incoming || now<nextDefense)
        {
            reactAt=0;
            return false;
        }
        if (reactAt==0)
        {
            if (ship.Energy<10 || Random.value>.66f*response)
            {
                nextDefense=now+1.1f;
                return false;
            }
            reactAt=now+Random.Range(.14f,.28f)/response;
        }
        if (now<reactAt || ship.TimeToContact>.24f) return false;
        barrierUntil=now+ship.TimeToContact+.10f;
        nextDefense=barrierUntil+Random.Range(1.1f,2.2f);
        reactAt=boostTimer=0;
        return true;
    }

    float Chase => Mathf.InverseLerp(3,7,place);
    int aimIndex=-1, approachSide;
    float aimPlane=-1;
    float routeEnd=-1;
    bool fastRoute;
    bool wasTurning;

    // いま撃てる相手だけを考慮。高得点の結晶や撃墜間近の相手なら射線を長めに保つ。
    float ShotValue()
    {
        if(gun==null || !gun.HasLock || gun.Overheated || gun.GunEnergy<=25 ||
           (burst<=0 && fireWait>.55f)) return 0;
        if(gun.LockPoints>TargetField.Points || (gun.LockShip!=null && gun.LockShip.LowHull)) return 1;
        return burst>0 ? .8f : .55f;
    }

    // 岩穴・分岐に向かい始めたら途中の順位変動で進路を反転させない。
    bool ChooseRoute(float end,bool preferOther)
    {
        if(ship.Progress>=routeEnd)
        {
            routeEnd=end;
            fastRoute=Chase>=.5f || (ShotValue()==0 && !preferOther);
        }
        return fastRoute;
    }

    // リングは配列順とコース上の順序が異なる。同じ面に複数あれば近くて効果の高い方へ。
    int SelectGate(float station,float look)
    {
        var t=ship.track;
        int best=-1;
        float nearest=look, bestCost=float.PositiveInfinity;
        var pos=new Vector2(ship.X,ship.Y);
        for(int i=0;i<t.BoostGates.Length;i++)
        {
            var gate=t.BoostGates[i];
            float ahead=gate.s-station;
            if(ahead<=0 || ahead>nearest || gate.arch || ship.OnWall!=t.InTube(gate.s)) continue;
            if(t.CourseId is Track.Split or Track.Night && Track.Divided(ship.Branch,t.Branch(gate.s,gate.offset.x,gate.offset.y))) continue;
            float lateral=ship.OnWall
                ? Mathf.Abs(Mathf.DeltaAngle(ship.ControlRoll*Mathf.Rad2Deg,gate.RollDegrees))*Mathf.Deg2Rad*Track.TubeR
                : Vector2.Distance(pos,gate.offset);
            // 残り時間で届かないゲートへ急旋回しない。後続も同じ旋回限界を使う。
            float travel=ahead/Mathf.Max(80,ship.Speed);
            float reach=ship.OnWall ? ship.orbitRate*Track.TubeR*.94f*travel : .45f*ahead;
            if(lateral>Track.BoostRadius+reach) continue;
            float cost=lateral-(gate.super?55:gate.total>1?25:0);
            if(ahead==nearest && cost>=bestCost) continue;
            best=i; bestCost=cost; nearest=ahead;
        }
        return best;
    }

    bool ApproachGate(ref float tx,ref float ty,out float wallAngle)
    {
        wallAngle=0;
        var track=ship.track;
        if(aimPlane<=ship.Progress) aimIndex=-1;
        if(ship.spec==null || ship.Progress<0 || ship.Progress>=ship.LapLimit*track.Length) return false;
        if(!ship.OnWall && track.RideWeight(ship.Progress)>0) return false;
        if(track.CourseId==Track.Dunes && track.Approach(ship.Progress,660,out _)!=null) return false;
        int lap=(int)(ship.Progress/track.Length);
        float station=ship.Progress-lap*track.Length;
        float look=game.Plan.Cpu.gateLook+Chase*92+(ship.OnWall?65:0);
        if(aimIndex<0)
        {
            aimIndex=SelectGate(station,look);
            if(aimIndex<0) return false;
            aimPlane=lap*track.Length+track.BoostGates[aimIndex].s;
        }
        var gate=track.BoostGates[aimIndex];
        if(ship.OnWall!=track.InTube(gate.s)) { aimIndex=-1; return false; }
        // ロックが途中で入る場合も再評価。照準が外れそうな横断だけを遅らせる。
        // 後方は進路を変えずに撃てる相手を狙い、リングへ向かい続ける。
        float shot=ShotValue()*(1-Chase);
        if(shot>0)
        {
            var pos=new Vector2(ship.X,ship.Y);
            float cost=Vector2.Distance(pos,gate.offset);
            float value=gate.super?75:gate.total>1?42:23;
            if(cost*shot>value*.57f)
            {
                tx=ship.X; ty=ship.Y;
                wallAngle=ship.ControlRoll*Mathf.Rad2Deg;
                return ship.OnWall;
            }
        }
        // 同時に狙っても中央の一点に密集しないよう、開口内で機体ごとに少しずらす。
        int lane=((int)ship.spec.hull+lap*3+gate.chain)%8;
        if(ship.OnWall)
        {
            wallAngle=gate.RollDegrees+(lane-3.5f)*3.6f;
            return true;
        }
        float blend=Mathf.SmoothStep(0,1,(look-(aimPlane-ship.Progress))/105);
        var goal=gate.offset+GateOffsets[lane];
        tx=Mathf.Lerp(tx,goal.x,blend);
        ty=Mathf.Lerp(ty,goal.y,blend);
        return false;
    }

    static readonly Vector2[] GateOffsets={
        new(-10,0),new(7,7),new(0,-10),new(-7,7),new(10,0),new(-7,-7),new(0,10),new(7,-7)
    };

    // ブースト速度で進んだ場合、曲がるために必要になる操舵量。直線、立ち上がりを見分ける。
    float TurnDemand(float distance)
    {
        float at=ship.Progress+distance;
        var t=ship.track;
        return ship.boostMaxSpeed*Mathf.Max(Mathf.Abs(t.CurvatureH(at))/ship.turnRate,
                                          Mathf.Abs(t.CurvatureV(at))/ship.pitchRate);
    }

    // カーブ入口だけ深く切り、成立までは必要な分だけ操舵。加速・消費の判定は自機と共通。
    bool TryDrift(float bend,bool blocked)
    {
        float now=Time.time;
        if (blocked || ship.DriftLocked || ship.Boosting || !ship.BarrierReady || ship.OnWall ||
            ship.ApexQueued || ship.Progress<0 || ship.Speed<95)
        {
            driftSteer=0;
            return false;
        }
        if (now>driftDeadline) driftSteer=0;
        if (driftSteer!=0)
        {
            if (ship.DriftCharged || bend*driftSteer<=0 || ship.Yaw*driftSteer>.32f)
            {
                driftSteer=0;
                return false;
            }
            ship.input.steer=driftSteer*Mathf.Clamp(ship.input.steer*driftSteer/ship.driftSideBonus,.32f,1);
            return true;
        }

        if (now<nextDrift || ship.Drifting || ship.TubeAmount>.1f || ship.Speed<112 ||
            ship.Energy<HoverShip.DriftTurboCost+ship.boostDrain*(HoverShip.DriftChargeTime+.05f)+14) return false;

        // 初級でも安全なカーブなら仕掛ける。上級ほど緩いカーブや高速域も使う。
        var (demand,entryLimit,rest)=game.Plan.difficulty switch
        {
            RaceDifficulty.Easy => (.25f,1.08f,44f),
            RaceDifficulty.Normal => (.21f,1.11f,24f),
            RaceDifficulty.Hard => (.16f,1.14f,10f),
            _ => (.14f,1.18f,6f)
        };
        if(ship.Speed>ship.maxSpeed*entryLimit) return false;
        if(Mathf.Abs(bend)<demand || Mathf.Abs(bend)>.76f || Mathf.Abs(ship.Yaw)>.3f ||
           Mathf.Abs(ship.Pitch)>.32f || ship.input.steer*Mathf.Sign(bend)<.12f) return false;
        var track=ship.track;
        float p=ship.Progress;
        Vector2 bd=track.FlightBounds(p,ship.Y,out float center);
        if (Track.BoundsRatio(new Vector2(ship.X,ship.Y-center),bd,track.BoundsPower(p))>.64f ||
            (aimIndex>=0 && aimPlane-p<ship.Speed*1.05f) || track.CurvatureH(p+48)*bend<=0 ||
            track.RideWeight(p+220)>0 || TurnDemand(100)>.88f || TurnDemand(230)>.85f ||
            track.NearFeature(p,360,0,out _,out _) || track.NextMeteor(p,360,out _)!=null) return false;

        nextDrift=now+rest;
        driftDeadline=now+HoverShip.DriftChargeTime+.15f;
        driftSteer=Mathf.Sign(bend);
        ship.input.steer=driftSteer*.66f;
        return true;
    }

    bool UseBoost(float dt,float bend,bool hazard)
    {
        boostCooldown-=dt;
        float remaining=ship.track.Length*ship.LapLimit-ship.Progress;
        bool exit=wasTurning && Mathf.Abs(bend)<.54f;
        if(Mathf.Abs(bend)>.74f || ship.Drifting) wasTurning=true;
        else if(exit) wasTurning=false;
        if(ship.input.barrier || ship.Drifting || ship.AutoBoostOnly || !ship.BoostReady ||
           hazard || (!ship.OnWall && Mathf.Abs(bend)>.92f))
        {
            boostTimer=0;
            return false;
        }

        bool finish=remaining>0 && remaining<ship.boostMaxSpeed*2.1f;
        float reserve=finish?2:17-5*Chase;
        if(ship.Energy<=reserve) { boostTimer=0; return false; }
        float ring=ship.RingRemaining;
        if(boostTimer>0)
        {
            if(ring>0) boostTimer=Mathf.Min(boostTimer,ring);
            boostTimer-=dt;
            return true;
        }

        // リング直前や惰性走行中は温存。通過後は、まだ加速できる時間があれば重ねる。
        if(ring<=0)
        {
            float coast=ship.Energy>=ship.maxEnergy*.92f ? ship.boostMaxSpeed*.92f : ship.maxSpeed*(1.15f+.06f*Chase);
            if(ship.Speed>coast) return false;
            if(aimIndex>=0 && aimPlane-ship.Progress<ship.Speed*.62f) return false;
        }
        else if(ring<.35f && !finish) return false;
        bool slow=ship.Speed<ship.maxSpeed*.81f;
        bool accelerateNow=(exit || slow) && ship.Energy>68 && ship.Progress>0;
        if(!finish && (ship.Energy<57-9*Chase || (boostCooldown>0 && !accelerateNow))) return false;
        if(!ship.OnWall)
        {
            float next=Mathf.Max(TurnDemand(60),TurnDemand(145));
            if(next>.88f || (!finish && !slow && !exit && (next>.62f || TurnDemand(245)>.82f))) return false;
        }

        // 短い区間でも失速後の再加速を優先。時間を決めて押し、実消費と過熱は自機と同じ処理に任せる。
        float span=finish ? 2.2f : Random.Range(1.85f,2.55f)*response;
        if(ring>0) span=Mathf.Min(span,ring);
        span=Mathf.Min(span,(ship.Energy-reserve)/ship.boostDrain);
        boostTimer=span-dt;
        boostCooldown=span+game.Plan.Cpu.boostRest*Random.Range(.86f,1.14f)*(1-.12f*Chase);
        return true;
    }

    // 補正範囲の外にある的も、スティック操作で機首を向けて射線に入れる。
    void LineUpTarget(Vector2 bounds)
    {
        if (gun==null || gun.ApproachTarget is not {alive:true} target || gun.Overheated ||
            gun.GunEnergy<=25 || ship.OnWall || ship.TubeAmount>0) return;
        if (aimIndex>=0 && (Chase>=.5f || aimPlane-ship.Progress<ship.Speed*.75f)) return;
        if (ship.track.NearFeature(ship.Progress,525,0,out _,out _) ||
            ship.track.NextMeteor(ship.Progress,465,out _)!=null) return;
        float centerY=0;
        if(ship.track.CourseId==Track.Night) bounds=ship.track.FlightBounds(ship.Progress,ship.Y,out centerY);
        float edge=Track.BoundsRatio(new Vector2(ship.X,ship.Y-centerY),bounds,ship.track.BoundsPower(ship.Progress));
        float weight=Mathf.Clamp01((.81f-edge)*6);
        if (weight<=0 || Mathf.Abs(ship.Yaw)>.42f || Mathf.Abs(ship.Pitch)>.32f) return;

        var axis=ship.MoveDir;
        var right=Vector3.Cross(ship.ShipUp,axis).normalized;
        var to=(target.Position-ship.transform.position).normalized;
        float gain=6*response;
        float turn=Vector3.Dot(to,right)*gain/ship.turnRate;
        float lift=Vector3.Dot(to,Vector3.Cross(axis,right))*gain/ship.pitchRate;
        ship.input.steer=Mathf.Lerp(ship.input.steer,Mathf.Clamp(turn,-1,1),weight);
        ship.input.lift=Mathf.Lerp(ship.input.lift,Mathf.Clamp(lift,-1,1),weight);
    }

    void Update()
    {
        if (Time.timeScale == 0 || ship == null || !ship.controlEnabled || ship.Recovering) return;
        float dt = Time.deltaTime;
        var track = ship.track;

        // --- 通り道をときどき変える ---
        laneTimer -= dt;
        if (laneTimer <= 0f)
        {
            laneTimer = Random.Range(2.5f, 6f);
            laneX = Random.Range(-0.6f, 0.6f);
            laneY = Random.Range(-0.55f, 0.45f);
        }
        float ahead = ship.Progress + ship.Speed * 0.5f;
        Vector2 bd = track.Bounds2D(ahead);
        float tube = Mathf.Max(track.TubeAmount(ahead), track.TubeAmount(ship.Progress));
        float spread = Mathf.Lerp(0.5f, 0.45f, tube); // チューブでは中央寄りを飛ぶ
        float tx = laneX * bd.x * spread, ty = laneY * bd.y * spread;

        bool approachWall=ApproachGate(ref tx,ref ty,out float gateAngle);
        track.PilotFeature(ship,ref tx,ref ty,ref approachSide,Chase>=.5f);
        bool forking=track.ForkAt(ship.Progress,out var fork,540);
        if(forking)
        {
            // SPLIT FALLS の迂回側には密集した的・高得点の結晶がある。
            bool armed=gun!=null && !gun.Overheated && gun.GunEnergy>55;
            bool rush=ChooseRoute(ship.Progress-fork.distance+Track.ForkLength,armed && place<=3);
            track.PilotFork(ship,fork,ref tx,ref ty,rush);
        }
        if(track.Meteors.Length!=0)
        {
            var safe=track.AvoidMeteor(ship,new Vector2(tx,ty));
            tx=safe.x; ty=safe.y;
        }
        // HUDに入る範囲で反応。操縦が苦手なCPUは回避入力を少し遅く始める。
        float caution=Mathf.InverseLerp(.86f,1.16f,response);
        float range=Mathf.Clamp(ship.Speed*Mathf.Lerp(1.12f,2.38f,caution),178,520);
        if(track.CourseId==Track.Dunes) range=Mathf.Lerp(485,615,caution);
        var hazard=track.Approach(ship.Progress,range,out float gap);
        bool avoid=hazard!=null;
        if(hazard!=null)
        {
            var target=new Vector2(tx,ty);
            bool rush=false;
            if(hazard.kind==Track.Dunes)
            {
                var arch=Track.RockPasses[hazard.index];
                float cross=Vector2.Dot(arch.bypass,new Vector2(ship.X,ship.Y));
                rush=ChooseRoute(ship.Progress+gap,!arch.red && cross>8);
                avoid=!rush || Vector2.Distance(new Vector2(ship.X,ship.Y),arch.center)>18 || gap<165;
            }
            var safe=Vector2.Lerp(target,hazard.Passage(ship,gap,target,rush),Mathf.SmoothStep(0,1,(range-gap)/121));
            tx=safe.x; ty=safe.y;
        }

        bool evade=track.CourseId==Track.Night && ship.AvoidBattery(ref tx,ref ty,caution);
        // 上位で射撃の余裕があれば屋上へ。分岐した後は実際に入った側を優先する。
        if(track.CourseId==Track.Night && Track.RoofAt(track.Wrap(ship.Progress),out var roof))
        {
            float here=track.Wrap(ship.Progress);
            if(here<roof.Merge)
            {
                bool armed=gun!=null && !gun.Overheated && gun.GunEnergy>55;
                bool climb=here<roof.Entry
                    ? !ChooseRoute(ship.Progress+roof.Merge-here,armed && place<=3)
                    : ship.Branch>0;
                if(climb)
                {
                    aimIndex=-1;
                    ty=Track.Hangar.Cruise;
                    tx=laneX*48;
                    if(here<roof.Entry) forking=true;
                }
            }
        }
        // --- 通り道に向かう速さを、スティックの量に直す ---
        Vector2 err = new Vector2(tx - ship.X, ty - ship.Y);
        Vector2 rc = ship.ControlRight, uc = ship.ControlUp;
        float ex = Vector2.Dot(err, rc), ey = Vector2.Dot(err, uc);
        // 通り道へ向かう横・縦の速さを決め、それに必要な機首の向きへスティックを倒す（コースの曲がりの分も先回りして足す）
        float sp = Mathf.Max(ship.Speed, 30f);
        float seek=hazard!=null ? Mathf.Lerp(1.12f,1.84f,caution) : 1.05f;
        float wantYaw = Mathf.Asin(Mathf.Clamp(ex * seek / sp, -0.5f, 0.5f));
        float wantPitch = Mathf.Asin(Mathf.Clamp(ey * seek / sp, -0.5f, 0.5f));
        float correction = 4f * response;
        ship.input.steer = Mathf.Clamp((wantYaw - ship.Yaw) * correction - ship.CurveYawRate / ship.turnRate, -1f, 1f);
        ship.input.lift = Mathf.Clamp((wantPitch - ship.Pitch) * correction - ship.CurvePitchRate / ship.pitchRate, -1f, 1f);
        if(hazard==null && !forking && !evade) LineUpTarget(bd);
        if (ship.OnWall)
        {
            // 筒の中では追い越しのため進路を周方向に分散する。
            float targetAngle = approachWall ? gateAngle : laneX * 270f;
            float limit=approachWall ? .94f : .68f;
            ship.input.steer = Mathf.Clamp(Mathf.DeltaAngle(ship.ControlRoll*Mathf.Rad2Deg,targetAngle)*(track.CourseId==Track.Infinity?.023f:.012f)*response,-limit,limit);
            ship.input.lift=0;
        }
        // 内側の小さい半径では、現在の速度で曲がりきれない短い区間だけドリフトを使う。
        float bend=track.CurvatureH(ship.Progress+sp*.055f)*sp*ship.ArcFactor/ship.turnRate;
        bool corner=!ship.OnWall && !ship.RocketActive && !ship.ApexQueued && ship.Speed>95 &&
                    Mathf.Abs(bend)>1.01f && Mathf.Abs(ship.input.steer)>.62f && bend*ship.input.steer>0;
        bool guard=Defend();
        bool drift=TryDrift(bend,guard || avoid || evade || forking || ship.Incoming || approachWall);
        ship.input.barrier=ship.BarrierReady && (drift || guard || (corner && !ship.DriftLocked));
        if(!drift && ship.input.barrier && !ship.OnWall && Mathf.Abs(ship.input.steer)>.60f)
            ship.input.steer=Mathf.Sign(ship.input.steer)*Mathf.Clamp(Mathf.Abs(bend)/ship.driftSideBonus,.64f,1);

        ship.input.boost=UseBoost(dt,bend,avoid);

        // --- 射撃（前に狙える相手がいれば、短く連射） ---
        fireWait -= dt;
        burst -= dt;
        bool canShoot = gun != null && gun.HasLock && !gun.Overheated && gun.GunEnergy > 25f;
        // EASYは射撃の合間に休む。NORMAL以上はその間にも的を見つけたら狙い直す。
        if (canShoot && gun.AimingAtTarget && game.Plan.difficulty!=RaceDifficulty.Easy)
        {
            ship.input.fire=burst>0 || gun.LockAge>=game.Plan.Cpu.targetReaction;
            return;
        }
        if (canShoot && burst <= 0f && fireWait <= 0f)
        {
            burst = Random.Range(0.4f, 1.1f);
            fireWait = burst + Random.Range(0.8f, 2.5f) / aggression;
        }
        ship.input.fire = canShoot && burst>0 && (!gun.AimingAtTarget || gun.LockAge>=game.Plan.Cpu.targetReaction);
    }
}
