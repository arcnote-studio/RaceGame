using UnityEngine;

// 仕掛けの位置・表示・通過判定・CPUの誘導に同じコース座標を使う。
public partial class Track
{
    public readonly struct Feature
    {
        public readonly float s;
        public readonly int index;
        public Feature(float s,int index) { this.s=s; this.index=index; }
        public int RushSide => index%2==0 ? -1 : 1;
        public const float HalfGap=32f;
        public float Gap(float time) => 44f*Mathf.Sin(.88f*time+index*2.43f);
        public float TargetY(HoverShip ship,float distance)
            => Gap(Time.time+Mathf.Max(0,distance)/Mathf.Max(80,ship.Speed));
    }

    public Feature[] Features { get; private set; } = System.Array.Empty<Feature>();

    void BuildFeatures()
    {
        float[] stations=CourseId switch {
            HighriseId => new[]{.065f,.398f,.79f},
            FoundryId => new[]{.068f,.349f,.411f,.705f,.742f},
            _ => System.Array.Empty<float>()
        };
        Features=new Feature[stations.Length];
        for(int i=0;i<stations.Length;i++) Features[i]=new Feature(stations[i]*Length,i);
    }

    public bool NearFeature(float progress,float ahead,float behind,out Feature feature,out float distance)
    {
        if(Features.Length!=0)
        {
            float s=Wrap(progress);
            foreach(var entry in Features)
            {
                distance=entry.s-s;
                if(distance < -behind || distance > ahead) continue;
                feature=entry;
                return true;
            }
        }
        feature=default;
        distance=0;
        return false;
    }

    // タワーの手前で中央の通れない幅を徐々に広げる。筒や外壁とは重ならない。
    public float Divider(float progress)
    {
        if(CourseId!=HighriseId || !NearFeature(progress,48,112,out _,out float d)) return 0;
        return 28*Mathf.SmoothStep(0,1,(112+d)/62);
    }

    public void PilotFeature(HoverShip ship,ref float x,ref float y,ref int approachSide,bool chasing)
    {
        if(!NearFeature(ship.Progress,525,0,out var entry,out float d))
        {
            approachSide=0;
            return;
        }
        float weight=Mathf.SmoothStep(0,1,(525-d)/112);
        int lane=ship.spec==null ? 0 : (int)ship.spec.hull;
        if(CourseId==HighriseId)
        {
            // 分岐への進入中にブーストや防御で残量が変わっても、タワーの前を横切らない。
            if(approachSide==0)
            {
                bool charge=!chasing && ship.Energy<ship.maxEnergy*(.38f+.06f*(lane%5));
                approachSide=charge ? -entry.RushSide : entry.RushSide;
            }
            if(d<230 && Mathf.Abs(ship.X)>26) approachSide=ship.X<0?-1:1;
            x=Mathf.Lerp(x,approachSide*(50+5*(lane%6)),weight);
        }
        else y=Mathf.Lerp(y,entry.TargetY(ship,d)+(lane-3.5f)*2.4f,weight);
    }
}

public partial class HoverShip
{
    public enum Passage { None, Charge, Clean, Heat }
    public Passage LastPassage { get; private set; }
    public float PassageUntil { get; private set; }
    public int Charges { get; private set; }

    // 1レース内で通った側を記録。HIGHRISEの3か所、SPLIT FALLSの2か所、NIGHT RAIDの格納庫の順。
    public int RouteMask { get; private set; }
    void MarkRoute(int fork,bool positive) => RouteMask|=1<<(2*fork+(positive?1:0));

    void PassFeature(float from,Vector2 previous)
    {
        if (track.CourseId is Track.Split or Track.Night)
        {
            // 合流直前の側を採用。分岐途中の操舵や同じルートの周回では増やさない。
            if (controlEnabled && from<FinishDistance)
            {
                int branch=track.Branch(from,previous.x,previous.y);
                if (branch!=0 && Branch==0) MarkRoute(2+Mathf.Abs(branch),branch>0);
            }
            return;
        }
        if(track.Features.Length==0) return;
        // 分岐の手前で自動的に横へ押し出さず、建物正面の通過時に一度だけ衝突を判定する。
        if(track.CourseId==Track.HighriseId && controlEnabled &&
           track.NearFeature(from,48+Progress-from,0,out _,out float front) && front>48)
        {
            float x=Mathf.Lerp(previous.x,X,(front-48)/(Progress-from));
            if(Mathf.Abs(x)<26)
            {
                float side=Mathf.Sign(x);
                X=side*28;
                ObstacleImpact(10,.15f,new Vector2(side,0));
                if(Recovering) return;
            }
        }
        float minimum=track.Divider(Progress);
        if(minimum>0)
        {
            float side=track.Divider(from)>0 ? Mathf.Sign(previous.x) :
                Mathf.Abs(X)>.1f ? Mathf.Sign(X) : Mathf.Sign(Yaw);
            if(X*side<minimum)
            {
                X=minimum*side;
                if(Yaw*side<0) Yaw=0;
            }
        }
        if(!controlEnabled || from>=FinishDistance ||
           !track.NearFeature(from,Progress-from,0,out var entry,out float d) || d<=0) return;

        PassageUntil=Time.time+.84f;
        if(track.CourseId==Track.HighriseId)
        {
            MarkRoute(entry.index,X>=0);
            if(Time.time<ObstacleUntil) return;
            if(Mathf.Sign(X)==entry.RushSide)
            {
                LastPassage=Passage.None;
                if (BarrierActive) return;
                IgniteGate(ring:false);
            }
            else
            {
                Energy=Mathf.Min(maxEnergy,Energy+.4f*maxEnergy);
                if(Energy>=maxEnergy) BoostOverheated=false;
                Charges++;
                LastPassage=Passage.Charge;
            }
            return;
        }

        // 低フレームレートでも面を通過した瞬間を判定。熱風に当たっても停止・耐久損傷はない。
        float fraction=d/(Progress-from);
        float height=Mathf.Lerp(previous.y,Y,fraction);
        float center=entry.Gap(Time.time-Time.deltaTime*(1-fraction));
        bool clear=Mathf.Abs(height-center)<=Track.Feature.HalfGap;
        LastPassage=clear ? Passage.Clean : Passage.Heat;
        if(clear) return;
        Speed*=.78f;
        Impact=Mathf.Max(Impact,.6f);
        WallHits++;
    }
}
