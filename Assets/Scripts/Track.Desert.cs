using System.Collections.Generic;
using UnityEngine;

public partial class Track
{
    // 岩のある断面だけを二手に分ける。bypass は岩の外を通れる向き。
    // リングは穴の中だけに置き、岩の輪郭を描画、接触、進路案内で共有する。
    internal readonly struct Arch
    {
        public readonly float at;
        public readonly Vector2 center,radii,bypass;
        public readonly bool red;
        public Arch(float at,float x,float y,float width,float height,Vector2 bypass,bool red=false)
        {
            this.at=at; center=new(x,y); radii=new(width,height);
            this.bypass=bypass; this.red=red;
        }

        public Vector2 Across => new(-bypass.y,bypass.x);
        public Vector2 Outside => bypass*(bypass.y==0?54:48);
        public string Cue => bypass.x>0 ? "左  加速　／　右  通過" : bypass.x<0 ? "左  通過　／　右  加速" :
                             bypass.y>0 ? "上  通過　／　下  加速" : "上  加速　／　下  通過";

        // 岩橋の両端は地面まで下ろす。稜線と岬の先端には緩い起伏をつける。
        public float Edge(float cross)
        {
            float arch=Mathf.Clamp01((Mathf.Abs(cross)-42)/95);
            float shape=bypass.y<0 ? 102*arch*arch : bypass.y>0 ? -21*arch : 0;
            return 14+shape+3*Mathf.Sin(cross*.047f+at*95)+2*Mathf.Cos(cross*.091f);
        }

        public Vector2 Passage(HoverShip ship,int pilot,int index)
        {
            bool outside;
            float spread=0;
            if(ship.usePlayerInput)
            {
                // 案内だけを機体が寄った側の出口に合わせる。操舵には介入しない。
                outside=Vector2.Dot(new Vector2(ship.X,ship.Y),bypass)>0;
            }
            else
            {
                int lap=Mathf.FloorToInt(ship.Progress/ship.track.Length);
                int lane=(pilot*3+lap*3+index*5)%8;
                outside=lane>=(red?5:4);
                spread=(pilot-3.5f)*(outside?3:1.8f);
            }
            return (outside ? Outside : center)+Across*spread;
        }

        // 翼端に3mの余裕を取り、岩に当たった場合だけ近い出口へ押し戻す。
        public bool Contact(Vector2 p,out Vector2 normal,out Vector2 exit)
        {
            normal=default; exit=p;
            float outside=Vector2.Dot(p,bypass)-Edge(Vector2.Dot(p,Across));
            if(outside>=3) return false;
            var offset=(p-center)/(radii-Vector2.one*3);
            if(offset.sqrMagnitude<=1) return false;
            var inner=center+offset.normalized*(radii-Vector2.one*5);
            if((p-inner).sqrMagnitude>(5-outside)*(5-outside))
            {
                normal=bypass;
                exit=p+bypass*(5-outside);
            }
            else
            {
                normal=-(offset/radii).normalized;
                exit=inner;
            }
            return true;
        }
    }

    internal static readonly Arch[] RockPasses={
        new(.074f,-46,  3,38,32,Vector2.right),
        new(.151f,  8, 36,36,32,Vector2.down),
        new(.231f, 47,  3,34,31,Vector2.left,true),
        new(.456f, -6,-35,38,33,Vector2.up),
        new(.543f,-13, 37,34,31,Vector2.down,true),
        new(.897f,-48,  5,34,32,Vector2.right)
    };
    const float TubeIn=.311f, TubeOut=.411f;
    public const float OasisAt=.85f;

    static Course DesertCourse() => new("DUNE ARCH","Sandstone arch run","Sirocco",Round(
        new(0,0,0,0),new(0,0,1328,354),new(-643,0,1992,336),new(299,0,2855,442),
        new(1768,0,2739,448),new(2299,0,1801,407),new(1253,0,1253,356),
        new(1262,0,706,306),new(2233,0,-266,400),new(1154,0,-1204,410),
        new(0,0,-896,413)),System.Array.Empty<float>(),new Vector2(TubeIn,TubeOut));

    static float Ramp(float t,float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    static float Ridge(float t) => 635*Ramp(t,.276f,.548f);
    // 上下の通り道に入る前に高度と操作幅を同時に広げる。尾根を離れたら地形を先に落とす。
    static float Lift(float t) => 51*(Ramp(t,.105f,.144f)-Ramp(t,.159f,.199f)+
        Ramp(t,.238f,.302f)-Ramp(t,.555f,.837f));
    internal float Overlook(float s)
    {
        float t=Wrap(s)/Length;
        return Ramp(t,.551f,.596f)-Ramp(t,.742f,.828f);
    }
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
            p.y=36+Undulation(t)+Lift(t)+Ridge(t)*(1-Ramp(t,.545f,.868f));
            path[i]=p;
        }
    }

    internal static float SandLevel(float t) =>
        Undulation(t)*(1-Ramp(t,.75f,.807f)+Ramp(t,.882f,.925f))+
        Ridge(t)*(1-Ramp(t,.545f,.603f));
    static float DuneHalfHeight(float t) =>
        28+Lift(t)+42*(Ramp(t,.552f,.596f)-Ramp(t,.763f,.836f));
}
