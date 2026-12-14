using UnityEngine;

static partial class WorksScenery
{
    // 高さは道路から桁の下面まで。建物・橋脚は、傾いた飛行断面とは別に鉛直に建てる。
    enum Crossing { Arch, Metro, Gallery, Flyover }
    static readonly (float at,float level,Crossing kind)[] Crossings =
    {
        (.018f,49,Crossing.Arch),    (.046f,51,Crossing.Metro),
        (.090f,55,Crossing.Gallery), (.237f,34,Crossing.Flyover),
        (.299f,64,Crossing.Metro),   (.342f,59,Crossing.Arch),
        (.365f,54,Crossing.Gallery), (.418f,51,Crossing.Metro),
        (.475f,15,Crossing.Flyover), (.565f,21,Crossing.Flyover),
        (.616f,60,Crossing.Gallery), (.639f,56,Crossing.Arch),
        (.669f,46,Crossing.Metro),   (.681f,64,Crossing.Gallery),
        (.722f,32,Crossing.Flyover), (.746f,58,Crossing.Flyover),
        (.812f,61,Crossing.Metro),   (.850f,50,Crossing.Arch),
        (.870f,55,Crossing.Metro),   (.910f,66,Crossing.Gallery),
        (.958f,60,Crossing.Arch),    (.984f,53,Crossing.Gallery)
    };

    static readonly Color32 Vermilion=new(230,62,34,0), Warm=new(255,206,127,100),
        Concrete=new(128,151,171,0), Teal=new(26,115,131,50), Slate=new(51,74,109,50),
        Transit=new(233,240,250,150), Apron=new(100,119,134,250);

    // 沿道の街路樹。外側は深い青緑、日が当たる頭頂だけ黄緑にする。
    static void Planter(LandscapeBatch b,Vector3 p,Quaternion rot,int seed)
    {
        b.Box(p+Vector3.up*.84f,rot,new(6,1.7f,14),Concrete);
        b.Box(p+Vector3.up*1.72f,rot,new(5,.2f,13),new Color32(18,52,45,0));
        b.Box(p+Vector3.up*4,rot,new(.93f,7,.93f),Ink);
        float h=seed%2==0?13:10;
        Vector3 Rim(int k,float height,float rad)
        {
            float a=k*Mathf.PI/3+seed;
            return p+new Vector3(Mathf.Cos(a)*rad,height,Mathf.Sin(a)*rad*1.35f);
        }
        var leaf=seed%3==0?new Color32(51,149,82,0):new Color32(32,117,94,0);
        for(int j=0;j<6;j++)
        {
            var a=Rim(j,5,3.5f); var d=Rim(j+1,5,3.5f);
            var c=Rim(j+1,h-2.8f,4.4f); var e=Rim(j,h-2.8f,4.4f);
            b.Triangle(a,d,p+Vector3.up*3.6f,leaf);
            b.Face(a,e,c,d,leaf);
            b.Triangle(e,c,p+Vector3.up*h,new Color32(112,184,86,0));
        }
    }

