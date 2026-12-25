using UnityEngine;

// 機体が落下してもレース参加者は交換しない。得点・周回と進行距離はそのまま。
public partial class HoverShip
{
    public const float FallSeconds = 2f, ArrivalSeconds = 2f;
    public const float RecoveryDuration = FallSeconds + ArrivalSeconds;
    public const float RelaunchDuration = 2f;
    public const float RepairFraction = .20f;
    const float DamagePerPoint = 7f;
    public float MaxHull => spec != null ? spec.armor : 100;
    public float Hull { get; private set; } = 100;
    public bool LowHull => Hull>0 && Hull<=MaxHull*.25f;
    public bool Recovering { get; private set; }
    public float RecoveryElapsed => Recovering ? Mathf.Max(Time.time-downAt,0) : 0;
    public float RepairFlash { get; private set; }
    public int RepairPasses { get; private set; }
    public int FullHullPasses { get; private set; }
    public bool FullHullBonus => RepairFlash>0 && Restored==0;
    public int Losses { get; private set; }
    public int Restarts { get; private set; }
    internal event System.Action Relaunched;
    public float Restored { get; private set; }
    public TargetField Effects { private get; set; }

    float downAt, returnX, returnY;
    int nextBurst;
    Vector3 lostPosition;
    Quaternion lostRotation;
    Track.CrashFloor floor;
    bool hasFloor;
    float breakAge=-1;
    internal int GroundHits { get; private set; }
    internal bool Broken => Recovering && breakAge>=0 && RecoveryElapsed<FallSeconds;
    internal float BreakAge => Recovering && breakAge>=0 ? RecoveryElapsed-breakAge : -1;
    internal Vector3 BreakPoint { get; private set; }
    internal Vector3 BreakNormal => floor.normal;
    internal bool WetCrash => floor.kind==SurfaceWake.Surface.Water;

    void CheckRepair(float from, Vector2 pos)
    {
        // ゴール後の自動飛行では得点を変えない。通過前の耐久で回復か得点の一方を選ぶ。
        if (!controlEnabled || Recovering || from>=FinishDistance ||
            !track.CrossedRepair(from,Progress,pos,new Vector2(X,Y))) return;
        if (Hull>=MaxHull)
        {
            Restored=0;
            FullHullPasses++;
        }
        else
        {
            Restored=Mathf.Min(MaxHull-Hull,Mathf.Round(MaxHull*RepairFraction));
            Hull+=Restored;
        }
        RepairPasses++;
        RepairFlash = 1.15f;
        ClearWounds();
        HitFlash=0;
    }

    void BeginRecovery()
    {
        incomingSite=null;
        EndPatrol();
        shellCount=missileWritten=0;
        recoil=Vector2.zero;
        downAt = Time.time;
        Recovering = true;
        Losses++;
        nextBurst = 0;
        lostPosition = transform.position;
        lostRotation = transform.rotation;
        breakAge=-1;
        hasFloor=!track.InTube(Progress,12) && track.FindCrashFloor(lostPosition,X,out floor);
        // 筒の中なら底面、吸着区間ならそこから自然に底面へ達する高さ。
        returnX = Mathf.Sign(X)*track.Divider(Progress);
        returnY = -track.RideWeight(Progress)*(Track.TubeR-rideGap);
        if(track.CourseId==Track.Night && Branch>0) returnY=Track.Hangar.Cruise;
        if(track.ForkAt(Progress,out var fork))
        {
            var lane=fork.Offset(Mathf.Sign(fork.Axis(X,Y)));
            returnX=lane.x;
            returnY=lane.y;
        }
        input = default;
        Speed = slip = Yaw = Pitch = ControlRoll = entryAngle = 0;
        DriftAngle = SteerVisual = pitchVisual = driftTime = driftGrace = boostTapLeft = 0;
        CurveYawRate = CurvePitchRate = 0;
        queuedBoost = Drifting = driftReady = Braking = manualBoost = OnWall = false;
        driftTurboSpeed=0; DriftExitUntil=-1; waitDriftRelease=false;
        BarrierActive=requireBarrierRelease=false;
        threatUntil=-1;
        shield?.Draw(0,false);
        gateEnd = apexUntil = -1f;
        exitDuration = 0;
        HitFlash = Impact = RepairFlash = 0;
        ClearWounds();
        model.SetEngines(false);
        UpdateRecovery();
    }

