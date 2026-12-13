using UnityEngine;

// 近景は沿道数百mごとにまとめる。窓、鋼板の継ぎ目と溶湯の流れは材質内で描く。
static class WorksScenery
{
    static readonly Color32 Pearl=new(225,242,249,0), Ink=new(28,52,82,0),
        Copper=new(252,152,40,0), Glass=new(41,144,185,50), DarkGlass=new(32,78,124,50),
        Sun=new(255,179,22,100), Blue=new(14,238,255,100), Steel=new(76,85,106,150),
        Coal=new(44,44,62,150), Rust=new(157,66,42,150), Melt=new(255,77,8,200),
        Stripe=new(251,151,34,250);

    public static void Build(Track t,Transform parent)
    {
        var material=RaceArt.Own(new Material(Resources.Load<Shader>("Works")));
        material.SetFloat("_Route",t.CourseId);
        var batch=new LandscapeBatch(material,parent);
        if(t.CourseId==Track.HighriseId) City(t,batch);
        else Mill(t,batch,parent);
    }

    static void City(Track t,LandscapeBatch b)
    {
        var rng=new System.Random(719);
        float Rand(float a,float z) => Mathf.Lerp(a,z,(float)rng.NextDouble());
        var bounds=t.GetBounds();
        var ground=bounds.center;
        ground.y=-45;
        b.Box(ground,Quaternion.identity,new(bounds.size.x+3300,8,bounds.size.z+3300),DarkGlass);
        b.Flush("Lower city");

        // 斜めにずらした外周の街区。遠方の塔が別の区間を横切らないようにする。
        for(float x=bounds.min.x-810;x<bounds.max.x+880;x+=173)
        {
            for(float z=bounds.min.z-840;z<bounds.max.z+880;z+=167)
            {
                var q=new Vector3(x+Rand(-30,30),-40,z+Rand(-25,25));
                if(t.DistanceToTrackXZ(q)<290) continue;
                float h=Rand(98,623);
                float w=Rand(62,118);
                b.Box(q+Vector3.up*h*.5f,Quaternion.identity,new(w,h,w*.83f),rng.Next(2)==0?DarkGlass:Glass);
                b.Box(q+Vector3.up*(h+12),Quaternion.identity,new(w*.66f,26,w*.59f),Pearl);
            }
            b.Flush("Financial district");
        }

        int count=Mathf.RoundToInt(t.Length/106);
        for(int i=0;i<count;i++)
        {
            float s=t.Length*i/count;
            t.Frame(s,out var p,out _,out var r,out _);
            var rot=Quaternion.LookRotation(Vector3.Cross(r,Vector3.up));
            for(int side=-1;side<=1;side+=2)
            {
                float w=Rand(65,103),depth=Rand(70,96),h=p.y+Rand(94,410);
                var q=p+r*side*(132+w*.5f+Rand(0,14));
                if(t.DistanceToTrackXZ(q)<w*.5f+124) continue;
                q.y=-45;
                void Box(float dx,float y,float z,float width,float height,float length,Color32 c)
                    => b.Box(q+rot*new Vector3(dx,y,z),rot,new(width,height,length),c);
                var trim=(i+side)%3==0?Copper:Pearl;
                Box(0,h*.5f,0,w,h,depth,rng.Next(2)==0?Glass:DarkGlass);
                // 幅の異なる縦リブ、張り出す庇、機械室と頂部のアンテナ。
                Box(-side*w*.50f,h*.5f,depth*.27f,6,h+13,8,trim);
                Box(-side*w*.50f,h*.5f,-depth*.42f,7,h+26,12,Pearl);
                Box(-side*w*.52f,h*.5f,-depth*.27f,4,h,2,trim);
                Box(0,h-2,0,w+4,6,depth+5,trim);
                Box(0,h+11,4,w*.73f,24,depth*.65f,Ink);
                if(i%3==0) Box(0,h+42,4,2,64,2,Pearl);
                for(float y=61;y<h-28;y+=82+(i%3)*21)
                    Box(0,y,0,w+5,4,depth+6,(i%2==0)?Ink:Pearl);
            }
            if(i%6==3 && !t.NearFeature(s,150,150,out _,out _))
            {
                t.Frame(s,out _,out var f,out _,out var u);
                var span=Quaternion.LookRotation(f,u);
                float y=i%12==3?149:-143;
                b.Box(p+u*y,span,new(337,22,42),DarkGlass);
                b.Box(p+u*(y-13),span,new(338,6,48),Pearl);
                b.Box(p+u*(y+13),span,new(338,5,48),Copper);
            }
            if(i%5==4 || i==count-1) b.Flush("Glass avenue");
        }

        foreach(var entry in t.Features)
        {
            // 塔の外形は通過判定と同じ座標系で作り、急カーブでも左右の通り道を確保。
            t.Frame(entry.s,out var p,out var f,out var r,out var u);
            var rot=Quaternion.LookRotation(f,u);
            b.Box(p,rot,new(41,418,76),DarkGlass);
            b.Box(p-u*260,rot,new(40,180,75),Ink);
            b.Box(p+u*239,rot,new(29,83,52),Glass);
            for(int side=-1;side<=1;side+=2)
            {
                Color32 cue=side==entry.RushSide?Sun:Blue;
                b.Box(p+r*(20*side),rot,new(5,427,84),Pearl);
                b.Box(p+r*(15*side)-f*41,rot,new(6,312,9),cue);
                b.Box(p+r*(23*side),rot,new(2,240,13),cue);
                for(int y=-2;y<=2;y++)
                {
                    // 外へ開く二枚の光るフィン。走行する高さにかかわらず側を読める。
                    for(int k=-1;k<=1;k+=2)
                        b.Box(p+r*(10*side)-f*46+u*(y*38+k*6),rot*Quaternion.Euler(0,0,-side*k*35),new(16,4,2),cue);
                }
                for(int j=0;j<3;j++)
                {
                    float z=entry.s-116+j*74;
                    t.Frame(z,out var foot,out var tangent,out var right,out var up);
                    b.Box(foot+right*(side*111),Quaternion.LookRotation(tangent,up),new(4,185,8),cue);
                }
            }
            b.Flush("Sky splitter");
        }
    }