    static void City(Track t,LandscapeBatch b)
    {
        var rng=new System.Random(719);
        float Rand(float a,float z) => Mathf.Lerp(a,z,(float)rng.NextDouble());
        var bounds=t.GetBounds();
        var ground=bounds.center;
        ground.y=-2;
        b.Box(ground,Quaternion.identity,new(bounds.size.x+3300,3,bounds.size.z+3300),Ink);
        b.Flush("City base");
        // 背景の街区。見下ろしたときに手前の塔の谷間にも屋上が見える。
        for(float x=bounds.min.x-720;x<bounds.max.x+770;x+=177)
        {
            for(float z=bounds.min.z-715;z<bounds.max.z+780;z+=167)
            {
                var q=new Vector3(x+Rand(-30,30),-1,z+Rand(-25,25));
                if(t.DistanceToTrackXZ(q)<252) continue;
                float h=Rand(80,496), w=Rand(69,124);
                b.Box(q+Vector3.up*h*.5f,Quaternion.identity,new(w,h,w*.83f),rng.Next(2)==0?DarkGlass:Glass);
                b.Box(q+Vector3.up*(h+8),Quaternion.identity,new(w*.66f,18,w*.59f),Pearl);
            }
            b.Flush("Financial district");
        }
        Avenue(t,b);
        int count=Mathf.RoundToInt(t.Length/94);
        for(int i=0;i<count;i++)
        {
            float s=t.Length*i/count;
            t.Frame(s,out var p,out _,out var r,out _);
            var rot=Quaternion.LookRotation(Vector3.Cross(r,Vector3.up));
            for(int side=-1;side<=1;side+=2)
            {
                int key=i+(side<0?3:0);
                float w=Rand(56,100),depth=Rand(56,83),h=Rand(115,471);
                if(key%6==0) h=Rand(64,136);
                float inner=Mathf.Max(98,t.Bounds2D(s).x+18)+Rand(0,13);
                var q=p+r*side*(inner+w*.5f);
                q.y=-1;
                void Box(float dx,float y,float z,float width,float height,float length,Color32 c)
                    => b.Box(q+rot*new Vector3(dx,y,z),rot,new(width,height,length),c);
                var trim=key%4==0?Copper:Pearl;
                var glass=(key%5) switch { 0=>Glass, 1=>Teal, 2=>Slate, _=>DarkGlass };
                float face=-side*w*.5f;
                Box(0,h*.5f,0,w,h,depth,glass);
                // 上層は細い縦材と段状の屋上、歩道から見上げる低層階には店舗と張り出し庇。
                Box(face,h*.5f,depth*.30f,5,h+13,7,trim);
                Box(face,h*.5f,-depth*.42f,6,h+23,10,Pearl);
                Box(0,h-2,0,w+4,6,depth+5,trim);
                Box(0,h+11,4,w*.73f,24,depth*.65f,Ink);
                if(key%3==0) Box(0,h+42,4,2,64,2,Pearl);
                for(float y=73;y<h-30;y+=88+key%3*22)
                    Box(0,y,0,w+5,4,depth+6,key%2==0?Ink:Pearl);
                Box(face,9,0,17,19,depth+2,Slate);
                Box(face,19,0,23,3,depth+5,trim);
                Box(face-side*11.5f,18,0,.6f,.7f,depth+3,key%3==0?Blue:Warm);
                Box(face,7,-depth*.37f,20,16,3,Concrete);
                Box(face,7,depth*.37f,20,16,3,Concrete);
                if(key%3==1)
                {
                    Box(face-side*4,35,-depth*.19f,6,27,9,Ink);
                    Box(face-side*7,35,-depth*.19f,1,24,7,key%2==0?Sun:Blue);
                }
            }
            if(i%5==4 || i==count-1) b.Flush("Glass avenue");
        }
        foreach(var span in Crossings) Bridge(t,b,span.at*t.Length,span.level,span.kind);
        Splitters(t,b);
    }

