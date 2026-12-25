using UnityEngine;
using static LandscapeBatch;

// 谷底を掘った連続地形と、筒を包む岩盤。全コースで共通の機体座標・筒の内径は変えない。
sealed class MountainValley
{
    readonly System.Random rng=new(304);
    readonly LandscapeBatch mesh;
    readonly Track track;
    readonly Transform parent;
    readonly Material falls;

    MountainValley(Track track,Transform parent)
    {
        this.track=track;
        this.parent=parent;
        falls=RaceArt.Own(new Material(Resources.Load<Shader>("RiftWater")));
        falls.SetTexture("_Grain",Resources.Load<Texture2D>("JadeGneiss"));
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
        for(int i=0;i<Track.FallCount;i++) valley.HiddenEntrance(track.FallStation(i));
    }

    float Range(float min,float max) => Mathf.Lerp(min,max,(float)rng.NextDouble());

    void Terrain()
    {
        const int Step=36, Tile=20;
        Bounds area=track.GetBounds();
        area.Expand(3000);
        int width=Mathf.CeilToInt(area.size.x/Step), height=Mathf.CeilToInt(area.size.z/Step);
        var points=new Vector3[width+1,height+1];
        for(int x=0;x<=width;x++)
        for(int z=0;z<=height;z++)
        {
            float wx=area.min.x+x*Step+Range(-6,6), wz=area.min.z+z*Step+Range(-6,6);
            var q=new Vector3(wx,0,wz);
            float d=track.DistanceToTrackXZ(q);
            float ridge=Mathf.PerlinNoise(wx*.00145f+71,wz*.00145f+17);
            float crag=Mathf.PerlinNoise(wx*.0048f+11,wz*.0048f+21);
            float peak=Mathf.PerlinNoise(wx*.00093f+37,wz*.00093f+43);
            // 全幅で飛べる空間を残し、岸から切り立った崖、針葉樹の棚、遠景の雪線へ。
            float bank=Mathf.Clamp01((d-205-crag*28)/52);
            float bench=Mathf.Clamp01((d-266-crag*70)/115);
            float high=Mathf.Clamp01((d-490)/476);
            q.y=Sea-21+bank*(67+91*crag)+bench*(52+546*ridge*ridge+139*crag)
                +high*(314+891*peak)+Range(-14,14);
            points[x,z]=q;
        }
        var normals=new Vector3[width+1,height+1];
        for(int x=0;x<=width;x++)
        for(int z=0;z<=height;z++)
        {
            var east=points[Mathf.Min(x+1,width),z]-points[Mathf.Max(x-1,0),z];
            var north=points[x,Mathf.Min(z+1,height)]-points[x,Mathf.Max(z-1,0)];
            normals[x,z]=Vector3.Cross(north,east).normalized;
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
                RockFace(a,b,c,true,normals[x,z],normals[x,z+1],normals[x+1,z+1]);
                RockFace(c,d,a,true,normals[x+1,z+1],normals[x+1,z],normals[x,z]);
            }
            mesh.Flush("Rift cliffs");
        }
    }

    void RockFace(Vector3 a,Vector3 b,Vector3 c,bool forest=false,Vector3 na=default,Vector3 nb=default,Vector3 nc=default)
    {
        Vector3 center=(a+b+c)/3;
        float slope=Mathf.Abs(Vector3.Cross(b-a,c-a).normalized.y);
        bool grass=slope>.57f && center.y<528;
        int start=mesh.verts.Count;
        mesh.Triangle(a,b,c,new Color32(255,255,255,Rock));
        if(!forest) return;
        // 尾根の稜線を残し、隣接する三角形の明暗をなじませる。
        Vector3 face=mesh.normals[start];
        mesh.normals[start]=Vector3.Lerp(face,na,.76f).normalized;
        mesh.normals[start+1]=Vector3.Lerp(face,nb,.76f).normalized;
        mesh.normals[start+2]=Vector3.Lerp(face,nc,.76f).normalized;
        if(!grass || center.y>347 || center.y<Sea+8 || rng.Next(5)>1) return;
        int count=rng.Next(2,5);
        for(int i=0;i<count;i++)
        {
            var p=Vector3.Lerp(center,Vector3.Lerp(a,b,Range(0,1)),Range(0,.9f));
            Pine(p,Range(14,33));
        }
    }

    void Pine(Vector3 p,float h)
    {
        p.y-=3;
        var right=new Vector3(.92f,0,.39f);
        var forward=Vector3.Cross(right,Vector3.up);
        int green=rng.Next(71,119);
        // 上下二段の枝を重ねて、梢の方を明るくする。
        for(int tier=0;tier<2;tier++)
        {
            Vector3 mid=p+Vector3.up*(h*tier*.34f);
            Vector3 tip=p+Vector3.up*(h*(.71f+.29f*tier));
            float w=h*(.204f-.064f*tier);
            int g=green+21*tier;
            var color=new Color32((byte)(g*.34f),(byte)g,(byte)(g*.81f),Foliage);
            Vector3 r=right*w, f=forward*w;
            mesh.Triangle(mid-r,tip,mid+f,color);
            mesh.Triangle(mid+f,tip,mid+r,color);
            mesh.Triangle(mid+r,tip,mid-f,color);
            mesh.Triangle(mid-f,tip,mid-r,color);
        }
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
        Sheet(top,foot,along,back,width*.46f,"Falls");
        mesh.Flush("Falls ledge");
    }

    // 坑口の上から川まで落ちる滝。棚は飛行範囲の上、幕だけを通過する。
    void HiddenEntrance(float station)
    {
        track.Frame(station,out var p,out var forward,out var right,out _);
        Vector3 back=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
        Vector3 lip=p+Vector3.up*174+back*22;
        Vector3 foot=p-Vector3.up*(p.y-Sea+4)-back*21;
        Vector3 prev=default,prevTop=default,prevRear=default;
        for(int i=-9;i<=9;i++)
        {
            float x=i*17;
            float bank=Mathf.SmoothStep(0,1,(Mathf.Abs(x)-69)/69);
            Vector3 front=lip+right*x+back*(1+bank*Range(1,32));
            Vector3 edge=front+Vector3.up*(bank*Range(19,67)-4);
            Vector3 under=front+Vector3.down*Range(21,49)+back*Range(1,12);
            Vector3 rear=front+back*158+Vector3.up*(bank*28-14);
            if(i>-9)
            {
                RockFace(prev,under,edge); RockFace(prev,edge,prevTop);
                RockFace(prevTop,edge,rear); RockFace(prevTop,rear,prevRear);
            }
            if(bank>.1f) Pine(edge,Range(17,34));
            prev=under; prevTop=edge; prevRear=rear;
        }
        mesh.Flush("Rift overhang");
        Sheet(lip,foot,right,back,89,"Veil");
    }

    // 岩棚からせり出し、細く分かれながら裾へ広がる。幅と高さを別の座標で流す。
    void Sheet(Vector3 lip,Vector3 foot,Vector3 side,Vector3 back,float halfWidth,string name)
    {
        var batch=new MeshBuilder();
        const int cols=28;
        float[] levels={0,.14f,.33f,.51f,.68f,.81f,.91f,.966f,.992f,1,1.01f};
        float h=lip.y-foot.y;
        for(int j=0;j<levels.Length;j++)
        for(int i=0;i<=cols;i++)
        {
            float x=2f*i/cols-1,y=levels[j];
            float f=1-Mathf.Min(y,1);
            float depth=Mathf.Sqrt(f);
            Vector3 p=Vector3.Lerp(lip,foot,f)+back*((f-depth)*16+1.55f*Mathf.Sin(x*21)*depth);
            p+=side*x*halfWidth*(1+.22f*f);
            if(y>1) p+=back*27;
            int v=batch.verts.Count;
            batch.verts.Add(p);
            batch.normals.Add(-back);
            batch.uvs.Add(new Vector2(x,y));
            if(i==0 || j==0) continue;
            int u=v-cols-1;
            batch.tris.Add(u-1);batch.tris.Add(v-1);batch.tris.Add(v);
            batch.tris.Add(u-1);batch.tris.Add(v);batch.tris.Add(u);
        }
        var sheet=RaceArt.Own(batch.ToMesh(name));
        var renderer=AeroMesh.Put(parent,sheet,falls);
        var props=new MaterialPropertyBlock();
        props.SetVector("_Size",new Vector4(halfWidth,h,name=="Veil"?1:0,0));
        renderer.SetPropertyBlock(props);
        sheet.UploadMeshData(true);
    }
}
