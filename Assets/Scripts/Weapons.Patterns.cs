using UnityEngine;

public partial class MainCannon
{
    public const float RailFlash=.16f;
    internal const float BeamRadius=.5f;
    float lightLeft;
    Vector3 lightEnd;
    public bool BeamActive { get; private set; }
    Vector3 beamAxis;
    float beamTime, nextBeamHit, nextBeamSpark;

    void UpdateBeam(float dt)
    {
        bool tap=ship.usePlayerInput && ShipInput.FirePressed;
        if (tap && Overheated) DryFires++;
        if (!ship.controlEnabled || Overheated || !(tap || ship.input.fire))
        {
            BeamActive=false;
            return;
        }

        // 押し始めだけ照準補助。以後は機首で追い続ける。相手の動きでは向きを変えない。
        var aim=Quaternion.LookRotation(ship.MoveDir,ship.ShipUp);
        if (!BeamActive)
        {
            BeamActive=true;
            beamTime=0;
            nextBeamSpark=0;
            ShotsFired++;
            ShotFlash=1;
            Vector3 forward=ship.MoveDir;
            if (HasLock)
                forward=Vector3.RotateTowards(forward,(LockPos-Muzzle).normalized,
                    weapon.assistCone*Mathf.Deg2Rad,0);
            if (aimError>0)
                forward=Quaternion.AngleAxis(Random.Range(-aimError,aimError),ship.ShipUp)*
                        Quaternion.AngleAxis(Random.Range(-aimError,aimError),ship.transform.right)*forward;
            beamAxis=Quaternion.Inverse(aim)*forward;
        }
        var start=Muzzle;
        var direction=aim*Vector3.Lerp(beamAxis,Vector3.forward,Mathf.SmoothStep(0,1,beamTime/.18f)).normalized;
        lightEnd=start+direction*assistRange;
        var hit=FirstTouch(start,lightEnd,0,beamRadius:BeamRadius);
        float seconds=Mathf.Min(dt,GunEnergy/weapon.EnergyPerSecond);
        if (hit.Found)
        {
            lightEnd=start+Vector3.ClampMagnitude(hit.Surface(start,direction)-start,assistRange);
            // 照射先と火花を同じ点に置く。ダメージは毎フレーム、命中音は従来の毎秒10回まで。
            bool feedback=Time.time>=nextBeamHit;
            var velocity=hit.Velocity;
            if (Apply(hit,weapon.PowerPerSecond*seconds,direction,feedback))
            {
                if (feedback) nextBeamHit=Time.time+.10f;
                if (Time.time>=nextBeamSpark)
                {
                    nextBeamSpark=Time.time+.025f;
                    var spark=hit.Point+Vector3.ClampMagnitude(lightEnd-hit.Point,hit.Radius);
                    Sparked?.Invoke(owner,spark,velocity,hit.pilot?.isPlayer==true);
                }
            }
            else nextBeamSpark=0;
        }
        else nextBeamSpark=0;
        beamTime+=seconds;
        gunWait=gunRegenDelay;
        GunEnergy=Mathf.Max(0,GunEnergy-dt*weapon.EnergyPerSecond);
        if (GunEnergy<=.0001f)
        {
            GunEnergy=0;
            BeamActive=false;
            Overheated=true;
            OverheatCount++;
        }
    }

    // 1ボタンで出す編隊。各光点の軌道は演出で、接触と消費は編隊あたり1回だけ。
    internal const int MissileSamples=56;
    internal const float SmokeLife=.56f;
    sealed class Wave
    {
        public bool active, free, detonated;
        public Vector3 burst, drift;
        public float age, duration, span, spin;
        public int count, written, lap;
        public Vector3 start, right, up, end, forward, cursor;
        public Contact recipient;
        public readonly Vector3[] history=new Vector3[3*(MissileSamples+1)];

        public Vector3 At(float t, int strand, Vector3 endpoint)
        {
            // 左右は山の位置をずらした浅い弧。広角型の3本目だけ少し上を抜ける。
            // 途中で蛇行させず、煙と先端を同じ線上で合流させる。
            float side=strand==0?-1:strand==1?1:0;
            float arc=4*t*(1-t)*(1+.26f*side*spin*(2*t-1));
            float x=strand==2?.13f*spin:side*.88f;
            float y=strand==2?.87f:.10f+side*spin*.31f;
            return Vector3.Lerp(start,endpoint,t)+(right*x+up*y)*(span*arc)+right*(side*1.15f*(1-t));
        }

        public void Sample(float dt,Vector3 endpoint)
        {
            float prev=age;
            age+=dt;
            // 固定数の節を通過する都度、空中の軌跡を確定。相手の移動で古い煙は動かさない。
            while (written<=MissileSamples && written*duration<=age*MissileSamples)
            {
                float t=(float)written/MissileSamples;
                float k=dt>0?Mathf.Clamp01((t*duration-prev)/dt):0;
                Vector3 dest=Vector3.Lerp(end,endpoint,k);
                for (int j=0;j<count;j++)
                    history[j*(MissileSamples+1)+written]=At(t,j,dest);
                written++;
            }
            end=endpoint;
        }
    }

    readonly Wave[] waves={new Wave(),new Wave(),new Wave(),new Wave()};
    int nextWave;

