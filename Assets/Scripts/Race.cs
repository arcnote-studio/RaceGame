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

// CPU の操縦。決めた通り道（コースの左右・上下の位置）に向かって飛び、ときどきブーストし、
// 前方に的やほかの機体があれば撃つ。
public class AIPilot : MonoBehaviour
{
    public HoverShip ship;
    public MainCannon gun;
    public GameBootstrap game;
    public float skill = 1f;      // 速さの個性（1前後）
    public float aggression = 1f; // 撃つ頻度の個性
    public float response = 1f;   // 目標進路へ機首を戻す速さ

    float laneX, laneY, laneTimer;
    float boostTimer, boostCooldown = 2f;
    float burst, fireWait = 1f;
    float reactAt, brakeUntil, nextDefense;

    // プレイヤーと同じ警告を受けてから判断する。全弾に反応せず、短い逆噴射のあと間を空ける。
    bool Defend()
    {
        float now=Time.time;
        if (ship.RocketActive || ship.BoostOverheated || ship.Energy<=0)
        {
            reactAt=brakeUntil=0;
            return false;
        }
        if (now<brakeUntil) return true;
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
        brakeUntil=now+ship.TimeToContact+.10f;
        nextDefense=brakeUntil+Random.Range(1.1f,2.2f);
        reactAt=boostTimer=0;
        return true;
    }

    // 峡谷のゲートや連続リングを機体と周ごとに狙い分ける。全員が一点に集まるのを避け、
    // 取る時にも内側と外側に少し間を空ける。使う操作は通常の旋回だけ。
    bool ApproachGate(ref float tx,ref float ty,out float wallAngle)
    {
        wallAngle=0;
        var track=ship.track;
        if(ship.spec==null || ship.Progress<0) return false;
        // 岩の外側を選んだ機体をリングへ引き戻さない。岩の手前は Passage に任せる。
        if(track.CourseId==Track.Dunes && track.Approach(ship.Progress,660,out _)!=null) return false;
        int lap=(int)(ship.Progress/track.Length);
        if(lap>=ship.LapLimit) return false;
        float s=ship.Progress-lap*track.Length;
        for(int i=0;i<track.BoostGates.Length;i++)
        {
            var gate=track.BoostGates[i];
            bool meteor=track.CourseId==Track.MeteorId;
            if(!track.MasterCourse && gate.total==1 && !gate.apex && !meteor && track.CourseId!=Track.JadeRiftId) continue;
            float ahead=gate.s-s;
            if(ahead<=0 || ahead>660f || ship.OnWall!=track.InTube(gate.s)) continue;
            int lane=((int)ship.spec.hull+2*lap+(i-gate.step+1)*5)%8;
            if(track.MasterCourse)
            {
                if(Track.Divided(ship.Branch,track.Branch(gate.s,gate.offset.x,gate.offset.y))) continue;
                lane=((int)ship.spec.hull+lap+gate.chain)%8;
                if(lane>=(gate.super?6:ship.OnWall?5:4)) continue;
                if(ship.OnWall && i+1<track.BoostGates.Length && track.BoostGates[i+1].s==gate.s && lane%2!=0) continue;
                lane%=3;
            }
            else if(lane>=(meteor?5:gate.apex?4:ship.OnWall?3:2)) continue;
            if(ship.OnWall)
            {
                wallAngle=gate.RollDegrees+(lane-1)*12;
                return true;
            }
            if(track.RideWeight(ship.Progress)>0) continue;
            float aim=Mathf.SmoothStep(0,1,(660-ahead)/175);
            float spacing=meteor ? (lane-2)*6 : gate.apex ? (lane-1.5f)*5 : (lane-.5f)*10;
            tx=Mathf.Lerp(tx,gate.offset.x+spacing,aim);
            ty=Mathf.Lerp(ty,gate.offset.y,aim);
            break;
        }
        return false;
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
        track.PilotFeature(ship,ref tx,ref ty);
        if(track.CourseId==Track.Split) track.PilotFork(ship,ref tx,ref ty);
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
        if(hazard!=null)
        {
            var target=new Vector2(tx,ty);
            var safe=Vector2.Lerp(target,hazard.Passage(ship,gap,target),Mathf.SmoothStep(0,1,(range-gap)/121));
            tx=safe.x; ty=safe.y;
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
        ship.input.brake=corner || Defend();
        if(ship.input.brake && !ship.OnWall && Mathf.Abs(ship.input.steer)>.60f)
            ship.input.steer=Mathf.Sign(ship.input.steer)*Mathf.Clamp(Mathf.Abs(bend)/ship.driftSideBonus,.64f,1);

        // --- ブースト（エネルギーに余裕があるとき、ときどき） ---
        boostCooldown -= dt;
        if (boostTimer > 0f) boostTimer -= dt;
        else if (!ship.input.brake && hazard==null && Mathf.Abs(bend)<.66f && boostCooldown <= 0f && ship.BoostReady && !ship.GateActive && ship.Energy > 55f && Random.value < dt * 0.6f)
        {
            boostTimer = Random.Range(1f, 2.2f);
            boostCooldown = Random.Range(3f, 7f);
        }
        ship.input.boost = !ship.input.brake && boostTimer > 0f && ship.BoostReady && ship.Energy > 5f;

        // --- 射撃（前に狙える相手がいれば、短く連射） ---
        fireWait -= dt;
        burst -= dt;
        bool canShoot = gun != null && gun.HasLock && !gun.Overheated && gun.GunEnergy > 25f;
        if (canShoot && burst <= 0f && fireWait <= 0f)
        {
            burst = Random.Range(0.4f, 1.1f);
            fireWait = burst + Random.Range(0.8f, 2.5f) / aggression;
        }
        ship.input.fire = canShoot && burst > 0f;
    }
}