    // 舗装は世界の高さ0に固定。メートル単位の横位置と道なりの距離を路面の材質に渡す。
    // 橋の影は頂点色に焼き、スマホ用に追加のライトやシャドウマップを使わない。
    static void Avenue(Track t,LandscapeBatch b)
    {
        int n=Mathf.CeilToInt(t.Length/10);
        float step=t.Length/n;
        Color32 Shade(float s)
        {
            float light=1;
            foreach(var span in Crossings)
                light=Mathf.Min(light,Mathf.SmoothStep(.35f,1,(Mathf.Abs(s-span.at*t.Length)-14)/9));
            return new Color32((byte)(light*255),0,0,200);
        }
        Vector3 Edge(float s,float x,float h)
        {
            var p=t.Point(s,x,0);
            p.y=h;
            return p;
        }
        for(int i=0;i<n;i++)
        {
            float a=step*i,z=step*(i+1);
            b.Face(Edge(a,-72,0),Edge(z,-72,0),Edge(z,72,0),Edge(a,72,0),Shade(a),Shade(z));
            int j=b.uvs.Count-4;
            b.uvs[j]=new(-72,a); b.uvs[j+1]=new(-72,z);
            b.uvs[j+2]=new(72,z); b.uvs[j+3]=new(72,a);
            for(int side=-1;side<=1;side+=2)
            {
                int x=72*side;
                var l=Edge(a,x,.45f); var r=Edge(z,x,.45f);
                b.Face(Edge(a,x,0),l,r,Edge(z,x,0),Concrete);
                b.Face(l,r,Edge(z,146*side,.45f),Edge(a,146*side,.45f),Apron);
            }
            if(i%5==0)
            {
                t.Frame(a,out _,out _,out var right,out _);
                var rot=Quaternion.LookRotation(Vector3.Cross(right,Vector3.up));
                for(int side=-1;side<=1;side+=2)
                {
                    // 歩道の照明と並木の間隔で速度を伝える。
                    float x=Mathf.Max(85,t.Bounds2D(a).x+14);
                    float y=i%15==0?21:16;
                    var basePt=Edge(a,side*x,0);
                    b.Box(basePt+Vector3.up*(y*.5f),rot,new(1.1f,y,1.1f),Ink);
                    b.Box(basePt+Vector3.up*y-right*(side*2.7f),rot*Quaternion.Euler(0,0,-side*18),new(7,1,1.1f),Pearl);
                    b.Box(basePt+Vector3.up*(y+.46f)-right*(side*5),rot,new(3,.52f,1.2f),Warm);
                    if(i%10==0)
                        b.Box(basePt+Vector3.up*y*.62f-right*side*.63f,rot,new(.45f,7,1.2f),Blue);
                    int block=i/5+(side<0?1:0);
                    if(x<=96 && (block%8)<5 && Shade(a+20).r==255)
                        Planter(b,Edge(a+20,side*(x-2),0),rot,block);
                    if(block%3==0)
                    {
                        // 低いタクシーを側道に置き、俯瞰時も街の大きさを伝える。
                        var cab=Edge(a,side*(i%2==0?59:66),0);
                        b.Box(cab+Vector3.up*.085f,rot,new(3.45f,.08f,7.45f),Ink);
                        b.Box(cab+Vector3.up*.76f,rot,new(2.9f,1.22f,6.7f),i%3==0?Copper:Pearl);
                        b.Box(cab+Vector3.up*1.62f,rot,new(2.55f,.83f,3.8f),Ink);
                        b.Box(cab+rot*new Vector3(0,.89f,-3.35f),rot,new(2.6f,.34f,.17f),side>0?Warm:Sun);
                    }
                }
            }
            if(i%51==50 || i==n-1) b.Flush("Street level");
        }
    }

    static void Bridge(Track t,LandscapeBatch b,float s,float level,Crossing kind)
    {
        t.Frame(s,out var origin,out _,out var right,out _);
        var rot=Quaternion.LookRotation(Vector3.Cross(right,Vector3.up));
        origin.y=level;
        void Box(float x,float y,float z,float width,float height,float depth,Color32 c)
            => b.Box(origin+rot*new Vector3(x,y,z),rot,new(width,height,depth),c);
        void Girder(Vector3 a,Vector3 end,float w,float h,Color32 color)
        {
            var dir=end-a;
            b.Box(origin+rot*((a+end)*.5f),rot*Quaternion.LookRotation(dir,Vector3.forward),new(w,h,dir.magnitude+.2f),color);
        }
        bool over=kind==Crossing.Flyover;
        float depth=over?35:kind==Crossing.Gallery?18:24;
        float pier=over?92:Mathf.Max(95,t.Bounds2D(s).x+15);
        Box(0,2,0,298,4,depth,Concrete);
        for(int side=-1;side<=1;side+=2)
        {
            Box(side*pier,-level*.5f,0,8,level+1,depth*.84f,Pearl);
            float edge=side*depth*.5f;
            Box(0,2,edge,302,2.8f,1.25f,Ink);
            Box(0,4,edge,301,1.25f,1.75f,kind==Crossing.Arch?Vermilion:Pearl);
            Box(0,1.6f,edge+side*.72f,296,.55f,.23f,Warm);
            if(over)
            {
                Box(0,4,side*7,300,.15f,13,Ink);
                for(int j=-8;j<=8;j++)
                    Box(j*16,4.1f,side*7,7,.05f,.47f,Pearl);
                continue;
            }
            Box(0,-.5f,edge*.82f,192,1.35f,2.8f,Ink);
            Box(0,-1.24f,edge*.82f,166,.26f,.78f,side<0?Warm:Blue);
            if(kind==Crossing.Arch)
            {
                // 朱色のアーチと吊材で、大通りの下からでも輪郭を見分けられる。
                Vector3 Rib(float x) => new(x,5+36*(1-x*x/(96*96)),edge);
                for(int j=-8;j<8;j++)
                {
                    Vector3 a=Rib(j*12);
                    Girder(a,Rib((j+1)*12),4,3,Vermilion);
                    if(j>-8) Box(a.x,(a.y+5)*.5f,edge,1.05f,a.y-5,1.3f,Pearl);
                }
            }
        }
        if(kind==Crossing.Gallery)
        {
            Box(0,13,0,281,17,depth,Teal);
            Box(0,22,0,292,2,depth+4,Pearl);
            Box(0,20,0,291,.6f,depth+1,Blue);
            for(int i=-6;i<6;i++)
                Girder(new(i*16,5,-10),new(i*16+16,21,-10),2,1.4f,Pearl);
        }
        else if(kind==Crossing.Metro)
        {
            // 高架の列車。手前の窓帯、乗降扉と連結部を見せる。
            Box(0,5,-3,260,2,10,Slate);
            for(int j=-2;j<=2;j++)
            {
                Box(j*40,10,-3,38,8,8,Transit);
                Box(j*40,6.8f,-3,38,.8f,8.15f,Vermilion);
                Box(j*40,14,-3,31,.7f,5,Concrete);
            }
        }
        else if(over)
        {
            for(int j=-1;j<=1;j++)
            {
                Box(j*29,5.34f,-10,18,2.5f,4.7f,Copper);
                Box(j*29,6.87f,-10,15,1.7f,4.4f,Slate);
            }
        }
        b.Flush(over?"Raised expressway":"Street crossing");
    }

