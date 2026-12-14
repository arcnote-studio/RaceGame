using System.Collections.Generic;
using UnityEngine;

// 走路にある岩だけが衝突対象。背景の小惑星は別のメッシュ群で、航路の外に置く。
public partial class Track
{
    public sealed class Meteor
    {
        public readonly float s, radius;
        public readonly Vector2 offset;
        public readonly Vector3 center;
        public Transform body;
        public bool Flying { get; private set; }
        public bool Spent { get; private set; }
        float struckAt;
        Vector3 velocity, axis;
        Quaternion pose;

        public Meteor(Track t,float station,float x,float y,float size)
        {
            s=t.Length*station;
            offset=new Vector2(x,y);
            center=t.Point(s,x,y);
            radius=size;
        }

        public void Eject(Vector3 side,Vector3 forward,float speed)
        {
            Spent=Flying=true;
            struckAt=Time.time;
            // 最初は機首の速さに乗せ、機体とは反対側へ押し出す。
            velocity=forward*Mathf.Max(94,speed*1.03f)-side*179;
            axis=Vector3.Cross(side,forward);
            if(body!=null) pose=body.rotation;
        }

        public void Animate()
        {
            float t=Time.time-struckAt;
            if(t>=2f) Flying=false;
            if(body==null) return;
            if(!Flying) { body.gameObject.SetActive(false); return; }
            body.SetPositionAndRotation(center+velocity*t,Quaternion.AngleAxis(227*t,axis)*pose);
            body.localScale=Vector3.one*(1-Mathf.SmoothStep(0,1,(t-1.2f)/.8f));
        }

        public void Restore()
        {
            Spent=Flying=false;
            if(body==null) return;
            body.SetPositionAndRotation(center,pose);
            body.localScale=Vector3.one;
            body.gameObject.SetActive(true);
        }
    }

    public Meteor[] Meteors { get; private set; }=System.Array.Empty<Meteor>();

    void BuildMeteors()
    {
        Meteors=CourseId==MeteorId ? new Meteor[] {
            new(this,.077f,  0, -4,20), new(this,.091f,-53, 12,24),
            new(this,.149f, 25,  4,22), new(this,.266f, 12,-12,24),
            new(this,.354f,-24, 15,23), new(this,.384f, 32, -7,21),
            new(this,.454f, -8,-24,22), new(this,.474f, 49, 18,24),
            new(this,.551f, 18,  8,23), new(this,.583f,-32, -8,21),
            new(this,.664f,-16,-11,25), new(this,.769f,  4,-20,24),
            new(this,.850f,-13, 17,22), new(this,.917f,-30,-11,21)
        } : System.Array.Empty<Meteor>();
    }

    void Update()
    {
        AnimateHazards();
        foreach(var rock in Meteors)
            if(rock.Flying) rock.Animate();
    }

    // 全機で同じ隕石を共有。周回の切替時も遅れて来た機体の目の前には戻さない。
    public void RestoreMeteors(List<Racer> racers)
    {
        foreach(var rock in Meteors)
        {
            if(!rock.Spent || rock.Flying) continue;
            bool clear=true;
            foreach(var r in racers)
            {
                float gap=Wrap(rock.s-r.ship.Progress+85)-85;
                if(gap<900) { clear=false; break; }
            }
            if(clear) rock.Restore();
        }
    }

    public Meteor NextMeteor(float progress,float range,out float gap)
    {
        float at=Wrap(progress);
        foreach(var rock in Meteors)
        {
            gap=rock.s-at;
            if(gap>range) break;
            if(!rock.Spent && gap>=0) return rock;
        }
        gap=0;
        return null;
    }

    // 誘導矢印・CPUともに、現在のラインに近い側で岩の縁を回る。
    public Vector2 AvoidMeteor(HoverShip ship,Vector2 aim)
    {
        var rock=NextMeteor(ship.Progress,465,out float d);
        if(rock==null) return aim;
        Vector2 delta=aim-rock.offset;
        float clearance=rock.radius+17;
        if(delta.sqrMagnitude>=clearance*clearance) return aim;
        var approach=new Vector2(ship.X,ship.Y)-rock.offset;
        if(approach.sqrMagnitude<9) approach=delta.sqrMagnitude>1 ? delta : Vector2.right;
        Vector2 safe=rock.offset+approach.normalized*clearance;
        return Vector2.Lerp(aim,safe,Mathf.SmoothStep(0,1,(465-d)/160));
    }
}

public partial class HoverShip
{
    public const int MeteorDamage=12;
    public const float MeteorSlow=.10f;
    Vector2 recoil;
    public float MeteorHitUntil { get; private set; }

    // 線分と球で一度だけ判定。高速時やフレーム落ちで岩の縁を飛び越えても拾う。
    void PassMeteors(float from,Vector2 previous)
    {
        if(!controlEnabled || Progress>=track.Length*GameBootstrap.Laps) return;
        float at=track.Wrap(from);
        foreach(var rock in track.Meteors)
        {
            float ahead=rock.s-at;
            float radius=rock.radius+MainCannon.ShipHitRadius;
            if(ahead>Progress-from+radius+4) break;
            if(rock.Spent || ahead < -radius-4) continue;
            Vector3 start=track.Point(from,previous.x,previous.y)-rock.center;
            Vector3 step=track.Point(Progress,X,Y)-rock.center-start;
            float u=Mathf.Clamp01(-Vector3.Dot(start,step)/Mathf.Max(.0001f,step.sqrMagnitude));
            if((start+step*u).sqrMagnitude>radius*radius) continue;

            Vector2 delta=Vector2.Lerp(previous,new Vector2(X,Y),u)-rock.offset;
            Vector2 normal=delta.sqrMagnitude>.25f ? delta.normalized :
                (rock.offset.x>=0 ? Vector2.left : Vector2.right);
            track.Frame(rock.s,out _,out var f,out var right,out var up);
            Vector3 side=right*normal.x+up*normal.y;
            rock.Eject(side,f,Speed);
            Effects?.Explode(rock.center+side*rock.radius,Velocity*.86f,11,.75f);
            if(RocketActive) return;
            // 横方向に約22m。操縦を奪わず、逆入力で立て直せる。
            recoil=normal*22;
            RemoveOutward(-normal);
            Speed*=1-MeteorSlow;
            Hull=Mathf.Max(0,Hull-MeteorDamage);
            Impact=.87f;
            HitFlash=1;
            WallHits++;
            MeteorHitUntil=Time.time+.76f;
            if(Hull<=0) BeginRecovery();
            return;
        }
    }
}
