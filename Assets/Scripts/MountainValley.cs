using UnityEngine;
using static LandscapeBatch;

// 谷底を掘った連続地形と、筒を包む岩盤。全コースで共通の機体座標・筒の内径は変えない。
sealed class MountainValley
{
    readonly System.Random rng=new(304);
    readonly LandscapeBatch mesh;
    readonly Track track;

    MountainValley(Track track,Transform parent)
    {
        this.track=track;
        mesh=new LandscapeBatch(track,parent);
    }

    public static void Build(Track track,Transform parent)
    {
        var valley=new MountainValley(track,parent);
        valley.Terrain();
        foreach(var span in track.Route.tunnels) valley.Ridge(span.x*track.Length,span.y*track.Length);
        valley.Cascade(.035f,1,106,152);
        valley.Cascade(.071f,-1,73,134);
        valley.Cascade(.274f,-1,103,64);
        valley.Cascade(.476f,1,75,142);
        valley.Cascade(.572f,-1,95,80);
        valley.Cascade(.698f,1,68,34);
        valley.Cascade(.906f,-1,81,72);
    }

    float Range(float min,float max) => Mathf.Lerp(min,max,(float)rng.NextDouble());

    void Terrain()
    {
        const int Step=48, Tile=15;
        Bounds area=track.GetBounds();
        area.Expand(3000);
        int width=Mathf.CeilToInt(area.size.x/Step), height=Mathf.CeilToInt(area.size.z/Step);
        var points=new Vector3[width+1,height+1];
        for(int x=0;x<=width;x++)
        for(int z=0;z<=height;z++)
        {
            float wx=area.min.x+x*Step+Range(-8,8), wz=area.min.z+z*Step+Range(-8,8);
            var q=new Vector3(wx,0,wz);
            float d=track.DistanceToTrackXZ(q);
            float ridge=Mathf.PerlinNoise(wx*.00145f+71,wz*.00145f+17);
            float crag=Mathf.PerlinNoise(wx*.0048f+11,wz*.0048f+21);
            float peak=Mathf.PerlinNoise(wx*.00093f+37,wz*.00093f+43);
            // 全幅で飛べる空間を残し、岸から切り立った崖、針葉樹の棚、遠景の雪線へ。
            float bank=Mathf.Clamp01((d-200-crag*28)/63);
            float bench=Mathf.Clamp01((d-280-crag*59)/143);
            float high=Mathf.Clamp01((d-490)/476);
            q.y=Sea-21+bank*(54+74*crag)+bench*(39+505*ridge*ridge+119*crag)
                +high*(314+891*peak)+Range(-14,14);
            points[x,z]=q;
        }
        for(int i=0;i<width;i+=Tile)
        for(int j=0;j<height;j+=Tile)
        {
            for(int x=i;x<Mathf.Min(i+Tile,width);x++)
            for(int z=j;z<Mathf.Min(j+Tile,height);z++)
            {
                var a=points[x,z]; var b=points[x,z+1];
                var c=points[x+1,z+1]; var d=points[x+1,z];
                if(Mathf.Max(Mathf.Max(a.y,b.y),Mathf.Max(c.y,d.y))<Sea) continue;
                RockFace(a,b,c,true); RockFace(c,d,a,true);
            }
            mesh.Flush("Rift cliffs");
        }
    }

    void RockFace(Vector3 a,Vector3 b,Vector3 c,bool forest=false)
    {
        Vector3 center=(a+b+c)/3;
        float slope=Mathf.Abs(Vector3.Cross(b-a,c-a).normalized.y);
        bool grass=slope>.57f && center.y<528;
        byte value=(byte)rng.Next(85,124);
        var tint=grass ? new Color32((byte)(value-34),(byte)(value+40),(byte)(value-21),Rock) :
            new Color32((byte)(value+32),(byte)(value+21),(byte)(value+15),Rock);
        mesh.Triangle(a,b,c,tint);
        if(!forest || !grass || center.y>347 || center.y<Sea+8 || rng.Next(5)>1) return;
        // 株元を三角形の面上に置く。急斜面と水面には植えない。
        int count=rng.Next(2,6);
        for(int i=0;i<count;i++)
        {
            var p=Vector3.Lerp(center,Vector3.Lerp(a,b,Range(0,1)),Range(0,.9f));
            Pine(p,Range(17,44));
        }
    }

    void Pine(Vector3 p,float h)
    {
        var crown=p+Vector3.up*h;
        var r=Vector3.right*h*.21f;
        var f=Vector3.forward*h*.21f;
        p.y-=4;
        byte green=(byte)rng.Next(61,111);
        var color=new Color32(24,green,(byte)(green-21),Rock);
        mesh.Triangle(p-r,crown,p+f,color);
        mesh.Triangle(p+f,crown,p+r,color);
        mesh.Triangle(p+r,crown,p-f,color);
        mesh.Triangle(p-f,crown,p-r,color);
    }