    static void Mill(Track t,LandscapeBatch b,Transform parent)
    {
        // 熱い圧延ラインの上にガントリー、上段に冷却管。筒の外もすべて自由飛行。
        int count=Mathf.CeilToInt(t.Length/29);
        for(int i=0;i<count;i++)
        {
            float a=t.Length*i/count, z=t.Length*(i+1)/count;
            t.Frame(a,out var p,out var f,out var r,out var u);
            t.Frame(z,out var end,out _,out var re,out var ue);
            var rot=Quaternion.LookRotation(f,u);
            void Strip(float x,float y,float x2,float y2,Color32 c)
                => b.Face(p+r*x+u*y,p+r*x2+u*y2,end+re*x2+ue*y2,end+re*x+ue*y,c);
            void Beam(Vector3 from,Vector3 to,float w,float h,Color32 c)
                => b.Box((from+to)*.5f,Quaternion.LookRotation(to-from,u),new(w,h,(to-from).magnitude+1),c);
            Strip(-83,-128,83,-128,Melt);
            Strip(-172,172,172,172,Coal);
            for(int side=-1;side<=1;side+=2)
            {
                Strip(side*172,-137,side*172,174,i%5==0?Rust:Steel);
                Strip(side*83,-129,side*83,-114,Steel);
                Strip(side*83,-114,side*175,-114,Coal);
                Strip(side*83,-118,side*83,-116,Sun);
                Strip(side*155,-95,side*155,-86,Melt);
                // 沿道の冷却管は直線の継ぎ目をカラーで覆う。
                for(int pipe=0;pipe<2;pipe++)
                {
                    float x=(pipe==0 ? 141:153)*side, y=pipe==0 ? 69:-34, rad=pipe==0?13:21;
                    for(int k=0;k<10;k++)
                    {
                        float angle=.2f*Mathf.PI*k, next=angle+.2f*Mathf.PI;
                        Strip(x+rad*Mathf.Cos(angle),y+rad*Mathf.Sin(angle),
                            x+rad*Mathf.Cos(next),y+rad*Mathf.Sin(next),pipe==0?Copper:Coal);
                    }
                    if(i%3==0) b.Box(p+r*x+u*y,rot,new(rad*2.15f,rad*2.15f,6),Steel);
                }
                if(i%2==0)
                {
                    b.Box(p+r*(side*144)+u*17,rot,new(26,286,10),i%8==0?Rust:Coal);
                    b.Box(p+r*(side*129)+u*6,rot,new(5,124,12),Coal);
                    b.Box(p+r*(side*128)-u*38,rot,new(6,31,13),Stripe);
                    b.Box(p+r*(side*126)+u*24,rot,new(2,53,5),i%6==0?Blue:Sun);
                    b.Box(p+r*(side*126)-u*67,rot,new(4,12,19),Steel);
                }
                float left=i%2==0?16:94;
                Beam(p+r*(side*146)+u*left,end+re*(side*146)+ue*(110-left),8,7,Rust);
                Strip(side*119,112,side*147,142,Steel);
                Strip(side*124,117,side*129,122,i%3==0?Blue:Ink);
            }
            if(i%4==0)
            {
                b.Box(p+u*131,rot,new(292,19,15),Rust);
                b.Box(p+u*119,rot,new(265,6,22),Coal);
                b.Box(p+u*115,rot,new(148,2,6),i%8==0?Blue:Sun);
                b.Box(p-u*111,rot,new(278,9,16),Coal);
            }
            if(i%16==15 || i==count-1) b.Flush("Rolling mill");
        }
        foreach(var gate in t.Features)
        {
            t.Frame(gate.s,out var p,out var f,out var r,out var u);
            var rot=Quaternion.LookRotation(f,u);
            for(int k=-1;k<=1;k+=2)
            {
                b.Box(p+r*(k*122),rot,new(12,216,18),Stripe);
                b.Box(p+u*(k*105),rot,new(246,14,22),Coal);
                b.Box(p+u*(k*97),rot,new(226,3,18),Sun);
                for(int x=-8;x<=8;x++)
                    b.Box(p+r*(x*13)+u*(k*103),rot,new(9,14,24),Rust);
            }
            b.Flush("Heat exchanger");
            var mat=RaceArt.Own(new Material(Resources.Load<Shader>("HeatVent")));
            var field=new LandscapeBatch(mat,parent);
            var right=r*117;
            var up=u*98;
            field.Face(p-right-up,p-right+up,p+right+up,p+right-up,new Color32(255,255,255,0));
            field.Flush("Steam curtain");
            t.BindVent(gate,mat);
        }
    }
}

public partial class Track
{
    // 同じゲーム内時刻で表示と判定を動かす。ポーズ中は噴出口も止まる。
    Material[] vents;
    static readonly int GapId=Shader.PropertyToID("_Gap");
    public void BindVent(Feature gate, Material material)
    {
        vents??=new Material[Features.Length];
        vents[gate.index]=material;
        material.SetFloat("_HalfGap",Feature.HalfGap);
        material.SetFloat(GapId,gate.Gap(Time.time));
    }

    void LateUpdate()
    {
        if(vents==null) return;
        for(int i=0;i<vents.Length;i++) vents[i].SetFloat(GapId,Features[i].Gap(Time.time));
    }
}
