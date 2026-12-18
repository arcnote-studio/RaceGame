using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// CALDERAだけの地形。同じ火口の位置を山の縁、溶岩、噴煙、飛ぶ岩で共有する。
sealed class CalderaScenery : MeshBuilder
{
    internal const float LakeY=-64;
    const float Tau=2*PI;
    readonly System.Random rng=new(43051);
    readonly List<Color> data=new();
    readonly Track track;
    readonly Transform parent;
    readonly Material rock;
    readonly CalderaEffects fx;
    float Range(float min,float max) => Lerp(min,max,(float)rng.NextDouble());

    public static void Build(Track t,Transform parent) => new CalderaScenery(t,parent);

    CalderaScenery(Track t,Transform root)
    {
        track=t;
        parent=root;
        rock=RaceArt.Own(new Material(Resources.Load<Shader>("Caldera")));
        rock.SetTexture("_Crust",Resources.Load<Texture2D>("CalderaLava"));
        rock.SetTexture("_Rock",Resources.Load<Texture2D>("JadeGneiss"));
        fx=root.gameObject.AddComponent<CalderaEffects>();
        fx.Init(t);
        var bounds=t.GetBounds();
        Vector3 c=bounds.center, r=Vector3.right*(bounds.extents.x+2450), f=Vector3.forward*(bounds.extents.z+2450);
        c.y=LakeY;
        AddQuad(c-r-f,c-r+f,c+r+f,c+r-f,Vector3.up);
        for(int i=0;i<4;i++) data.Add(Color.clear);
        Commit("Lava lake",root);
        DistantPeaks(bounds);
        Foreground();
        foreach(var h in t.Hazards) Eruption(h);
    }

    // 区画ごとにカリング。頂点色に流路の太さ、谷の深さ、流れの位相と材質を格納。
    MeshRenderer Commit(string name,Transform root)
    {
        var mesh=RaceArt.Own(ToMesh(name));
        mesh.SetColors(data);
        mesh.RecalculateNormals();
        var renderer=AeroMesh.Put(root,mesh,rock);
        mesh.UploadMeshData(true);
        verts.Clear(); normals.Clear(); uvs.Clear(); tris.Clear(); data.Clear();
        return renderer;
    }

    void Vertex(Vector3 p,Vector2 uv,Color label)
    {
        verts.Add(p); normals.Add(Vector3.up); uvs.Add(uv); data.Add(label);
    }

    void Join(int a,int b)
    {
        tris.Add(a); tris.Add(a+1); tris.Add(b);
        tris.Add(b); tris.Add(a+1); tris.Add(b+1);
    }

    void DistantPeaks(Bounds bounds)
    {
        // 遠景は幅の広い稜線を重ねる。高い山の間に噴煙の見える隙間を残す。
        for(float z=bounds.min.z-1740;z<bounds.max.z+1750;z+=608)
        {
            for(float x=bounds.min.x-1780;x<bounds.max.x+1760;x+=606)
            {
                var p=new Vector3(x+Range(-125,125),LakeY,z+Range(-115,115));
                float d=track.DistanceToTrackXZ(p);
                if(d<720 || d>1910) continue;
                float width=Min(d-185,Range(375,671)), height=Range(348,843);
                bool live=rng.Next(3)==0;
                Peak(p+height*Vector3.up,width,height,live?Range(.82f,1.32f):0,live?.23f:.08f,16);
                if(live) fx.Vent(p+height*Vector3.up,Range(64,105));
            }
            if(verts.Count>0) Commit("Outer caldera",parent);
        }
    }

    bool NearVent(Vector3 p,float radius)
    {
        foreach(var h in track.Hazards)
        {
            Vector3 delta=track.Point(h.s,0,0)-p;
            delta.y=0;
            if(delta.sqrMagnitude<(radius+221)*(radius+221)) return true;
        }
        return false;
    }

    void Foreground()
    {
        // 交差する別区間からも飛行幅を確保。開始直後は対岸の噴火と手前の岩棚を見せる。
        for(int i=0;i*202<track.Length;i++)
        {
            float s=i*202;
            track.Frame(s,out var p,out _,out var right,out _);
            for(int side=-1;side<=1;side+=2)
            {
                bool opening=i==2 && side==-1 || i==4 && side==1;
                if(opening || (i+(side==1?2:0))%4==0)
                {
                    float distance=opening?(side<0?379:450):Range(377,628);
                    var peak=p+side*right*distance;
                    float radius=Min(track.DistanceToTrackXZ(peak)-151,Range(253,418));
                    if(radius>147 && !NearVent(peak,radius))
                    {
                        peak.y=opening?p.y+(side<0?142:205):Range(198,502);
                        bool live=opening || rng.Next(4)!=0;
                        Peak(peak,radius,peak.y-LakeY,live?Range(.93f,1.46f):.36f,Range(.185f,.32f),34);
                        if(live) fx.Vent(peak,Clamp(radius*.226f,40,79));
                    }
                }
                var v=p+right*side*Range(219,313);
                float w=Min(track.DistanceToTrackXZ(v)-134,Range(78,147));
                if(w<42 || NearVent(v,w)) continue;
                // 低い岩棚と、噴煙のない岩峰。飛行中に溶岩湖を見通せる高さを残す。
                bool ridge=(i+(side>0?2:0))%5==0;
                float h=ridge?Range(193,295):Range(44,145);
                v.y=LakeY+h;
                Peak(v,w,h,ridge?.19f:0,ridge?.09f:Range(.21f,.47f),15);
                if(!ridge && rng.Next(3)==0)
                    fx.Vent(new Vector3(v.x,LakeY,v.z)-side*right*w,12);
            }
            if(i%5==4 && verts.Count>0) Commit("Lava slopes",parent);
        }
        if(verts.Count>0) Commit("Rim",parent);
    }

