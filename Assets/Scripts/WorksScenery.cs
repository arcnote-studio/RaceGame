using UnityEngine;

// 近景は沿道数百mごとにまとめる。窓、鋼板の継ぎ目と溶湯の流れは材質内で描く。
static partial class WorksScenery
{
    static readonly Color32 Pearl=new(225,242,249,0), Ink=new(28,52,82,0),
        Copper=new(252,152,40,0), Glass=new(41,144,185,50), DarkGlass=new(32,78,124,50),
        Sun=new(255,179,22,100), Blue=new(14,238,255,100), Steel=new(76,85,106,150),
        Coal=new(44,44,62,150), Rust=new(157,66,42,150), Melt=new(255,77,8,200),
        Stripe=new(251,151,34,250);

    public static void Build(Track t,Transform parent)
    {
        var material=RaceArt.CourseMaterial("Works");
        material.SetFloat("_Route",t.CourseId);
        var batch=new LandscapeBatch(material,parent);
        if(t.CourseId==Track.HighriseId)
        {
            t.BindStreet(material);
            var trees=new Grove(parent,t.CourseId);
            City(t,batch,trees);
            trees.Flush();
        }
        else
        {
            material.SetTexture("_Slag",Resources.Load<Texture2D>("CalderaLava"));
            Mill(t,batch,parent);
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
            {
                var v0=p+r*x+u*y; var v1=p+r*x2+u*y2;
                var v2=end+re*x2+ue*y2; var v3=end+re*x+ue*y;
                b.Face(v0,v1,v2,v3,c);
                if(y==y2 && y<0 && Mathf.Abs(x-x2)>30)
                    t.CrashQuad(v0,v1,v2,v3,c.Equals(Melt)?SurfaceWake.Surface.Lava:SurfaceWake.Surface.Dust);
            }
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
                t.CrashDeck(p-u*106.5f,rot,278,16);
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
        if(streetSurface!=null) UpdateStreetShadows();
        if(vents==null) return;
        for(int i=0;i<vents.Length;i++) vents[i].SetFloat(GapId,Features[i].Gap(Time.time));
    }
}
