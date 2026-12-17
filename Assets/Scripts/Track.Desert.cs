using System.Collections.Generic;
using UnityEngine;

public partial class Track
{
    // 岩穴・リング・衝突・CPUの通過目標はすべて同じ断面。半径は岩の最も狭い場所。
    internal readonly struct Arch
    {
        public readonly float at;
        public readonly Vector2 center,radii;
        public readonly bool red;
        public Arch(float at,float x,float y,float width,float height,bool red=false)
        {
            this.at=at; center=new(x,y); radii=new(width,height); this.red=red;
        }

        // 翼の分だけ余裕を引く。リングの有効半径23.5mとは重ねない。
        public Vector2 Limit(Vector2 p) => (p-center)/(radii-Vector2.one*3);
    }
    internal static readonly Arch[] RockPasses={
        new(.074f,-26, 3,45,35),
        new(.151f, 37, 8,36,32),
        new(.231f,-39, 0,34,31,true),
        new(.456f, 24,-5,38,34),
        new(.543f,-35,14,34,31,true),
        new(.897f, 38, 4,33,31)
    };
    const float TubeIn=.311f, TubeOut=.411f;
    public const float OasisAt=.85f;

    static Course DesertCourse() => new("DUNE ARCH","Sandstone arch run","Sirocco",Round(
        new(0,0,0,0),new(0,0,1328,354),new(-643,0,1992,336),new(299,0,2855,442),
        new(1768,0,2739,448),new(2299,0,1801,407),new(1253,0,1253,356),
        new(1262,0,706,306),new(2233,0,-266,400),new(1154,0,-1204,410),
        new(0,0,-896,413)),System.Array.Empty<float>(),new Vector2(TubeIn,TubeOut));

    static float Ramp(float t,float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    static float Ridge(float t) => 475*Ramp(t,.276f,.558f);
    static float TubeRise(float t) => 47*(Ramp(t,.238f,.301f)-Ramp(t,.415f,.486f));
    static float Undulation(float t) => 6*Mathf.Sin(12*Mathf.PI*t)+4*Mathf.Sin(20*Mathf.PI*t);

    // 台地を離れた後は地形だけが急に落ちる。3Dで距離を積算する前に高度を付ける。
    static void ShapeRidge(List<Vector3> path)
    {
        float length=0;
        for(int i=1;i<path.Count;i++) length+=Vector3.Distance(path[i-1],path[i]);
        float s=0;
        Vector3 last=path[0];
        for(int i=0;i<path.Count;i++)
        {
            var p=path[i];
            s+=Vector3.Distance(p,last);
            last=p;
            float t=s/length;
            p.y=36+Undulation(t)+TubeRise(t)+Ridge(t)*(1-Ramp(t,.556f,.87f));
            path[i]=p;
        }
    }

    internal static float SandLevel(float t) =>
        Undulation(t)*(1-Ramp(t,.75f,.807f)+Ramp(t,.882f,.925f))+
        Ridge(t)*(1-Ramp(t,.551f,.636f));
    static float DuneHalfHeight(float t) =>
        28+29*(Ramp(t,.259f,.309f)-Ramp(t,.411f,.459f))+
        51*(Ramp(t,.558f,.595f)-Ramp(t,.794f,.848f));
}
