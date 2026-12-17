using UnityEngine;
using static UnityEngine.Mathf;

public partial class Track
{
    internal DesertTerrain Sand { get; set; }
}

// 砂岩の風食窓。狭い断面から前後の斜面へ輪をつなぎ、岩を貫く開口を作る。
sealed class DesertScenery
{
    readonly Track track;
    readonly DesertTerrain land;
    readonly LandscapeBatch rock;
    readonly System.Random rng=new(8765);
    float Range(float a,float b)=>Lerp(a,b,(float)rng.NextDouble());

    public static void Build(Track track,Transform parent)
    {
        _=new DesertScenery(track,parent);
    }

    DesertScenery(Track t,Transform parent)
    {
        track=t;
        track.Sand=land=new DesertTerrain(track);
        var mat=RaceArt.CourseMaterial("DuneStone");
        mat.SetTexture("_Rock",Resources.Load<Texture2D>("RedSandstone"));
        rock=new LandscapeBatch(mat,parent);
        Bridge();
        Massif();
        Mesas();
        ValleyFloor();
        land.Draw(mat,parent,track);
        land.Oasis(mat,parent,track);
    }

    static Color32 Strata(float shade) => new((byte)(255*Clamp01(shade)),255,255,100);
    void Band(Vector3[] a,Vector3[] b,float from,float to)
    {
        for(int i=0;i<a.Length;i++)
        {
            int j=(i+1)%a.Length;
            rock.Face(a[i],b[i],b[j],a[j],Strata(from),Strata(to));
        }
    }

    void Bridge()
    {
        foreach(var h in track.Hazards)
        {
            var gap=Track.RockPasses[h.index];
            track.Frame(h.s,out var p,out var f,out var r,out var u);
            TunnelMouth(p,f,r,u,gap.center,gap.radii,172,123,h.index);
            for(int side=-1;side<=1;side+=2)
            {
                // 迂回側には柱を立てず、上下に抜ける岩では両脚を飛行範囲の外に置く。
                if(gap.bypass.x==side) continue;
                Vector3 q=p+r*(side*184);
                Stack(q,Range(48,66),Range(105,202),.89f);
                Stack(q+f*23+r*(side*77),Range(40,60),Range(89,164),.79f);
            }
            rock.Flush("Eroded arch");
        }
    }

    // 内壁は最狭部の楕円と一致。奥行きと輪郭は層ごとにずらし、入口には斜めに光が差す。
    void TunnelMouth(Vector3 p,Vector3 f,Vector3 r,Vector3 u,Vector2 center,
                     Vector2 aperture,float span,float height,int seed,bool tube=false)
    {
        int count=tube?48:80;
        var throat=new Vector3[count];
        var outside=new Vector3[count];
        for(int i=0;i<count;i++)
        {
            float a=i*(2*PI/count);
            float x=Cos(a),y=Sin(a);
            throat[i]=p+r*(center.x+aperture.x*x)+u*(center.y+aperture.y*y);
            float k=Pow(Pow(Abs(x),4)+Pow(Abs(y),4),-.25f);
            float shape=.99f+.12f*Sin(3*a+seed)+.058f*Cos(7*a-2*seed)+.045f*Sin(19*a);
            if(tube)
                outside[i]=p+r*(span*x*k*shape)+u*(height*y*k*shape);
            else
            {
                var arch=Track.RockPasses[seed];
                var radial=new Vector2(x,y)*k;
                float cross=Vector2.Dot(arch.Across,radial)*194;
                float face=Mathf.Clamp01(.5f+.55f*Vector2.Dot(arch.bypass,radial));
                // 通路側の輪郭は判定と同じ断面。反対側のみ風食による凹凸をつける。
                float lip=Lerp(-185*shape,arch.Edge(cross),face);
                Vector2 q=arch.Across*cross+arch.bypass*lip;
                outside[i]=p+r*q.x+u*q.y;
            }
        }
        for(int side=-1;side<=1;side+=2)
        {
            Vector3[] last=throat;
            float shade=.36f;
            for(int j=1;j<=5;j++)
            {
                var next=new Vector3[count];
                float t=j switch {1=>.044f,2=>.178f,3=>.53f,4=>.87f,_=>1};
                float depth=j switch {1=>11,2=>25,3=>34,4=>22,_=>0};
                float light=j switch {1=>.47f,2=>.84f,3=>1,4=>.91f,_=>.75f};
                for(int i=0;i<count;i++)
                {
                    float striation=Sin(i*1.41f+j*5.37f+side+seed*.71f);
                    float swell=1+.27f*Sin(i*.622f+seed)+striation*.14f;
                    float q=t+(j<5?t*.086f*striation:0);
                    next[i]=Vector3.Lerp(throat[i],outside[i],q)+f*(side*depth*swell*(tube?1.45f:.72f));
                }
                Band(last,next,shade,light);
                last=next; shade=light;
            }
        }
    }