    static void Splitters(Track t,LandscapeBatch b)
    {
        foreach(var entry in t.Features)
        {
            t.Frame(entry.s,out var p,out var f,out var r,out var u);
            var rot=Quaternion.LookRotation(f,u);
            b.Box(p+u*81,rot,new(41,260,76),DarkGlass);
            b.Box(p+u*239,rot,new(29,83,52),Glass);
            for(int side=-1;side<=1;side+=2)
            {
                Color32 cue=side==entry.RushSide?Sun:Blue;
                b.Box(p+r*(20*side)+u*81,rot,new(5,271,84),Pearl);
                b.Box(p+r*(15*side)-f*42+u*48,rot,new(5,192,9),cue);
                b.Box(p+r*(23*side)+u*47,rot,new(2,180,13),cue);
                // 低い進入でも左右の色を読み取れるよう、フィンを機首の高さに寄せる。
                for(int y=-1;y<=2;y++)
                    for(int k=-1;k<=1;k+=2)
                        b.Box(p+r*(10*side)-f*48+u*(y*25+k*4),rot*Quaternion.Euler(0,0,-side*k*35),new(12,3,2),cue);
                for(int j=0;j<3;j++)
                {
                    float z=entry.s-116+j*74;
                    t.Frame(z,out var foot,out var tangent,out var right,out var up);
                    b.Box(foot+right*(side*(t.Bounds2D(z).x+10)),Quaternion.LookRotation(tangent,up),new(2,56,3),cue);
                }
            }
            b.Flush("Sky splitter");
        }
    }
}

public partial class Track
{
    // 路面にだけ高度に応じた柔らかい影を描く。8機で材質と配列を共有する。
    Material streetSurface;
    Transform[] flyers;
    Vector4[] streetShadows;
    int flyerCount;
    static readonly int ShadowsId=Shader.PropertyToID("_CityShadows");

    public void BindStreet(Material material)
    {
        streetSurface=material;
        flyers=new Transform[GameBootstrap.ShipCount];
        streetShadows=new Vector4[flyers.Length];
        flyerCount=0;
    }

    public void RegisterFlyer(Transform ship)
    {
        if(flyers!=null && flyerCount<flyers.Length) flyers[flyerCount++]=ship;
    }

    void UpdateStreetShadows()
    {
        for(int j=0;j<flyerCount;j++)
        {
            var p=flyers[j].position;
            float r=4.3f+p.y*.086f;
            streetShadows[j]=new Vector4(p.x+p.y*.24f,p.z-p.y*.36f,1/(r*r),.68f*(1-Mathf.SmoothStep(0,1,p.y/48)));
        }
        streetSurface.SetVectorArray(ShadowsId,streetShadows);
    }
}
