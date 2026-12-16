using UnityEngine;

// 中心線を一定距離ごとに標本化する。コース図は1レースに1回だけ描き、現在地だけを毎フレーム移動。
// HELIX は上下に重なる周を区別するため、高さを含めた斜め上からの投影にする。
sealed class CourseMap
{
    const int Width=256, Height=184, Steps=512;
    readonly Vector2[] path=new Vector2[Steps+1];
    readonly Track track;
    readonly Vector2[] fork;
    readonly float scale;
    public readonly Texture2D diagram;

    public CourseMap(Track track):this(track.CourseId,track) {}

    public static Texture2D Preview(int id) => new CourseMap(id,null).diagram;

    CourseMap(int id,Track track)
    {
        this.track=track;
        bool coil=id==Track.HelixId;
        var knots=Track.Courses[id].path;
        // 選択画面は制御点間隔が不均一なので、分岐位置はサンプル番号でなく道のりから求める。
        float[] distance=id==Track.Split && track==null ? new float[Steps+1] : null;
        Vector3 previous=default;
        Vector2 low=new(float.MaxValue,float.MaxValue), high=-low;
        for(int i=0;i<=Steps;i++)
        {
            Vector3 p;
            if (track!=null) track.Frame(track.Length*i/Steps,out p,out _,out _,out _);
            else
            {
                // 選択画面ではレース本体や地形を生成せず、同じ制御点から中心線だけを求める。
                int n=knots.Length;
                float t=(float)i*n/Steps;
                int k=Mathf.FloorToInt(t)%n;
                p=Track.Centripetal(knots[(k+n-1)%n],knots[k],knots[(k+1)%n],knots[(k+2)%n],t-Mathf.Floor(t));
                p.y*=Track.Pace/Track.HScale;
                if(distance!=null && i>0) distance[i]=distance[i-1]+Vector3.Distance(p,previous)*Track.HScale;
                previous=p;
            }
            var pt=new Vector2(p.x,coil?p.z*.58f+p.y*.815f:p.z);
            low=Vector2.Min(low,pt);
            high=Vector2.Max(high,pt);
            path[i]=pt;
        }
        scale=Mathf.Min((Width-36)/(high.x-low.x),(Height-34)/(high.y-low.y));
        var center=new Vector2(Width,Height)*.5f;
        for(int i=0;i<=Steps;i++) path[i]=center+(path[i]-(low+high)*.5f)*scale;

        if(id==Track.Split)
        {
            // 上下の分岐も判別できるように横幅を広げて描画。橙の線が短縮・加速側。
            fork=new Vector2[Steps+1];
            float length=track!=null ? track.Length : distance[Steps];
            for(int i=1;i<Steps;i++)
            {
                float s=distance!=null ? distance[i] : length*i/Steps;
                bool upper=s>length*.42f;
                float d=s-Track.ForkStart(length,upper);
                float ramp=Mathf.SmoothStep(0,1,Mathf.Min(d,Track.ForkLength-d)/400);
                Vector2 v=(path[i+1]-path[i-1]).normalized;
                fork[i]=new Vector2(v.y,-v.x)*(ramp*9);
            }
        }

        var plot=new Color32[Width*Height];
        Color32 edge=new(7,23,53,245), air=new(197,237,255,255), tube=new(46,204,255,255);
        void Stroke(Vector2 a,Vector2 b,float r,Color32 ink)
        {
            Vector2 v=b-a;
            float inv=1/Mathf.Max(.000001f,v.sqrMagnitude);
            int x0=(int)(Mathf.Min(a.x,b.x)-r-1),y0=(int)(Mathf.Min(a.y,b.y)-r-1);
            int x1=(int)(Mathf.Max(a.x,b.x)+r+1),y1=(int)(Mathf.Max(a.y,b.y)+r+1);
            x0=Mathf.Max(0,x0); y0=Mathf.Max(0,y0);
            x1=Mathf.Min(Width-1,x1); y1=Mathf.Min(Height-1,y1);
            for(int y=y0;y<=y1;y++)
            for(int x=x0;x<=x1;x++)
            {
                var delta=new Vector2(x,y)-a;
                float f=Mathf.Clamp01(Vector2.Dot(delta,v)*inv);
                if((delta-v*f).sqrMagnitude<=r*r) plot[y*Width+x]=ink;
            }
        }
        for(int pass=0;pass<2;pass++)
        for(int i=0;i<Steps;i++)
        {
            bool tunnel=track!=null && track.InTube(track.Length*(i+.5f)/Steps);
            float stroke=pass==0?5:track==null?4.7f:tunnel?3.8f:2.45f;
            if(fork!=null && (fork[i]!=Vector2.zero || fork[i+1]!=Vector2.zero))
            {
                for(int side=-1;side<=1;side+=2)
                {
                    bool upper=distance!=null ? distance[i]>distance[Steps]*.42f : i>Steps*.42f;
                    bool fast=upper?side>0:side<0;
                    Stroke(path[i]+fork[i]*side,path[i+1]+fork[i+1]*side,stroke,
                        pass==0?edge:fast?new Color32(255,189,68,255):tube);
                }
            }
            else Stroke(path[i],path[i+1],stroke,pass==0?edge:tunnel?tube:air);
        }
        for(int i=0;i<(track==null?1:GameBootstrap.CpPerLap);i++)
        {
            int k=i*Steps/GameBootstrap.CpPerLap;
            Vector2 at=path[k];
            Vector2 arm=Vector2.Perpendicular((path[k+1]-at).normalized)*(i==0?7:4);
            Stroke(at-arm,at+arm,3,edge);
            Stroke(at-arm,at+arm,2,i==0 ? new Color32(255,210,58,255) : new Color32(255,255,255,255));
        }
        diagram=RaceArt.Own(new Texture2D(Width,Height,TextureFormat.RGBA32,true));
        diagram.name="Course chart";
        diagram.wrapMode=TextureWrapMode.Clamp;
        diagram.filterMode=FilterMode.Trilinear;
        diagram.SetPixels32(plot);
        diagram.Apply(true,true);
    }

