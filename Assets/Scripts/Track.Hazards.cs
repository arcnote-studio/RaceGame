using System;
using System.Collections.Generic;
using UnityEngine;

public partial class Track
{
    // 描画・案内・CPU・接触判定で同じ時刻の開口部、噴石、放電位置を参照する。
    public sealed class Hazard
    {
        public readonly float s;
        public readonly int kind, index;
        readonly int seed;
        public Transform moving, flare;
        public Hazard(int course,float at,int i,int seed)
        {
            kind=course; s=at; index=i; this.seed=seed;
        }

        public string Cue => kind switch {
            Dunes=>"ARCH", Dam=>"SLUICE", Core=>"ROTOR", Caldera=>"LAVA", _=>"LIGHTNING"
        };
        public int Damage => kind==Dam?12:kind==Caldera?15:kind==Storm?8:10;
        public float Slow => kind==Dunes?.18f:kind==Dam?.20f:kind==Storm?.095f:.15f;
        public float Side => index%2==0?-1:1;
        public float Gap(float time) => Mathf.Sin(time*.87f+index*2.19f)*42;
        public float Angle(float time) => Side*(.79f*time+index*1.67f);
        public Vector2 Normal(float time) => new(-Mathf.Sin(Angle(time)),Mathf.Cos(Angle(time)));
        public const float Period=4.15f, Launch=.69f, Flight=3.32f;
        public float Age(float time) => Mathf.Repeat(time+index*1.74f,Period);
        public Vector2 Lava(float time) => LavaAtAge(Age(time));
        // 煙の尾も判定と同じ軌道を使う。前の噴火の終点には巻き戻さない。
        public Vector2 LavaAtAge(float age)
        {
            float u=Mathf.Clamp01((age-Launch)/Flight);
            return new Vector2(Side*Mathf.Lerp(161,-161,u),-73+4*u*(1-u)*(index%2==0?103:82));
        }
        public float StormX(float time)
        {
            // 1周期の予告から落雷終了まで場所を固定。レースごとに異なるが、全機で共有する。
            int cycle=Mathf.FloorToInt((time+index*1.74f)/Period);
            uint h=unchecked((uint)(seed+cycle*15731+index*431));
            h=unchecked((h^(h>>16))*0x45d9f3bu);
            return ((h^(h>>16))%141)-70f;
        }
        public bool Live(float time) => Age(time)>=2.25f && Age(time)<3.17f;

        public bool Contact(Vector2 p,float time,out Vector2 normal)
        {
            switch(kind)
            {
                case Dunes:
                    var arch=RockPasses[index];
                    var offset=arch.Limit(p);
                    normal=-(offset/arch.radii).normalized;
                    return offset.sqrMagnitude>1;
                case Dam:
                    float diff=Gap(time)-p.y;
                    normal=Vector2.up*Mathf.Sign(diff);
                    return Mathf.Abs(diff)>31;
                case Core:
                    var n=Normal(time);
                    normal=n*Mathf.Sign(Vector2.Dot(n,p));
                    return Mathf.Abs(Vector2.Dot(n,p))<14;
                case Caldera:
                    var delta=p-Lava(time);
                    normal=delta.sqrMagnitude>.01f?delta.normalized:Vector2.down;
                    return delta.sqrMagnitude<19*19;
                default:
                    float x=p.x-StormX(time);
                    normal=Vector2.right*Mathf.Sign(x);
                    return Live(time) && Mathf.Abs(x)<22;
            }
        }

        // 直前まで中央を追い続けない。機体ごとに左右の余裕を取る。
        public Vector2 Passage(HoverShip ship,float distance,Vector2 wanted)
        {
            float travel=distance/Mathf.Max(85,ship.Speed*ship.ArcFactor);
            float time=Time.time+travel;
            int pilot=ship.spec==null?0:(int)ship.spec.hull;
            float lane=(pilot-3.5f)*6;
            switch(kind)
            {
                case Dunes: return RockPasses[index].center+Vector2.right*(ship.usePlayerInput?0:lane*.8f);
                case Dam: return new Vector2(lane,Gap(time)*1.03f);
                case Core: return Normal(time)*((pilot%2==0?1:-1)*(44+pilot));
                case Caldera:
                    var stone=Lava(time);
                    return Mathf.Abs(stone.x-wanted.x)<52 ? new Vector2(lane,-36) : wanted;
                default:
                    // 次周期の落雷は予告が点くまでCPUにも進路案内にも知らせない。
                    if(Age(Time.time)+travel>=Period || Age(Time.time)>=3.17f) return wanted;
                    if(!Live(time) && !Live(time+.27f) && !Live(time-.27f)) return wanted;
                    float x=StormX(Time.time);
                    if(Mathf.Abs(wanted.x-x)>42) return wanted;
                    return new Vector2(x+(x>0?-53:53),wanted.y);
            }
        }
    }