    // 坑口はチューブの金属枠の内側から始める。入口と出口を一つの岩山でつなぎ、
    // 空から見ても、裏側から見ても、頭上に地山が続くようにする。
    void Ridge(float begin,float end)
    {
        const int Sides=32;
        var last=new Vector3[Sides];
        var ring=new Vector3[Sides];
        void Slice(float s,int direction,int layer)
        {
            track.Frame(s,out var p,out var f,out var r,out var u);
            for(int i=0;i<Sides;i++)
            {
                float a=2*Mathf.PI*i/Sides;
                float x=Mathf.Cos(a), y=Mathf.Sin(a);
                var radial=r*x+u*y;
                if(layer==0) ring[i]=p+radial*53;
                else if(layer==1) ring[i]=p+radial*Range(68,76)+f*(direction*Range(-3,4));
                else if(layer==2) ring[i]=p+radial*Range(99,146)+f*(direction*Range(-8,13));
                else
                {
                    float width=layer==3 ? Range(204,273) : Range(335,413);
                    float top=layer==3 ? Range(186,276) : Range(322,520);
                    float bottom=p.y-Sea+131;
                    float vertical=y>0 ? y*top : -Mathf.Sqrt(-y)*bottom;
                    ring[i]=p+r*(x*width)+Vector3.up*vertical+f*Range(-20,20);
                }
            }
            if(direction<0 || layer!=0)
            {
                for(int i=0;i<Sides;i++)
                {
                    int j=(i+1)%Sides;
                    RockFace(last[i],last[j],ring[i]);
                    RockFace(ring[i],last[j],ring[j]);
                }
            }
            (last,ring)=(ring,last);
        }
        Slice(begin,1,0); Slice(begin+4,1,1); Slice(begin+21,1,2); Slice(begin+65,1,3);
        int steps=Mathf.CeilToInt((end-begin-240)/84);
        for(int i=0;i<=steps;i++) Slice(Mathf.Lerp(begin+120,end-120,i/(float)steps),1,4);
        Slice(end-65,-1,3); Slice(end-21,-1,2); Slice(end-4,-1,1); Slice(end,-1,0);
        mesh.Flush("Mountain bore");
    }

    // 支流の滝。両岸の岩棚の手前で水が落ち、裾が川に向かって広がる。
    void Cascade(float fraction,int side,float width,float rise)
    {
        track.Frame(track.Length*fraction,out var p,out _,out var r,out _);
        Vector3 back=r*side, along=Vector3.Cross(r,Vector3.up);
        Vector3 lip=p+back*250+Vector3.up*rise;
        if(track.DistanceToTrackXZ(lip)<215) return;
        float h=lip.y-Sea;
        // 両脇の岩棚を同じ頂点でつなぎ、滝を横から見たときにも奥行きを残す。
        Vector3 prevFoot=default,prevLip=default,prevRim=default,prevPeak=default;
        for(int i=-5;i<=5;i++)
        {
            float t=i*.31f;
            float outer=Mathf.Clamp01((Mathf.Abs(t)-.4f)*.97f);
            float ledge=Mathf.Abs(i)>1 ? Range(13,56) : -6;
            Vector3 shelf=lip+along*(width*t)+back*(10+outer*112)+Vector3.up*(ledge-outer*outer*h*.58f);
            Vector3 footPoint=lip+along*(width*t*1.23f)-Vector3.up*(h+5)+back*(outer*92+5);
            Vector3 rim=Vector3.Lerp(footPoint,shelf,.63f)+back*Range(-9,3);
            Vector3 peak=shelf+back*211-Vector3.up*h*.82f;
            if(i>-5)
            {
                RockFace(prevFoot,footPoint,rim); RockFace(rim,prevRim,prevFoot);
                RockFace(prevRim,rim,shelf); RockFace(shelf,prevLip,prevRim);
                RockFace(prevLip,shelf,peak); RockFace(peak,prevPeak,prevLip);
            }
            if(ledge>0) Pine(shelf,Range(21,47));
            prevFoot=footPoint; prevRim=rim; prevLip=shelf; prevPeak=peak;
        }
        var top=lip+Vector3.up*3;
        var foot=lip-Vector3.up*(h+3)-back*24;
        var reach=along*(width*.46f);
        var water=new Color32(218,255,251,Falls);
        mesh.Face(top-reach,top-reach+back*16,top+reach+back*16,top+reach,water);
        mesh.Face(foot-reach*1.16f,top-reach,top+reach,foot+reach*1.16f,water);
        mesh.Flush("Falls");
    }
}