    public Vector2 Position(float progress,Rect rect,out float heading,int branch=0)
    {
        float cursor=track.Wrap(progress)*Steps/track.Length;
        int i=Mathf.Min(Steps-1,(int)cursor);
        var p=Vector2.Lerp(path[i],path[i+1],cursor-i);
        if(fork!=null && branch!=0) p+=Mathf.Sign(branch)*Vector2.Lerp(fork[i],fork[i+1],cursor-i);
        Vector2 v=path[(i+2)%Steps]-path[(i+Steps-1)%Steps];
        heading=Mathf.Atan2(v.x,v.y)*Mathf.Rad2Deg;
        return new Vector2(rect.x+p.x*rect.width/Width,rect.yMax-p.y*rect.height/Height);
    }

    public Vector2 RivalPosition(HoverShip other,HoverShip player,Rect map,Vector2 origin,float clearance)
    {
        int branch=other.Branch;
        var pt=Position(other.Progress,map,out float heading,branch);
        var delta=pt-origin;
        float distance=delta.magnitude;
        if(distance>=clearance) return pt;

        // 矢印に隠れる近さだけ、機体の左右差も使って矢印の縁に寄せる。
        // 分岐を挟む相手は、コース図上の分岐方向をそのまま使う。
        float angle=heading*Mathf.Deg2Rad;
        var right=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        if(branch==player.Branch)
            delta+=right*((other.X-player.X)*scale*map.width/Width*(1-distance/clearance));
        return origin+(delta.sqrMagnitude>.000001f ? delta.normalized : right)*clearance;
    }
}

public partial class RaceHUD
{
    CourseMap courseMap;
    readonly (Vector2 anchor,Vector2 point,Color color)[] mapDots=new (Vector2,Vector2,Color)[GameBootstrap.ShipCount];
    Rect MapRect
    {
        get
        {
            float side=Unit*(Screen.width<1.58f*Screen.height?.248f:.298f);
            return new Rect(Screen.width-SidePad-Unit*.029f-side,Unit*.022f,side,side*.72f);
        }
    }