    public Hazard[] Hazards { get; private set; }=Array.Empty<Hazard>();

    void PlaceHazards()
    {
        if(CourseId==Dunes)
        {
            Hazards=new Hazard[RockPasses.Length];
            for(int i=0;i<Hazards.Length;i++)
                Hazards[i]=new Hazard(Dunes,RockPasses[i].at*Length,i,0);
            return;
        }
        if(CourseId!=Storm && CourseId!=Caldera && CourseId!=Dam && CourseId!=Core) return;
        int seed=CourseId==Storm?UnityEngine.Random.Range(0,1000000):0;
        var sites=new List<Hazard>();
        float[] fractions=CourseId==Dam || CourseId==Core ? new[]{.09f,.36f,.825f} : new[]{.10f,.33f,.59f,.88f};
        foreach(float fraction in fractions)
        {
            float at=-1,score=float.MaxValue;
            for(float s=710;s<Length-460;s+=35)
            {
                if(TubeAmount(s)>.05f || InTube(s-285) || sites.Exists(h=>Mathf.Abs(h.s-s)<1280)) continue;
                if(Array.Exists(BoostGates,g=>Mathf.Abs(g.s-s)<265) || Array.Exists(Repairs,g=>Mathf.Abs(g.s-s)<180)) continue;
                float cost=Mathf.Abs(s-fraction*Length);
                for(float p=s-392;p<s+100;p+=51)
                    cost+=38000*Mathf.Max(0,Mathf.Abs(CurvatureH(p))-.0014f);
                if(cost<score){score=cost; at=s;}
            }
            if(at>0) sites.Add(new Hazard(CourseId,at,sites.Count,seed));
        }
        sites.Sort((a,b)=>a.s.CompareTo(b.s));
        Hazards=sites.ToArray();
    }

    public Hazard Approach(float progress,float range,out float gap)
    {
        float at=Wrap(progress);
        foreach(var hazard in Hazards)
        {
            gap=hazard.s-at;
            if(gap>range) break;
            if(gap>=0) return hazard;
        }
        gap=0;
        return null;
    }
}

public partial class HoverShip
{
    public float ObstacleUntil { get; private set; }
    public int ObstacleDamage { get; private set; }
    public int ObstacleHits { get; private set; }
    float wallSafe;

    void ObstacleImpact(int damage,float loss,Vector2 away)
    {
        if(RocketActive || Recovering || !controlEnabled || Time.time<ObstacleUntil ||
            Progress>=FinishDistance) return;
        recoil=away*17;
        RemoveOutward(-away);
        Speed*=1-loss;
        driftArc=driftEntry=0;
        HitFlash=1; Impact=.77f;
        ObstacleDamage=damage;
        ObstacleUntil=Time.time+.88f;
        ObstacleHits++;
        WallHits++;
        Hull=Mathf.Max(0,Hull-damage);
        Effects?.Explode(transform.position,Velocity*.65f,6,.65f);
        if(Hull<=0) BeginRecovery();
    }

    bool PassHazards(float from,Vector2 previous)
    {
        if(track.Hazards.Length==0 || Progress<=from || !controlEnabled) return false;
        var h=track.Approach(from,Progress-from,out float ahead);
        if(h==null || ahead<=0) return false;
        float t=ahead/(Progress-from);
        float when=Time.time-Time.deltaTime*(1-t);
        var at=Vector2.Lerp(previous,new Vector2(X,Y),t);
        if(!h.Contact(at,when,out var normal)) return false;
        // 水門と回転隔壁では、衝突後も進行を止めず、開口側に弾く。
        if(h.kind==Track.Dunes)
        {
            var arch=Track.RockPasses[h.index];
            var inside=arch.center+arch.Limit(at).normalized*(arch.radii-Vector2.one*5);
            float height=track.Bounds2D(Progress).y-1;
            X=inside.x; Y=Mathf.Clamp(inside.y,-height,height);
        }
        if(h.kind==Track.Dam) Y=h.Gap(when)-normal.y*27;
        if(h.kind==Track.Core)
        {
            var q=normal*(16-Mathf.Abs(Vector2.Dot(normal,at)));
            X+=q.x; Y+=q.y;
        }
        ObstacleImpact(h.Damage,h.Slow,normal);
        return true;
    }
}
