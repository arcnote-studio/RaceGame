using System.Collections.Generic;
using UnityEngine;
using static AeroMesh;

public partial class Track
{
    public const int Split=24, Driver=25, Prism=26, Infinity=27, Dunes=28, Night=29;
    public bool MasterCourse => CourseId>=Split;

    // 二つの分岐もチェックポイントまでの道のりは共通。分離帯の幅は描画と衝突で共有。
    public const float ForkLength=1940;
    public static float ForkStart(float length,bool vertical) => length*(vertical?.527f:.064f);
    public readonly struct Fork
    {
        public readonly bool vertical;
        public readonly float distance;
        public Fork(bool high,float at) { vertical=high; distance=at; }
        public float Span => Mathf.SmoothStep(0,1,Mathf.Min(distance,ForkLength-distance)/440)*
            (vertical?96+24*Mathf.Sin(distance*.005f):130-26*Mathf.Cos(distance*.0078f));
        public float Axis(float x,float y) => vertical?y:x;
        public Vector2 Offset(float side) => vertical ? new(0,side*(Span+48)) : new(side*(Span+62),0);
        public int FastSide => vertical?1:-1;
    }

    public bool ForkAt(float progress,out Fork fork,float look=0)
    {
        fork=default;
        if(CourseId!=Split) return false;
        float s=Wrap(progress);
        bool high=s>Length*.42f;
        fork=new Fork(high,s-ForkStart(Length,high));
        return fork.distance>=-look && fork.distance<ForkLength;
    }

    public int Branch(float s,float x,float y)
    {
        if(CourseId==Night)
        {
            s=Wrap(s);
            if(RoofAt(s,out var roof) && roof.Split(s)) return y>=Hangar.Divide?3:-3;
        }
        return ForkAt(s,out var fork) ? (fork.vertical?2:1)*(fork.Axis(x,y)<0?-1:1) : 0;
    }

    public static bool Divided(int a,int b) => a!=0 && a==-b;

    public void PilotFork(HoverShip ship,Fork fork,ref float x,ref float y,bool preferBoost)
    {
        int lane=(int)ship.spec.hull+Mathf.FloorToInt(ship.Progress/Length)+(fork.vertical?1:0);
        float side=preferBoost?fork.FastSide:-fork.FastSide;
        if(fork.distance>0) side=Mathf.Sign(fork.Axis(ship.X,ship.Y));
        float at=side*(fork.Span+(fork.vertical?48:62)+((lane>>1)%4-1.5f)*6);
        if(fork.vertical) { y=at; x=side>0 ? 0 : x; }
        else { x=at; y=side<0 ? 0 : y; }
    }

    Gate WallGate(float fraction,float degrees,int step=1,int count=1,int chain=0,bool super=false)
    {
        float a=degrees*Mathf.Deg2Rad;
        return new Gate(this,fraction*Length,new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*(TubeR-.54f),
            step,count,super:super,chain:chain);
    }

    void WallRepair(Gate gate,Vector3 f,Vector3 up)
    {
        var m=new AeroMesh {origin=gate.world,rotation=Quaternion.LookRotation(f,up)*Quaternion.Euler(0,0,gate.RollDegrees)};
        var green=new Color32(54,255,145,255);
        m.Arc(Navy,25,14,166,R(1,23),R(-2,23),R(-2,20),R(1,20));
        m.Arc(green,25,14,166,R(-2.2f,20),R(-2.2f,21.7f));
        m.Face(green,new(-6,25,0),new(-6,29,0),new(6,29,0),new(6,25,0));
        m.Face(green,new(-2,21,0),new(-2,33,0),new(2,33,0),new(2,21,0));
        m.Attach("Wall repair",transform);
    }

