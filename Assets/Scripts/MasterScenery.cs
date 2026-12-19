using UnityEngine;
using static AeroMesh;
using static LandscapeBatch;

// コース外の景観は区間ごとの一括描画。分岐の内壁だけは飛行判定と同じ断面を使う。
static class MasterScenery
{
    static readonly Color32 Cliff=new(104,125,128,Rock), Slate=new(54,70,98,Metal),
        Chalk=new(218,226,220,Metal), Signal=new(255,76,48,Sign), Teal=new(55,244,251,Sign);
    public static void Build(Track t,Transform parent)
    {
        int id=t.CourseId;
        var rng=new System.Random(7733+id);
        float Next(float lo,float hi) => Mathf.Lerp(lo,hi,(float)rng.NextDouble());
        var b=new LandscapeBatch(t,parent);
        if(id==Track.Infinity)
        {
            // 開けた部分には外筒の磁気コイルがフレームとして見える。
            for(float s=-810;s<880;s+=152)
                Coil(t,parent,s,Mathf.Lerp(177,76,Mathf.Abs(s)/900),true);
            return;
        }
        var rain=new MeshBuilder();
        for(int j=0;j*137<t.Length;j++)
        {
            float s=j*137;
            t.Frame(s,out var p,out var f,out var r,out var u);
            var q=Quaternion.LookRotation(f,u);
            var bounds=t.Bounds2D(s);
            bool mid=t.ForkAt(s,out var fork);
            if(mid)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    var a=fork.Offset(side);
                    var c=p+r*a.x+u*a.y;
                    var rail=new AeroMesh {origin=c,rotation=q};
                    for(int k=0;k<4;k++)
                    {
                        float ang=k*90;
                        float x=fork.vertical?136:68,y=fork.vertical?52:87;
                        rail.Arc(Navy,9,ang-17,ang+17,S(2,x+4,y+4),S(-2,x+4,y+4),S(-2,x,y),S(2,x,y));
                        rail.Arc(side==fork.FastSide?Gold:Aqua,9,ang-17,ang+17,S(-2.3f,x+2,y+2),S(-2.3f,x,y));
                    }
                    rail.Attach("Fork guides",parent);
                }
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                float edge=bounds.x+42;
                var foot=p+r*(sign*edge);
                foot.y=-87;
                if(id==Track.Prism)
                {
                    if(s>=t.Length*PrismCavern.StartAt-150 && s<=t.Length*PrismCavern.EndAt+150) continue;
                    for(int i=0;i<6;i++)
                    {
                        float height=Next(138,495),w=Next(18,54),x=Next(66,294);
                        var basePoint=foot+r*sign*x+f*Next(-95,95);
                        if(t.DistanceToTrackXZ(basePoint)<194) continue;
                        var lean=Quaternion.AngleAxis(Next(-14,14),r)*Quaternion.AngleAxis(-sign*Next(1,17),Vector3.forward);
                        var hue=Color.Lerp(new Color(.24f,.45f,.92f),new Color(.89f,.49f,.96f),Next(0,1));
                        Color32 tint=hue; tint.a=Foliage;
                        Pillar(b,basePoint,lean,w,height,tint,true);
                        Pillar(b,basePoint+r*sign*w,lean,w*.58f,height*.71f,tint,true);
                    }
                }
                if(id==Track.Driver)
                {
                    float h=Next(222,620);
                    var peak=foot+r*sign*Next(240,640);
                    if(t.DistanceToTrackXZ(peak)>385) Pillar(b,peak,Quaternion.identity,Next(128,252),h,Cliff,false);
                    var pier=p+r*sign*(bounds.x+21);
                    b.Box(pier-u*(p.y*.5f+58),q,new(22,p.y+146,28),Slate);
                    b.Box(pier,q,new(29,41,34),Chalk);
                    b.Box(pier+u*12,q,new(30,4,36),Signal);
                    for(int k=-1;k<=1;k++)
                        b.Box(pier-r*sign*14.7f+u*(k*7-5),q,new(2,4,32),Slate);
                    if(j%3==1)
                    {
                        var mast=pier+u*39;
                        b.Box(mast,q,new(5,94,6),Chalk);
                        b.Box(mast+u*45,q,new(8,6,9),Signal);
                    }
                }
                if(id==Track.Split)
                {
                    float rise=Next(367,666);
                    var peak=foot+r*sign*Next(131,195);
                    if(t.DistanceToTrackXZ(peak)>224) Pillar(b,peak,Quaternion.identity,157,rise,Cliff,false);
                    if((j+sign)%4==0 || mid)
                    {
                        float dist=bounds.x+32;
                        var bottom=p+r*sign*dist;
                        bottom.y=-83;
                        var cross=f*62;
                        var top=bottom+Vector3.up*(rise*.68f)+r*sign*24;
                        rain.AddQuad(bottom-cross,top-cross,top+cross,bottom+cross,-sign*r);
                        b.Box(top,q,new(54,14,136),Cliff);
                    }
                    if(j%4==0)
                    {
                        var tower=foot+Vector3.up*198;
                        b.Box(tower,q,new(38,449,43),Slate);
                        for(int k=0;k<6;k++)
                        {
                            b.Box(tower+u*(k*52-51),q,new(48,15,54),Cliff);
                            b.Box(tower+u*(k*52-42),q,new(43,3,49),Teal);
                        }
                    }
                }
            }
            if(j%4==3) b.Flush("Master landscape");
        }
        b.Flush("Master landscape");
        if(id==Track.Driver)
        {
            for(float s=270;s<2270;s+=145) Coil(t,parent,s,Mathf.Lerp(164,91,t.TubeAmount(s)),false);
            for(int i=0;i<9;i++) Coil(t,parent,t.Length*.201f+55+i*82,83+i*12,false);
            foreach(var g in t.BoostGates)
                if(g.super && !t.InTube(g.s,405)) Coil(t,parent,g.s,165,false);
        }
        if(id==Track.Split)
        {
            Channels(t,b,false);
            Channels(t,b,true);
            var falls=RaceArt.Own(new Material(Resources.Load<Shader>("RiftWater")));
            falls.SetTexture("_Grain",Resources.Load<Texture2D>("JadeGneiss"));
            falls.SetVector("_Size",new Vector4(125,387,0,0));
            AeroMesh.Put(parent,RaceArt.Own(rain.ToMesh("Cascades")),falls);
        }
    }

    static void Channels(Track t,LandscapeBatch b,bool vertical)
    {
        float start=Track.ForkStart(t.Length,vertical);
        Vector3[] Cross(float at)
        {
            var fork=new Track.Fork(vertical,at);
            float x=vertical?158:fork.Span+1, y=vertical?fork.Span+1:165;
            var v=new Vector3[6];
            for(int i=0;i<4;i++) v[i]=t.Point(start+at,i==0||i==3?-x:x,i<2?-y:y);
            // 左岸の屋根は分岐でのみ現れ、右岸には空が開ける。
            v[4]=t.Point(start+at,-x-173,126);
            v[5]=t.Point(start+at,-x-173,-146);
            return v;
        }
        var a=Cross(0);
        const int sections=98;
        for(int j=1;j<=sections;j++)
        {
            var c=Cross(Track.ForkLength*j/sections);
            for(int k=0;k<4;k++) b.Face(a[k],c[k],c[(k+1)%4],a[(k+1)%4],Cliff);
            if(!vertical && j>14 && j<82)
            {
                b.Face(a[3],c[3],c[4],a[4],Cliff);
                b.Face(a[4],c[4],c[5],a[5],Cliff);
            }
            a=c;
            if(j%22==0) b.Flush("Fork cliffs");
        }
        b.Flush("Fork cliffs");
    }

    static void Coil(Track t,Transform parent,float s,float radius,bool plasma)
    {
        t.Frame(s,out var p,out var f,out _,out var u);
        var ring=new AeroMesh {origin=p,rotation=Quaternion.LookRotation(f,u)};
        var light=plasma?Aqua:new Color32(255,63,39,255);
        float r=radius;
        ring.Loft(Navy,64,R(-8,r),R(-9,r+16),R(8,r+16),R(9,r),R(-8,r));
        ring.Loft(light,64,R(-7,r+1),R(-6,r-1),R(5,r-1));
        for(int i=0;i<16;i++)
        {
            float a=i*22.5f;
            ring.Arc(Ivory,5,a+2,a+20,R(-10,r+3),R(-14,r+9),R(-6,r+26),R(5,r+23));
            ring.Arc(light,3,a+6,a+17,R(-14.2f,r+10),R(-12,r+16));
            ring.Arc(Steel,3,a+11,a+14,R(-11,r+20),R(-8,r+42),R(5,r+46));
        }
        ring.Attach("Induction coil",parent);
    }

    static void Pillar(LandscapeBatch b,Vector3 root,Quaternion q,float radius,float height,Color32 color,bool gem)
    {
        int n=gem?6:10;
        Vector3 V(int i,float y,float r)
        {
            float a=i*(Mathf.PI*2/n);
            float w=radius*r*(gem?1:.9f+.08f*Mathf.Sin(i*7.5f+root.z*.043f));
            return root+q*new Vector3(Mathf.Sin(a)*w,y*height,Mathf.Cos(a)*w);
        }
        for(int i=0;i<n;i++)
        {
            Vector3 a=V(i,0,1),c=V(i+1,0,1);
            Vector3 p=V(i,gem?.78f:.62f,.81f),d=V(i+1,gem?.78f:.62f,.81f);
            b.Face(a,p,d,c,color);
            if(gem) b.Triangle(p,V(0,1,0),d,color);
            else
            {
                Vector3 m=V(i,.95f,.58f),k=V(i+1,.95f,.58f);
                b.Face(p,m,k,d,color);
                b.Triangle(m,V(0,1,0),k,color);
            }
        }
    }
}
