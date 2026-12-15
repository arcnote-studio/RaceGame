using UnityEngine;

public partial class MainCannon
{
    // ビームは発光開始時の向きを機体基準で記録する。照射中にロックが変わっても吸い付かない。
    public const float RailFlash=.16f;
    float lightLeft;
    Vector3 lightAxis,lightEnd;
    int pulses;

    void StartLight(Vector3 muzzle,Vector3 direction)
    {
        bool beam=weapon==WeaponSpec.Beam;
        lightLeft=beam?WeaponSpec.BeamDuration:RailFlash;
        lightAxis=ship.transform.InverseTransformDirection(direction);
        lightEnd=muzzle+direction*assistRange;
        pulses=0;
        var hit=FirstTouch(muzzle,lightEnd,0,!beam);
        if (!beam || !hit.Found) return;
        lightEnd=hit.Point;
        Apply(hit,weapon.damage*.6f,direction);
    }

    void AdvanceLight(float dt)
    {
        if (lightLeft<=0) return;
        lightLeft=Mathf.Max(0,lightLeft-dt);
        if (weapon!=WeaponSpec.Beam) return;
        Vector3 start=Muzzle;
        lightEnd=start+ship.transform.TransformDirection(lightAxis)*assistRange;
        var hit=FirstTouch(start,lightEnd,0);
        if (hit.Found) lightEnd=hit.Point;
        // 残り4割は3回。フレーム数で威力が変動しないよう、経過時間を使う。
        int due=Mathf.Min(3, Mathf.FloorToInt(3*(1-lightLeft/WeaponSpec.BeamDuration)+.0001f));
        if (due>pulses && hit.Found) Apply(hit,weapon.damage*.4f*(due-pulses)/3,lightEnd-start);
        pulses=due;
    }

    // 1ボタンで出す編隊。各光点の軌道は演出で、接触と消費は編隊あたり1回だけ。
    const int Samples=56;
    const float Linger=.56f;
    sealed class Wave
    {
        public bool active, free;
        public float age, duration, span, spin;
        public int count, written, lap;
        public Vector3 start, right, up, end, forward, cursor;
        public Contact recipient;
        public readonly Vector3[] history=new Vector3[3*(Samples+1)];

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
            while (written<=Samples && written*duration<=age*Samples)
            {
                float t=(float)written/Samples;
                float k=dt>0?Mathf.Clamp01((t*duration-prev)/dt):0;
                Vector3 dest=Vector3.Lerp(end,endpoint,k);
                for (int j=0;j<count;j++)
                    history[j*(Samples+1)+written]=At(t,j,dest);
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
            if (other.finished || other.ship.Recovering || other.ship.RocketActive) return false;
        }
        else if (!contact.target.alive || wave.lap!=field.ActiveLap || !field.Eligible(owner)) return false;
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
                if (w.age>=w.duration+Linger) w.active=false;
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
                w.recipient.pilot?.ship.AlertRear(w.duration-w.age,w.end-w.start);
                continue;
            }
            if (w.recipient.Found && Apply(w.recipient,weapon.damage,w.end-w.start))
                field.Explode(w.end,ship.Velocity*.38f,10,1.42f);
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
        if (lightLeft>0)
        {
            bool beam=weapon==WeaponSpec.Beam;
            fx.Light(Muzzle,lightEnd,beam,beam?1:lightLeft/RailFlash,owner.isPlayer);
        }
        foreach (var w in waves)
        {
            if (!w.active) continue;
            float t=Mathf.Clamp01(w.age/w.duration);
            for (int j=0;j<w.count;j++)
            {
                var tip=w.At(t,j,w.end);
                fx.Trail(w.history,j*(Samples+1),w.written,tip,w.age,w.duration/Samples,
                    Linger,w.age<w.duration,owner.isPlayer,w.count==2,j);
            }
        }
    }
}
