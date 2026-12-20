using UnityEngine;

public partial class HoverShip
{
    // 発射時に全弾の照準を固定する。後から操舵した機体に照準を吸い付かせない。
    struct FlakRound
    {
        internal float start,station;
        internal Vector2 xy;
        internal Vector3 origin,burst;
    }
    const float Spacing=.186f;
    const int MaxShells=8*7;
    FlakRound[] shells;
    int shellCount,firstLive,perWave;
    float airTime,roundTime;
    bool groundFire,salvoHit;
    internal bool FlakWarning=>BaseWarning && incomingSite.barrage;
    internal int Salvos { get; private set; }
    internal int Impacts { get; private set; }
    internal int Reports { get; private set; }

    void LaunchFlak(Track.Battery gun)
    {
        shells??=new FlakRound[MaxShells];
        airTime=0;
        firstLive=0;
        salvoHit=false;
        groundFire=gun.barrage;
        perWave=groundFire?7:5;
        roundTime=gun.Flight;
        int waves=(groundFire?6:3)+(Spotted?2:0);
        shellCount=waves*perWave;
        float speed=Mathf.Min(Speed,maxSpeed);
        var otherBank=groundFire?gun.GroundMount(track,-gun.side):muzzleAt;
        var aa=groundFire?gun.GroundMount(track,gun.side):muzzleAt;
        for(int n=0;n<shellCount;n++)
        {
            int j=n%perWave,w=n/perWave;
            float sign=(j%2==0?-1:1)*(w%2==0?1:-1);
            float start=Spacing*w+j*.019f;
            float x=0,y=0,z=0;
            if(j==0)
            {
                // 連射の中心へ突っ込むと被弾。機体一つ分の小さな揺れだけでは避けきれない。
                x=w==0?0:6*Mathf.Sin(w*2.4f);
                y=4*Mathf.Sin(w*1.6f);
            }
            else if(j<=2)
            {
                x=sign*(16+4*Mathf.Sin(w));
                y=(w%2==0?1:-1)*13;
                z=-5;
            }
            else
            {
                // 左右にずらした時限弾。手前から奥へ高さと破裂する距離を変えて撃ち上げる。
                x=sign*(groundFire?58+(.5f+.5f*Mathf.Sin(n*8.17f))*135:35+22*Mathf.Cos(n));
                y=groundFire?Mathf.Sin(n*5.7f)*75+14:Mathf.Cos(n*3.4f)*18;
                z=groundFire?123+Mathf.Repeat(n*67,253):58+Mathf.Repeat(n*23,98);
            }
            float s=intercept+speed*start+z;
            var xy=aimXY+new Vector2(x,y);
            var end=track.Point(s,xy.x,xy.y);
            if(end.y<7) { xy.y+=7-end.y; end=track.Point(s,xy.x,xy.y); }
            shells[n]=new FlakRound{start=start,station=s,xy=xy,burst=end,
                origin=(j+w)%2==0?aa:otherBank};
        }
        Salvos++;
        Reports++;
    }

    void UpdateFlak(float from,Vector2 previous,float dt)
    {
        float last=airTime;
        airTime+=dt;
        if(incomingSite==null || !launched || MissileAlert) return;
        if(airTime<Spacing*(shellCount/perWave) && (int)(last/Spacing)!=(int)(airTime/Spacing)) Reports++;
        while(firstLive<shellCount)
        {
            var shot=shells[firstLive];
            float impact=shot.start+roundTime;
            if(airTime<impact) break;
            firstLive++;
            if(salvoHit || RocketActive || RollGuard) continue;
            float t=Mathf.Clamp01((impact-last)/dt);
            var xy=Vector2.Lerp(previous,new Vector2(X,Y),t);
            float dz=Mathf.Lerp(from,Progress,t)-shot.station;
            const float radius=14,reach=24;
            if(dz*dz/(reach*reach)+(xy-shot.xy).sqrMagnitude/(radius*radius)>1) continue;
            // 一斉射の重なりで耐久を一気に奪わない。被弾後も残りの弾は描画する。
            salvoHit=true;
            Impacts++;
            ObstacleImpact(groundFire?12:10,groundFire?.105f:.09f,new Vector2(-incomingSite.side,0));
            if(Recovering) return;
        }
        if(firstLive==shellCount) incomingSite=null;
    }

    void DrawFlak(ShotTrails trails,bool player)
    {
        // 各機で判定は同じ。遠くの相手への弾幕は各波の代表弾だけに絞る。
        for(int n=0;n<shellCount;n+=player?1:perWave)
        {
            ref var shot=ref shells[n];
            float t=airTime-shot.start;
            if(t<0) break;
            if(t>roundTime+.55f) continue;
            trails.Flak(shot.origin,shot.burst,t,roundTime,n,player,groundFire);
        }
    }
}