    bool Undersea => game.track.CourseId==Track.AbyssId;
    float CaptionHeight => (Undersea?.067f:.036f)*Unit;

    Rect MapArea
    {
        get
        {
            var map=MapRect;
            map.height+=CaptionHeight;
            return map;
        }
    }

    void DrawMap(HoverShip ship)
    {
        courseMap??=new CourseMap(game.track);
        Rect map=MapRect;
        float u=Unit;
        Fill(map,new Color(.017f,.052f,.127f,.72f));
        GUI.DrawTexture(map,courseMap.diagram);
        var pt=courseMap.Position(ship.Progress,map,out float direction,ship.Branch);
        float arrow=Mathf.Max(14,u*.043f);
        DrawMapRivals(ship,map,pt,arrow);
        Icon(6,pt,arrow,1,direction,outline:true);
        float height=game.track.Point(ship.Progress,ship.X,ship.Y).y;
        var caption=new Rect(map.x,map.yMax,map.width,CaptionHeight);
        Fill(caption,Navy);
        if(Undersea)
        {
            caption.height=.033f*u;
            bool magnetic=ship.OnWall;
            Label(caption,magnetic?"WALL RIDE":"FREE FLIGHT",.023f,TextAnchor.MiddleCenter,magnetic?Lemon:RepairMint);
            caption.y+=.031f*u;
            Label(caption,"DEPTH  "+Mathf.RoundToInt(560-height)+" m",.022f,TextAnchor.MiddleCenter,Frost);
            return;
        }
        Label(caption,"ALT  "+Mathf.RoundToInt(height)+" m",.024f,TextAnchor.MiddleCenter,Frost);
    }

    void DrawMapRivals(HoverShip ship,Rect map,Vector2 player,float arrow)
    {
        float radius=Mathf.Max(1.7f,Unit*.0052f);
        float clearance=arrow*.44f+radius;
        int count=0;
        foreach(var rival in game.racers)
        {
            var other=rival.ship;
            if(other==ship || other==null || rival.finished || other.Recovering) continue;
            var pt=courseMap.RivalPosition(other,ship,map,player,clearance);
            mapDots[count++]=(pt,pt,MarkerColor(rival));
        }

        // 密集した点だけを均等に離す。分岐で隣の道へ移らないよう、ずらす量は点の直径未満。
        float gap=radius*2.15f;
        for(int pass=0;pass<3;pass++)
        for(int i=0;i<count;i++)
        for(int j=0;j<i;j++)
        {
            var delta=mapDots[i].point-mapDots[j].point;
            if(delta.sqrMagnitude>=gap*gap) continue;
            float d=delta.magnitude;
            var axis=d>.01f ? delta/d : Vector2.right;
            // 直線で縦に並ぶ集団もコースに沿って伸ばしすぎず、横に少し分ける。
            if(pass==0) axis+=Vector2.Perpendicular(axis)*((i+j)%2==0?.55f:-.55f);
            var push=axis*((gap-d)*.5f);
            mapDots[i].point+=push;
            mapDots[j].point-=push;
        }

        float rim=radius*1.46f;
        for(int i=0;i<count;i++)
        {
            var (anchor,point,color)=mapDots[i];
            var dot=anchor+Vector2.ClampMagnitude(point-anchor,radius*1.8f);
            var delta=dot-player;
            if(delta.sqrMagnitude<clearance*clearance) dot=player+delta.normalized*clearance;
            dot.x=Mathf.Clamp(dot.x,map.x+rim,map.xMax-rim);
            dot.y=Mathf.Clamp(dot.y,map.y+rim,map.yMax-rim);
            MapDot(dot,rim,Navy);
            MapDot(dot,radius,color);
        }
    }

    void MapDot(Vector2 at,float radius,Color color)
    {
        var rect=new Rect(at.x-radius,at.y-radius,radius*2,radius*2);
        GUI.DrawTexture(rect,white,ScaleMode.StretchToFill,true,0,color,0,radius);
    }
}