    void Massif()
    {
        var tube=track.Route.tunnels[0]*track.Length;
        Vector3[] last=null;
        int n=CeilToInt((tube.y-tube.x)/46);
        for(int j=0;j<=n;j++)
        {
            float s=Lerp(tube.x,tube.y,(float)j/n);
            track.Frame(s,out var p,out var f,out var r,out var u);
            if(j==0 || j==n)
                TunnelMouth(p,f,r,u,Vector2.zero,new Vector2(54,54),221,172,9+j,true);
            var next=new Vector3[24];
            for(int k=0;k<next.Length;k++)
            {
                float a=k*(2*PI/next.Length);
                float radius=1+.072f*Sin(k*5+j*2.3f)+.15f*Sin(j*.63f);
                next[k]=p+(r*(Cos(a)*185)+u*(Sin(a)*154))*radius;
            }
            if(last!=null) Band(last,next,1,1);
            last=next;
            if(j%3==0)
                for(int side=-1;side<=1;side+=2)
                    Stack(p+r*(side*186),Range(86,119),Range(205,360),1.13f);
        }
        rock.Flush("Tunnel massif");
    }

    void Mesas()
    {
        for(int j=0;j<90;j++)
        {
            float s=(j+Range(-.25f,.25f))*track.Length/90;
            track.Frame(s,out var p,out _,out var r,out _);
            bool high=s>track.Length*.56f && s<track.Length*.855f;
            float side=j%2==0?1:-1;
            // 低空では岩陰をかすめる。台地の先は背の高い岩を遠ざけ、見下ろす空間を開ける。
            for(int k=0;k<2;k++)
            {
                float radius=k==0?Range(24,69):Range(76,186);
                float space=k==0&&!high ? Range(115,196) : Range(410,1100);
                var q=p+r*(side*(space+radius));
                if(track.DistanceToTrackXZ(q)<radius*1.32f+113 || (q-land.lake).sqrMagnitude<310*310) continue;
                float height=radius*Range(.78f,2.56f);
                Stack(q,radius,height,Range(.62f,1.25f));
                if(k!=0) continue;
                var step=Vector3.Cross(r,Vector3.up);
                for(int pebble=0;pebble<3;pebble++)
                {
                    var rockPos=q+step*Range(-108,108)-side*r*radius*.6f;
                    if(track.DistanceToTrackXZ(rockPos)<135) continue;
                    Stack(rockPos,Range(6,21),Range(8,32),1);
                }
            }
            if(j%9==8) rock.Flush("Sandstone outcrops");
        }
        rock.Flush("Sandstone outcrops");
    }

    // 低空区間で横をかすめた残丘を今度は上から見せ、降下中の高度の目安にする。
    void ValleyFloor()
    {
        for(int j=0;j<5;j++)
        {
            float s=track.Length*(.642f+.023f*j);
            track.Frame(s,out var p,out var f,out var r,out _);
            var basePoint=p+r*(j%2==0?116:-174);
            for(int i=0;i<6;i++)
            {
                float radius=i==0?Range(33,49):Range(10,25);
                var q=i==0?basePoint:basePoint+f*Range(-58,88)+r*Range(-79,69);
                float h=radius*Range(1.3f,2.4f);
                if(land.Ground(q)+h+75<p.y-track.Bounds2D(s).y)
                    Stack(q,radius,h,Range(.68f,1.35f));
            }
        }
        rock.Flush("Dune valley");
    }

    // 侵食されやすい層を一段えぐった残丘。裾は砂の下まで伸ばす。
    void Stack(Vector3 center,float radius,float h,float stretch)
    {
        center.y=land.Ground(center);
        land.Shade(center,radius,h);
        float phase=Range(0,6.28f);
        int res=h>45?12:7;
        var last=new Vector3[res];
        var next=new Vector3[res];
        float shade=.43f;
        void Stratum(float y,float size,float light)
        {
            for(int i=0;i<res;i++)
            {
                float a=i*2*PI/res;
                float scale=size*radius*(1+.13f*Cos(3*a+phase)+.052f*Sin(5*a-phase+y));
                float level=y<0 ? Min(-h,-26) : h*(y+.051f*Cos(a+phase)+.021f*Sin(i*8));
                next[i]=center+new Vector3(Cos(a)*scale+radius*.17f*y*Cos(phase),level,Sin(a)*scale*stretch);
            }
            if(y>=0) Band(last,next,shade,light);
            shade=light;
            (next,last)=(last,next);
        }
        Stratum(-.16f,1,.4f);
        Stratum(.155f,.96f,.85f);
        Stratum(.32f,.66f,.72f);
        Stratum(.357f,.72f,.97f);
        Stratum(.69f,.57f,.81f);
        Stratum(.714f,.63f,1);
        Stratum(.98f,.52f,1);
        for(int i=0;i<res;i++)
            rock.Triangle(last[i],last[(i+1)%res],center+Vector3.up*h,Strata(1));
    }
}