    void BuildMasterBoosts()
    {
        var gates=new List<Gate>();
        int chain=0;
        void Super(float at,float x=0,float y=0) =>
            gates.Add(new Gate(this,at*Length,new Vector2(x,y),super:true));
        void WallLine(float start, params float[] degrees)
        {
            chain++;
            for(int i=0;i<degrees.Length;i++)
                gates.Add(WallGate(start+i*218/Length,degrees[i],i+1,degrees.Length,chain));
        }
        switch(CourseId)
        {
            case Split:
                float left=ForkStart(Length,false)+535, top=ForkStart(Length,true)+620;
                for(int i=0;i<3;i++)
                {
                    float d=left+219*i;
                    ForkAt(d,out var path);
                    gates.Add(new Gate(this,d,path.Offset(-1),i+1,3,chain:1));
                }
                ForkAt(top,out var upper);
                gates.Add(new Gate(this,top,upper.Offset(1),super:true));
                gates.Add(WallGate(.382f,-80));
                gates.Add(new Gate(this,.468f,17,-10));
                gates.Add(new Gate(this,.823f,-29,22));
                break;
            case Driver:
                Super(.04f,0,-28);
                Super(.107f,0,0);
                gates.Add(WallGate(.17f,0,super:true));
                Super(.216f,4,5);
                Super(.338f,36,12);
                Super(.546f,-25,-4);
                gates.Add(WallGate(.688f,92,super:true));
                Super(.78f,31,-15);
                Super(.917f,-11,20);
                AddApexGates(gates);
                break;
            case Prism:
                gates.Add(WallGate(.461f,120));
                foreach(float a in new[]{.055f,.188f,.37f,.535f,.702f,.865f})
                    gates.Add(new Gate(this,a,25*Mathf.Cos(a*26),-17));
                break;
            case Night:
                foreach(var site in Batteries)
                    if(site.missile) gates.Add(new Gate(this,site.s-Battery.Lead,site.gate));
                gates.Add(new Gate(this,.032f,-14,-9));
                gates.Add(new Gate(this,.16f,15,0));
                gates.Add(new Gate(this,.207f,-27,6));
                gates.Add(new Gate(this,.299f,20,2));
                Super(.366f,13,18);
                gates.Add(new Gate(this,.523f,-30,21));
                gates.Add(new Gate(this,.615f,19,-19));
                gates.Add(new Gate(this,.711f,-16,7));
                Super(.826f,-22,-2);
                gates.Add(new Gate(this,.966f,17,-10));
                break;
            case Dunes:
                foreach(var arch in RockPasses)
                    gates.Add(new Gate(this,arch.at*Length,arch.center,super:arch.red,arch:true));
                WallLine(.338f,0,48,96);
                gates.Add(WallGate(.395f,164,super:true));
                gates.Add(new Gate(this,.603f,38,-30));
                gates.Add(new Gate(this,.724f,-64,-31));
                break;
            case Infinity:
                WallLine(.091f,0,0,0,0);
                WallLine(.202f,52,86,120,154,180);
                gates.Add(WallGate(.328f,89));
                gates.Add(WallGate(.328f,-89));
                WallLine(.397f,150,180,209,238);
                WallLine(.55f,-60,-60,-60);
                gates.Add(WallGate(.55f,64,super:true));
                // 交差点を左右で共有。どちらも反対側へ抜けられる。
                WallLine(.673f,-92,-46,0,46,92);
                WallLine(.673f,92,46,0,-46,-92);
                gates.RemoveAt(gates.Count-3); // 交差点のアーチは一つ
                WallLine(.794f,180,180,180);
                WallLine(.88f,96,64,32,0);
                break;
        }
        // 二択が同じ平面に並ぶよう整理して、HUDとCPUの案内を近い順にする。
        gates.Sort((a,b)=>a.s!=b.s?a.s.CompareTo(b.s):a.RollDegrees.CompareTo(b.RollDegrees));
        BoostGates=gates.ToArray();
        foreach(var g in BoostGates) BuildBoostGate(g);
    }
}

public partial class HoverShip
{
    public int Branch => track.Branch(Progress,X,Y);

    // 二つの支流を別々の空間に保つ。入口で選んだ側は合流まで維持。
    void FollowFork(float from,Vector2 previous,ref Vector2 pos)
    {
        bool entered=track.ForkAt(from,out var old);
        bool inside=track.ForkAt(Progress,out var fork);
        if(!entered && !inside) return;
        if(!inside) fork=old;
        float side=Mathf.Sign(entered ? fork.Axis(previous.x,previous.y) : fork.Axis(pos.x,pos.y));
        float span=inside?fork.Span:0;
        float v=fork.Axis(pos.x,pos.y)*side+span-(entered?old.Span:0);
        if(v<span+10)
        {
            v=span+10;
            if(fork.vertical && Pitch*side<0) Pitch=0;
            if(!fork.vertical && Yaw*side<0) Yaw=0;
        }
        if(fork.vertical) pos.y=v*side;
        else pos.x=v*side;
    }
}
