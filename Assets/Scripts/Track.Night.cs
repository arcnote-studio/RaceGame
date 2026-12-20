using UnityEngine;

public partial class Track
{
    internal const float NightLift=6;
    static Course NightCourse()=>new("NIGHT RAID","Air defence perimeter","Blackout",Round(
        new(0,49,0,0),
        new(0,39,1850,450),
        new(-805,40,2655,335),
        new(-805,43,3820,355),
        new(1070,48,3820,440),
        new(1920,188,2970,415),
        new(3210,369,3300,330),
        new(3790,355,2010,595),
        new(2070,58,1100,406),
        new(3390,44,-220,386),
        new(2470,45,-1140,380),
        new(0,105,-1140,495)),
        new[]{.043f,.085f,.174f,.223f,.269f,.316f,.387f,.411f,.457f,.548f,.59f,.636f,.735f,.772f,.849f,.913f,.981f});

    // 同じ砲座の位置を背景、照明、射撃で共用。ミサイルの直前には必ず加速リングを置く。
    internal sealed class Battery
    {
        internal const float Lead=194;
        internal readonly float s,side,height;
        internal readonly bool missile,barrage;
        internal readonly Vector2 gate;
        internal float Range=>missile?268:barrage?342:249;
        internal float Flight=>missile?1.29f:barrage?1.42f:1.07f;
        internal Battery(float at,int sign,float elevation,Vector2? ring=null,bool ground=false)
        {
            s=at; side=sign; height=elevation;
            barrage=ground; missile=ring.HasValue; gate=ring.GetValueOrDefault();
        }
        internal Vector3 GroundMount(Track track,float bank)
        {
            track.Frame(s,out var p,out var f,out var r,out _);
            f.y=0;
            p+=f.normalized*402+r*(bank*218);
            p.y=height;
            return p;
        }
        internal Vector3 Mount(Track track)
        {
            track.Frame(s,out var p,out var forward,out var right,out _);
            p+=right*(side*(track.Bounds2D(s).x+45));
            p.y=height;
            forward.y=0;
            float angle=54*Mathf.Deg2Rad;
            var barrel=forward.normalized*Mathf.Cos(angle)+right*(side*Mathf.Sin(angle));
            return p-barrel*(missile?10:24)+Vector3.up*(missile?9:0);
        }
    }
    internal static readonly Battery[] Batteries={
        new(1170,-1,155), new(2610,1,19,new Vector2(-32,3)),
        new(3710,1,126), new(5660,-1,18), new(7000,1,36,ground:true),
        new(7760,-1,93,new Vector2(35,-14)),
        new(8530,-1,35,ground:true), new(9420,1,31,ground:true),
        new(10370,-1,33,ground:true), new(12300,1,143,new Vector2(-34,-4)),
        new(13840,-1,154), new(15420,-1,21,new Vector2(38,0))
    };
}

public partial class HoverShip
{
    // 一か所につき一斉射。減速中でも同じ砲座を二度作動させない。
    Track.Battery incomingSite;
    float flight, intercept, reaction;
    Vector2 aimXY;
    Vector3 muzzleAt,burstAt;
    bool launched, outrun;
    float burstAge=1;
    internal bool BaseWarning=>incomingSite!=null && !outrun && controlEnabled && !Recovering && !RocketActive && !RollGuard;
    internal bool MissileAlert=>incomingSite?.missile==true;

    void BreakLock(float station)
    {
        if(MissileAlert && Mathf.Abs(station+Track.Battery.Lead-incomingSite.s)<1)
            outrun=true;
    }

    void PassBattery(float from,Vector2 previous,float dt)
    {
        burstAge+=dt;
        if(!controlEnabled || Progress>=FinishDistance) { incomingSite=null; shellCount=0; return; }
        if(shellCount>0)
        {
            UpdateFlak(from,previous,dt);
            if(Recovering) return;
            if(shellCount>0 && airTime>shells[shellCount-1].start+roundTime+.55f) shellCount=0;
        }
        if(incomingSite==null)
        {
            float local=track.Wrap(from);
            foreach(var site in Track.Batteries)
            {
                float ahead=site.s-local;
                if(ahead<=site.Range || ahead>site.Range+148) continue;
                incomingSite=site;
                if(!usePlayerInput) reaction=Random.value;
                launched=outrun=false;
                flight=0;
                break;
            }
            if(incomingSite==null) return;
        }
        var gun=incomingSite;
        var pos=new Vector2(X,Y);
        if(!launched)
        {
            float gap=gun.s-track.Wrap(Progress);
            if(gap>gun.Range) return;
            launched=true;
            if(!gun.barrage) muzzleAt=gun.Mount(track);
            // 対空砲は発射後に照準を変えない。高速域では機体の方が先に抜けられる。
            intercept=Progress+Mathf.Min(Speed,maxSpeed)*gun.Flight;
            aimXY=pos+Vector2.ClampMagnitude(new Vector2(Mathf.Sin(Yaw),Mathf.Sin(Pitch))*(Speed*.28f),11);
            flight=0;
            if(!gun.missile) LaunchFlak(gun);
            return;
        }
        flight+=dt;
        if(!gun.missile) return;
        if(!outrun && flight<gun.Flight*.78f)
            aimXY=Vector2.MoveTowards(aimXY,pos,dt*9f);
        if(flight<gun.Flight) return;

        incomingSite=null;
        burstAt=track.Point(intercept,aimXY.x,aimXY.y);
        burstAge=0;
        // 加速でも横・上下移動でも外せる。リング通過後は直ちに追尾を失う。
        float dz=Mathf.Lerp(Progress,from,Mathf.Clamp01((flight-gun.Flight)/dt))-intercept;
        const float radius=17,reach=31;
        if(outrun || dz*dz/(reach*reach)+(pos-aimXY).sqrMagnitude/(radius*radius)>1 ||
           RocketActive || RollGuard || Recovering) return;
        if(BlockBattery()) return;
        ObstacleImpact(14,.13f,new Vector2(-gun.side,0));
    }

    internal bool AvoidBattery(ref float x,ref float y,float skill)
    {
        if(outrun) return false;
        float here=track.Wrap(Progress);
        foreach(var b in Track.Batteries)
        {
            float gap=b.s-Track.Battery.Lead-here;
            if(!b.missile || gap<=0 || gap>Mathf.Lerp(208,451,skill)) continue;
            x=b.gate.x; y=b.gate.y;
            return true;
        }
        // 各機が同時に完璧な切り返しをしないよう、反応の遅れは砲座ごとに一度だけ決める。
        float delay=Mathf.Lerp(.35f,.135f,skill)+reaction*Mathf.Lerp(.59f,.58f,skill);
        if(!BaseWarning || !launched || flight<delay) return false;
        x=aimXY.x+(aimXY.x>0?-1:1)*Mathf.Lerp(34,51,skill);
        return true;
    }

    internal void DrawBattery(ShotTrails trails,bool player)
    {
        if(burstAge<.34f) trails.MissileBurst(burstAt,Vector3.up*9,burstAge,1);
        if(shellCount>0) DrawFlak(trails,player);
        if(!MissileAlert || !launched || Recovering) return;
        trails.Interceptor(muzzleAt,track.Point(intercept,aimXY.x,aimXY.y),
            Mathf.Clamp01(flight/incomingSite.Flight),player);
    }
}