    void Peak(Vector3 top,float radius,float height,float activity,float rim,int n,Vector3 outward=default)
    {
        bool roadside=outward.sqrMagnitude>.1f;
        int layers=n>20?9:5;
        int rivers=rng.Next(4,8);
        float phase=Range(0,Tau);
        // 上ほど急な斜面。放射状の尾根を上下に連続させ、火口は中央を掘り下げる。
        for(int j=0;j<=layers+1;j++)
        {
            bool inside=j>layers;
            float t=Min(1,j/(float)layers);
            float width=inside?rim*.7f:rim+(1-rim)*Pow(1-t,roadside?1.23f:1.39f);
            for(int i=0;i<=n;i++)
            {
                float u=i/(float)n, a=Tau*(i%n)/n+phase;
                float ridge=.49f*Sin(5*a+phase)+.28f*Sin(9*a+t*3)+.23f*Cos(13*a-.72f);
                float jag=Sin(a*7+t*16+phase)+.57f*Cos(a*3-t*12);
                float radial=width*(.91f+.14f*ridge+.05f*jag);
                float angle=a+.046f*Sin(3*a+5*t)+.024f*Cos(a*7-t*8);
                float level=height*(t-1)+Min(height,roadside?154:345)*(.042f*ridge+.018f*jag);
                if(j==0) level=-height-15;
                if(inside) level=-Min(.082f*height,14);
                var slope=new Vector3(Sin(angle)*radius*radial,0,Cos(angle)*radius*radial);
                if(roadside)
                {
                    // 航路脇の噴出口は山腹の手前に寄せ、麓を外側へ張り出す。
                    // 別の曲がり角が迫る時も、飛行域を覆う部分だけを引っ込める。
                    slope+=outward*(radius*.74f*(1-t));
                    if(track.DistanceToTrackXZ(top+slope)<121)
                    {
                        float lo=0,hi=1;
                        for(int m=0;m<6;m++)
                        {
                            float mid=(lo+hi)*.5f;
                            if(track.DistanceToTrackXZ(top+slope*mid)<121) hi=mid;
                            else lo=mid;
                        }
                        slope*=lo;
                    }
                }
                var p=top+slope+Vector3.up*level;
                float flow=activity*(.66f+.24f*Sin(3*a+.7f)+.12f*Cos(a*5)+.10f*jag);
                Vertex(p,new Vector2(u*rivers+phase,t),new Color(flow,.5f+.5f*ridge,phase,.32f));
                if(i==0 || j==0) continue;
                int b=verts.Count-2;
                Join(b-n-1,b);
            }
        }
        // 内側を別頂点で閉じ、溶岩面の法線と斜面を分ける。
        int last=verts.Count-n-1;
        int center=verts.Count;
        var pool=new Color(activity,0,phase,.63f);
        Vertex(top-Vector3.up*Min(.082f*height,14),Vector2.zero,pool);
        for(int i=0;i<=n;i++)
        {
            Vertex(verts[last+i],Vector2.zero,pool);
            if(i==0) continue;
            tris.Add(center); tris.Add(center+i); tris.Add(center+i+1);
        }
    }

    void Eruption(Track.Hazard hazard)
    {
        track.Frame(hazard.s,out var p,out var f,out _,out var u);
        var frame=new GameObject("Eruption").transform;
        frame.SetParent(parent,false);
        frame.SetPositionAndRotation(p,Quaternion.LookRotation(f,u));
        var start=frame.TransformPoint(hazard.LavaAtAge(0));
        var end=frame.TransformPoint(hazard.LavaAtAge(Track.Hazard.Period));
        // 噴出口と反対岸の着弾口は当たり判定の放物線の両端に合わせる。
        foreach(var lip in new[]{start,end})
        {
            float height=Max(52,lip.y-LakeY);
            float width=Clamp(height*.83f+58,148,293);
            Vector3 outward=frame.right*Sign(Vector3.Dot(lip-p,frame.right));
            Peak(lip,width,height,1.38f,30/width,32,outward);
        }
        Commit("Lava vents",parent);

        const int n=24,bands=14;
        for(int j=0;j<=bands;j++)
        for(int i=0;i<=n;i++)
        {
            float a=(i%n)*Tau/n;
            float b=PI*(j/(float)bands-.5f);
            var dir=new Vector3(Cos(a)*Cos(b),Sin(b),Sin(a)*Cos(b));
            float lump=Sin(dir.x*6+dir.y*3)*Cos(dir.z*8-dir.y)+.55f*Sin(dir.y*12+dir.z*6+dir.x);
            float r=15.7f+1.58f*lump+.71f*Sin(dir.x*17+dir.z*23+dir.y*14);
            Vertex(dir*r,Vector2.zero,new Color(.5f+.3f*lump,0,0,1));
            if(i==0 || j==0) continue;
            int bottom=verts.Count-n-3;
            Join(bottom+n+1,bottom);
        }
        hazard.moving=Commit("Incandescent rock",frame).transform;
        hazard.moving.localPosition=hazard.Lava(Time.time);
    }
}