    void LaunchWave(Vector3 muzzle)
    {
        var w=waves[nextWave];
        nextWave=(nextWave+1)%waves.Length;
        w.active=true;
        w.detonated=false;
        w.lap=field.ActiveLap;
        w.age=0;
        w.written=0;
        w.free=!HasLock;
        w.cursor=w.start=muzzle;
        w.up=ship.transform.up;
        w.right=ship.transform.right;
        w.forward=ship.MoveDir;
        w.recipient=new Contact(lockedRacer,lockedBeacon);
        w.end=HasLock?LockPos:muzzle+w.forward*assistRange;
        float distance=Vector3.Distance(w.start,w.end);
        // SWARM と LANCE の軌跡、煙、着弾を同じ時刻で進める。前回の速度からさらに8%減速。
        const float speedScale=.8f*.92f;
        w.duration=(.24f+distance/980f)/speedScale;
        w.span=weapon==WeaponSpec.Long ? Mathf.Min(25,1.8f+distance*.085f)
                                       : Mathf.Min(30,1.8f+distance*.115f);
        w.spin=side?1:-1;
        w.count=weapon==WeaponSpec.Long?2:3;
        w.Sample(0,w.end);
    }

    bool StillEligible(Wave wave)
    {
        var contact=wave.recipient;
        if (contact.pilot!=null)
        {
            var other=contact.pilot;
            if (Track.Divided(ship.Branch,other.ship.Branch) || other.finished || other.ship.Recovering || other.ship.RocketActive) return false;
        }
        else if (!CanReachTarget(contact.target) || !contact.target.alive || wave.lap!=field.ActiveLap || !field.Eligible(owner)) return false;
        // 追い越した相手に対して後ろ向きに命中しない。
        return Vector3.Dot(contact.Point-ship.transform.position,ship.MoveDir)>0;
    }

    void AdvanceWaves(float dt)
    {
        foreach (var w in waves)
        {
            if (!w.active) continue;
            if (w.age>=w.duration)
            {
                w.age+=dt;
                if (w.age>=w.duration+SmokeLife) w.active=false;
                continue;
            }
            if (w.recipient.Found && !StillEligible(w))
            {
                // 無効になった相手から別の相手へは乗り換えない。
                w.recipient=default;
                w.end+=w.forward*24;
            }
            if (w.free)
            {
                // ロックなしでも同じボタンで撃てる。真ん中を通過した相手だけに当たる。
                Vector3 next=Vector3.Lerp(w.start,w.end,(w.age+dt)/w.duration);
                var hit=FirstTouch(w.cursor,next,dt,life:w.duration-w.age-dt);
                w.cursor=next;
                if (hit.Found)
                {
                    w.recipient=hit;
                    w.duration=w.age+dt;
                }
            }
            w.Sample(dt,w.recipient.Found?w.recipient.Point:w.end);
            if (w.age<w.duration)
            {
                w.recipient.pilot?.ship.AlertIncoming(w.duration-w.age);
                continue;
            }
            if (!w.recipient.Found) continue;
            var victim=w.recipient.pilot;
            bool guarded=victim!=null && victim.ship.RollGuard;
            bool local=victim!=null && victim.isPlayer;
            // 命中処理で失速・撃墜される前の速度を使い、煙の先で爆発させる。
            w.drift=victim!=null ? victim.ship.Velocity*(local ? .97f : .82f) : w.recipient.target.Velocity;
            if (!Apply(w.recipient,weapon.damage,w.end-w.start) && !guarded) continue;
            w.detonated=true;
            w.burst=w.end;
            if (local) w.burst+=victim.ship.transform.right*(2.4f*w.spin);
            // 機体への直撃は双方の命中・被弾処理が鳴らす。回避と的への着弾だけ別に鳴らす。
            bool audible = victim!=null ? guarded && (local || owner.isPlayer)
                                        : owner.isPlayer && w.recipient.target.alive;
            field.Detonate(w.burst,w.drift,local,audible);
        }
    }

    public void DrawTrails(ShotTrails fx)
    {
        if (owner.finished || ship.Recovering) return;
        if (weapon==WeaponSpec.Spread || weapon==WeaponSpec.Heavy)
        {
            for (int i=0;i<Pool;i++)
                if (bLife[i]>0) fx.Pulse(bPos[i],bVel[i],weapon==WeaponSpec.Heavy,owner.isPlayer);
        }
        if (delay>0) fx.Charge(Muzzle,1-delay/WeaponSpec.Delay);
        if (BeamActive || lightLeft>0)
            fx.Light(Muzzle,lightEnd,BeamActive,BeamActive?1:lightLeft/RailFlash,owner.isPlayer);
        foreach (var w in waves)
        {
            if (!w.active) continue;
            float t=Mathf.Clamp01(w.age/w.duration);
            for (int j=0;j<w.count;j++)
            {
                var tip=w.At(t,j,w.end);
                fx.Trail(w.history,j*(MissileSamples+1),w.written,tip,w.age,w.duration/MissileSamples,
                    SmokeLife,w.age<w.duration,owner.isPlayer,w.count==2,j);
            }
            if (w.detonated) fx.MissileBurst(w.burst,w.drift,w.age-w.duration,w.spin);
        }
    }
}
