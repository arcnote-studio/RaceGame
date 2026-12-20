using System.Collections.Generic;
using UnityEngine;
using static AeroMesh;

// 誘導灯に合わせて空中標識を配置する。全周分を一度だけ組み、前方の標識だけを点灯する。
public sealed class FlightGuide
{
    readonly MeshRenderer renderer;
    readonly Material material;
    readonly List<(float s, MeshRenderer pair)> arches = new();
    readonly Track course;

    public FlightGuide(Track track)
    {
        course = track;
        var mesh = RaceArt.Own(new Mesh { name = "Course signals" });
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var stations = new List<Vector2>();
        var indices = new List<int>();

        // FlightSignals 原画の左下は右折標識（左折は左右反転）、右下は誘導灯の発光部。
        void Sign(float s, Vector3 origin, Vector3 x, Vector3 y, bool turn, bool mirror)
        {
            Rect tile = turn ? new Rect(20, 166, 586, 279) : new Rect(677, 131, 526, 333);
            float l = (mirror ? tile.xMax : tile.xMin) / 1254f;
            float r = (mirror ? tile.xMin : tile.xMax) / 1254f;
            float b = tile.yMin / 1254f, t = tile.yMax / 1254f;
            int j = vertices.Count;
            vertices.Add(origin-x-y); vertices.Add(origin-x+y);
            vertices.Add(origin+x+y); vertices.Add(origin+x-y);
            uv.Add(new Vector2(l,b)); uv.Add(new Vector2(l,t));
            uv.Add(new Vector2(r,t)); uv.Add(new Vector2(r,b));
            for (int k = 0; k < 4; k++) stations.Add(new Vector2(s, turn ? 1 : 0));
            indices.Add(j); indices.Add(j+1); indices.Add(j+2);
            indices.Add(j); indices.Add(j+2); indices.Add(j+3);
        }

        // 進路の上端と下端を同じ断面に置き、縦のカーブも奥行きで読めるようにする。
        // 壁や得点ゲートではないので、どこを通過しても当たり判定はない。
        const float spacing = 164;
        float lastPitch = float.NegativeInfinity;
        for (float s=spacing*.86f; s<track.Length-72; s+=spacing)
        {
            if (track.ForkAt(s,out _) || track.InTube(s,82) || track.NearFeature(s,108,108,out _,out _)) continue;
            // 砂岩の窓が目印になる手前では、青い枠がリングに重ならないよう空ける。
            if(track.CourseId==Track.Dunes && (track.Approach(s-85,415,out _)!=null ||
                Mathf.Abs(s-Track.OasisAt*track.Length)<166 ||
                (track.Overlook(s)>.4f && Mathf.FloorToInt(s/spacing)%2!=0))) continue;
            float cp=track.Length/GameBootstrap.CpPerLap;
            if (Mathf.Abs(s-Mathf.Round(s/cp)*cp)<58) continue;
            track.Frame(s,out var p,out var f,out var right,out var up);
            var bounds=track.Bounds2D(s);
            // 低空では橋と街路灯が上下の目印。扁平なアーチで前を隠さない。
            if (track.CourseId==Track.HighriseId && bounds.y<31) continue;
            bool city=track.CourseId==Track.HighriseId;
            float w=city ? bounds.x+3 : bounds.x*.87f, h=city ? bounds.y+3 : bounds.y*.86f;
            var pair=new AeroMesh { origin=p, rotation=Quaternion.LookRotation(f,up) };
            for(int side=-1;side<=1;side+=2)
            {
                float mid=side*90;
                float span=49;
                pair.Arc(Navy,28,mid-span,mid+span,S(1.5f,w,h),S(-1.4f,w,h),
                    S(-1.4f,w+3.9f,h+3.9f),S(1.5f,w+3.9f,h+3.9f));
                pair.Arc(Aqua,28,mid-span+.6f,mid+span-.6f,S(1,w-.15f,h-.15f),
                    S(-1.52f,w-.15f,h-.15f),S(-1.52f,w+1.41f,h+1.41f));
                for(int i=-2;i<=2;i++)
                {
                    float a=mid+i*21;
                    pair.Arc(Ivory,6,a-7,a+7,S(-1.5f,w+2.36f,h+2.36f),S(-1.5f,w+3.84f,h+3.84f),S(1,w+4,h+4));
                    pair.Arc(i==0?White:Aqua,2,a-1.2f,a+1.2f,S(-1.6f,w+2,h+2),S(-1.6f,w+5,h+5));
                }
            }
            arches.Add((s,pair.Attach("Altitude markers",track.transform)));

            track.Frame(s-65,out _,out var before,out _,out _);
            track.Frame(s+145,out _,out var after,out _,out _);
            float pitch=Vector3.Dot(after-before,up);
            if (Mathf.Abs(pitch)<.048f || s-lastPitch<260) continue;
            lastPitch=s;
            float sign=Mathf.Sign(pitch);
            float size=Mathf.Min(14,h*.20f);
            Vector3 spot=p-up*sign*(h-size-5);
            Sign(s,spot,up*size,-right*(size*.42f),true,pitch<0);
        }

        if(track.CourseId==Track.Night)
        foreach(var roof in Track.Hangars)
        {
            if(!roof.open) continue;
            for(float s=roof.start-370;s<roof.end+70;s+=210)
            {
                track.Frame(s,out var p,out _,out var right,out var up);
                float y=s<roof.Entry?Track.Hangar.Cruise*.74f:Track.Hangar.Cruise;
                for(int side=-1;side<=1;side+=2)
                    Sign(s,p+up*y+right*(side*75),up*(side*10),right*(-side*6),false,false);
            }
        }

        // 岩の外側は水色の誘導灯で挟む。穴を抜ける側は加速リング自体が目印。
        if(track.CourseId==Track.Dunes)
        foreach(var arch in Track.RockPasses)
        {
            float s=arch.at*track.Length;
            track.Frame(s,out var p,out var f,out var r,out var u);
            var across=arch.Across.x*r+arch.Across.y*u;
            var dir=arch.bypass.x*r+arch.bypass.y*u;
            var space=p+arch.Outside.x*r+arch.Outside.y*u-f*12;
            float width=arch.bypass.y!=0 ? 44 : 20;
            for(int side=-1;side<=1;side+=2)
                Sign(s,space+across*(width*side),dir*(9*side),-across*(6*side),false,false);
        }

        float lastTurnSign = float.NegativeInfinity;
        for (float s = 0; s < track.Length; s += Track.LightSpacing)
        {
            if(track.CourseId==Track.Dunes && track.Approach(s-65,205,out _)!=null) continue;
            if (track.ForkAt(s,out _) || track.InTube(s, 65) || track.NearFeature(s,80,80,out _,out _)) continue;
            track.Frame(s, out var p, out var forward, out var right, out var up);
            track.Frame(s-45, out _, out var before, out _, out _);
            track.Frame(s+120, out _, out var after, out _, out _);
            float bend = Vector3.Dot(after - before, right);
            float edge = .9f * track.Bounds2D(s).x;
            if (Mathf.Abs(bend) > .14f)
            {
                // カーブの外側だけに、進入してくる機体へ向けた標識を置く。
                if (s - lastTurnSign < 2 * Track.LightSpacing) continue;
                lastTurnSign = s;
                float side = -Mathf.Sign(bend);
                float size = Mathf.Min(22f, edge * .24f);
                var across = (right - forward * (side * .54f)).normalized;
                var center = p + right * (side * (edge - size - 4)) + up * 4;
                Sign(s, center, across * size, up * (size * .42f), true, bend < 0);
            }
            else
            {
                // 直線では左右一対の光で通過幅と奥行きを示し、中央を空ける。
                for (int side = -1; side <= 1; side += 2)
                {
                    var center = p + right * (side * (edge - 10));
                    Sign(s, center, up * (side * 9), right * (-side * 5.7f), false, false);
                }
            }
        }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, stations);
        mesh.SetTriangles(indices, 0);
        material = RaceArt.Own(new Material(Resources.Load<Shader>("FlightGuide")));
        material.mainTexture = RaceArt.Signals;
        material.SetFloat("_LapLength", track.Length);
        renderer = AeroMesh.Put(track.transform, mesh, material);
    }

    public void Draw(float progress, bool visible)
    {
        // 近くの数組だけ描く。反対側のコースにあるアーチが進路に重ならない。
        foreach (var arc in arches)
        {
            float ahead=course.Wrap(arc.s-progress);
            // カメラが上枠・下枠を横切る前に消す。通過後や周回直後に再表示しない。
            bool show=visible && ahead>46 && ahead<720;
            if (arc.pair.enabled!=show) arc.pair.enabled=show;
        }
        renderer.enabled = visible;
        if (visible) material.SetFloat("_Progress", progress);
    }

    // 深いカーブでも進路の矢印を操縦ボタンや機体に重ねない。
    public static Vector2 LimitCue(Vector2 pt, float width, float height)
    {
        float bottom = Mathf.Lerp(.68f, .44f, Mathf.InverseLerp(width-height*.58f, width-height*.47f, pt.x));
        if (Mathf.Abs(pt.x-width*.5f) < height*.28f) bottom = .566f;
        pt.y = Mathf.Clamp(pt.y, height*.161f, height*bottom);
        return pt;
    }
}