    // 地面のある場所だけ鉛直に落とす。低フレームレートでも最後の落下位置を判定する。
    void FallToGround(float age)
    {
        float t=Mathf.Min(1,age/FallSeconds);
        var p=lostPosition+Vector3.up*(20*t*(1-t)-85*t*t);
        var pose=lostRotation*Quaternion.Euler(70*t,28*t,-330*t*t);
        if(p.y-floor.point.y<7)
        {
            var tip=model.Lowest(pose,floor.normal);
            float gap=floor.Gap(p+tip);
            if(gap<=0)
            {
                p.y-=gap/Mathf.Max(.01f,floor.normal.y);
                BreakPoint=p+tip;
                breakAge=age;
                GroundHits++;
                model.BreakApart(track.transform,p,pose,floor,age);
                Effects?.Explode(BreakPoint+floor.normal*3.2f,floor.normal*7,0,1.4f);
            }
        }
        transform.SetPositionAndRotation(p,pose);
    }

    void UpdateRecovery()
    {
        float age = RecoveryElapsed;
        if (breakAge>=0) model.MovePieces(floor,age,Time.deltaTime);
        else if (hasFloor)
        {
            FallToGround(age);
            if(age>=FallSeconds) hasFloor=false;
        }
        if (age >= RecoveryDuration)
        {
            // 進行距離は保持し、4秒の復帰演出が終わる瞬間に耐久と両ゲージを全快する。
            Recovering = false;
            Restarts++;
            model.SetEngines(true);
            Hull = MaxHull;
            Energy = maxEnergy;
            BoostOverheated = false;
            Relaunched?.Invoke();
            Speed = maxSpeed * speedMul;
            OnWall = track.InTube(Progress);
            X = returnX; Y = returnY;
            regenWait = 0;
            if (controlEnabled && Progress < FinishDistance)
                IgniteRocket(RelaunchDuration);
            UpdateTransform();
            return;
        }

        track.Frame(Progress,out var center,out var f,out var right,out var up);
        var pose = Quaternion.LookRotation(f,up);
        MoveDir = f;
        ShipUp = up;
        bool tube = track.InTube(Progress,12);
        if (age < FallSeconds)
        {
            if(breakAge>=0) return;
            float t = age / FallSeconds;
            if(!hasFloor)
            {
                // 筒では一度弾かれてから底面まで落ちる。上空・宇宙ではそのまま落下。
                float lift = tube ? 22f : 5f;
                float fall = tube ? Mathf.Max(3f, Vector3.Dot(lostPosition-center,up)+Track.TubeR-4f) : 85;
                Vector3 p = lostPosition + up*(lift*4*t*(1-t) - fall*t*t) + right*(2*t);
                if (tube) p = center + Vector3.ClampMagnitude(p-center,Track.TubeR-2.6f);
                transform.SetPositionAndRotation(p, lostRotation * Quaternion.Euler(70*t,28*t,-330*t*t));
            }
            if (age >= nextBurst*.26f && nextBurst<8)
            {
                Vector3 flare = transform.position + transform.right*((nextBurst%2==0?1:-1)*1.45f);
                Effects?.Explode(flare, up*(-12*t), nextBurst==0 ? 28 : 10, nextBurst==0 ? 1.45f : .84f);
                nextBurst++;
            }
            return;
        }
        model.SetEngines(true);
        float arrival=(age-FallSeconds)/ArrivalSeconds;
        float high=tube?Track.TubeR-6:73;
        if(track.CourseId==Track.Night && Track.RoofAt(track.Wrap(Progress),out _))
            high=returnY>0 ? returnY+35 : Mathf.Min(high,track.Bounds2D(Progress).y);
        if (track.CourseId==Track.HighriseId && !tube)
            high=Mathf.Min(high,track.Bounds2D(Progress).y+5);
        float height = Mathf.SmoothStep(high,returnY,arrival);
        transform.SetPositionAndRotation(center+right*returnX+up*height,pose*Quaternion.Euler(9*(1-arrival),0,0));
        model.Drive(arrival,false,false);
        X=returnX; Y=returnY;
    }
}
