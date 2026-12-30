using UnityEngine;
using static UnityEngine.Mathf;

public partial class Track
{
    internal PolarField Snow { get; set; }
}

// POLAR ARC。山肌と雪原は連続した一枚の標高データ。
// 画面、吹雪、撃墜時の着地、凍った湖への映り込みで同じ地形を参照する。
sealed class PolarField : IHeightField
{
    const int Tile=42, Step=19;
    readonly Vector3 origin;
    readonly int width,depth;
    readonly float[] height;

    public PolarField(Track track,Transform parent)
    {
        var bounds=track.GetBounds();
        origin=new Vector3(bounds.min.x-2250,0,bounds.min.z-2250);
        int Size(float span)=>Tile*CeilToInt((span+4500)/(Tile*Step))+1;
        width=Size(bounds.size.x); depth=Size(bounds.size.z);
        height=new float[width*depth];
        var ice=new float[height.Length];
        Sculpt(track,ice);
        var mat=RaceArt.CourseMaterial("PolarShelf");
        mat.SetTexture("_Grain",Resources.Load<Texture2D>("JadeGneiss"));
        mat.SetTexture("_PolarRange",Resources.Load<Texture2D>("IceRange"));
        DrawSnow(mat,parent,ice);
        Outcrops(track,new LandscapeBatch(mat,parent));
    }

    static float Noise(float x,float z) => PerlinNoise(x+83.42f,z+136.17f)-.5f;

    // 尾根を少しずつ異なる角度で重ね、細かな支尾根ほど主峰から離れると低くする。
    static float Relief(float x,float z)
    {
        float u=x*.00124f+.30f*Noise(.0023f*x,.0023f*z);
        float v=z*.00124f+.28f*Noise(.002f*z-4,.0024f*x);
        float sum=0,weight=1;
        for(int j=0;j<5;j++)
        {
            float edge=Max(0,1-Abs(Noise(u,v))*2.7f);
            sum+=edge*edge*weight;
            weight*=.30f+.155f*edge;
            float a=u;
            u=1.81f*a+1.11f*v+4.3f;
            v=1.81f*v-1.11f*a+17.1f;
        }
        return sum;
    }

    void Sculpt(Track track,float[] ice)
    {
        // 飛行範囲と隣接する頂点も保護する。高低差の大きいカーブでは低い方の断面を優先。
        var distance=new float[height.Length];
        for(int i=0;i<height.Length;i++)
        {
            height[i]=1300;
            distance[i]=1080;
        }
        for(float s=0;s<track.Length;s+=20)
        {
            track.Frame(s,out var p,out _,out _,out var up);
            var bd=track.Bounds2D(s);
            p-=origin;
            float low=p.y-Max(bd.y,58)-14;
            float reach=bd.x+Sqrt(Max(0,1-up.y*up.y))*bd.y+42;
            int cx=RoundToInt(p.x/Step),cz=RoundToInt(p.z/Step);
            const int span=60;
            for(int z=cz-span;z<=cz+span;z++)
            for(int x=cx-span;x<=cx+span;x++)
            {
                int i=z*width+x;
                float dx=x*Step-p.x,dz=z*Step-p.z;
                float range=Sqrt(dx*dx+dz*dz);
                float run=Max(0,range-reach);
                distance[i]=Min(distance[i],range);
                height[i]=Min(height[i],low+run*Min(1.85f,.16f+.0043f*run));
            }
        }

        for(int z=0;z<depth;z++)
        for(int x=0;x<width;x++)
        {
            int i=z*width+x;
            float u=origin.x+x*Step,v=origin.z+z*Step;
            float drift=Noise(u*.0037f,v*.0056f);
            float field=10+61*drift+23*Noise(.007f*u,.011f*v);
            float dist=distance[i];
            float skirt=SmoothStep(0,1,(dist-157+96*drift)/570);
            float snow=field;
            if(skirt>0)
            {
                float mass=Clamp01(.54f+Noise(u*.00086f,v*.00092f));
                float relief=Relief(u,v);
                snow+=skirt*((145+244*mass)*(.19f+.705f*relief)+64*mass);
            }
            height[i]=Min(snow,height[i])-3-2*Sin(v*.026f+u*.011f+Sin(v*.019f));
        }

        // 谷底にだけ小さな凍結湖を残す。水際の高さと反射用のマスクを同時に決める。
        Tarn(track,ice,.045f,72,174,316);
        Tarn(track,ice,.266f,-27,206,270);
        Tarn(track,ice,.643f,36,196,366);
    }

    void Tarn(Track track,float[] mask,float at,float offset,float rx,float rz)
    {
        track.Frame(at*track.Length,out var p,out _,out var right,out _);
        var f=Vector3.Cross(right,Vector3.up);
        var center=p+right*offset-origin;
        center.y=0;
        int cx=RoundToInt(center.x/Step),cz=RoundToInt(center.z/Step);
        int span=CeilToInt(Max(rx,rz)*1.8f/Step);
        float level=1000;
        float Radius(int x,int z)
        {
            var delta=new Vector3(x*Step,0,z*Step)-center;
            float a=Vector3.Dot(delta,right)/rx,b=Vector3.Dot(delta,f)/rz;
            return Sqrt(a*a+b*b)+.26f*Noise(a*2.1f,b*1.9f);
        }
        for(int z=cz-span;z<=cz+span;z++)
        for(int x=cx-span;x<=cx+span;x++)
            if(Radius(x,z)<1.25f) level=Min(level,height[z*width+x]);
        for(int z=cz-span;z<=cz+span;z++)
        for(int x=cx-span;x<=cx+span;x++)
        {
            float r=Radius(x,z);
            if(r>1.46f) continue;
            int i=z*width+x;
            height[i]=Min(height[i],Lerp(level-1,height[i],SmoothStep(0,1,(r-.94f)/.52f)));
            mask[i]=1-SmoothStep(0,1,(r-.72f)/.22f);
        }
    }

    public float Ground(Vector3 w)
    {
        var p=(w-origin)/Step;
        int x=Clamp(FloorToInt(p.x),0,width-2),z=Clamp(FloorToInt(p.z),0,depth-2),i=z*width+x;
        float u=Clamp01(p.x-x),v=Clamp01(p.z-z);
        return u+v<=1 ? (1-u-v)*height[i]+u*height[i+1]+v*height[i+width] :
            (u+v-1)*height[i+width+1]+(1-v)*height[i+1]+(1-u)*height[i+width];
    }

    // 月側の地平線の仰角から、長い山影と稜線をかすめる半影を求める。
    float Light(int x,int z)
    {
        float y=height[z*width+x],horizon=0;
        for(int t=1;t<79 && t+z<depth;t+=1+t/9)
        {
            int u=x-RoundToInt(t*.41f);
            if(u<0) break;
            horizon=Max(horizon,(height[(z+t)*width+u]-y)/(Step*t));
        }
        return 1-SmoothStep(0,1,(horizon-.28f)/.56f);
    }

    static byte Byte(float v) => (byte)RoundToInt(255*Clamp01(v));

    void DrawSnow(Material mat,Transform parent,float[] ice)
    {
        var b=new MeshBuilder();
        var colors=new System.Collections.Generic.List<Color32>();
        var samples=new Color32[height.Length];
        for(int z0=0;z0<depth-1;z0+=Tile)
        for(int x0=0;x0<width-1;x0+=Tile)
        {
            for(int z=z0;z<=z0+Tile;z++)
            for(int x=x0;x<=x0+Tile;x++)
            {
                int i=z*width+x,j=b.verts.Count;
                float west=height[z*width+Max(0,x-1)],east=height[z*width+Min(width-1,x+1)];
                float south=height[Max(0,z-1)*width+x],north=height[Min(depth-1,z+1)*width+x];
                var n=new Vector3(west-east,2*Step,south-north).normalized;
                float convex=(4*height[i]-west-east-south-north)/62;
                float sun=Light(x,z);
                b.verts.Add(origin+new Vector3(x*Step,height[i],z*Step));
                b.normals.Add(n);
                colors.Add(new Color32(Byte(sun),Byte(ice[i]),Byte(.5f+convex),0));
                // 高さと法線、日照を数値データとして送る。反射専用のカメラは不要。
                samples[i]=new Color32(Byte((height[i]+100)/1250),Byte(n.x*.5f+.5f),Byte(n.z*.5f+.5f),Byte(sun));
                if(x==x0+Tile || z==z0+Tile) continue;
                int k=j+Tile+1;
                b.tris.Add(j); b.tris.Add(k); b.tris.Add(j+1);
                b.tris.Add(k); b.tris.Add(k+1); b.tris.Add(j+1);
            }
            var mesh=RaceArt.Own(b.ToMesh("Wind-carved snow"));
            mesh.SetColors(colors);
            AeroMesh.Put(parent,mesh,mat);
            mesh.UploadMeshData(true);
            b.verts.Clear(); b.normals.Clear(); b.tris.Clear(); colors.Clear();
        }
        var grid=RaceArt.Own(new Texture2D(width,depth,TextureFormat.RGBA32,false,true)
            {name="Polar height and exposure",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear});
        grid.SetPixels32(samples);
        grid.Apply(false,true);
        mat.SetTexture("_Relief",grid);
        mat.SetVector("_Grid",new Vector4(origin.x-Step*.5f,origin.z-Step*.5f,1f/(width*Step),1f/(depth*Step)));
    }

    // 青氷の露出は2区間の片側だけ。雪面と交差する短い傾いた断層にする。
    void Outcrops(Track track,LandscapeBatch batch)
    {
        for(int site=0;site<2;site++)
        {
            int side=site==0 ? -1 : 1;
            for(int j=0;j<6;j++)
            {
                float s=(site==0?.216f:.695f)*track.Length+j*37;
                track.Frame(s,out var p,out _,out var r,out _);
                var axis=Vector3.Cross(r,Vector3.up);
                var foot=p+side*r*(251+16*Sin(j*2.6f));
                if(track.DistanceToTrackXZ(foot)<255) continue;
                foot.y=Ground(foot);
                var inward=-side*r;
                float h=27+27*Sin((j+1)*.44f)+8*Cos(j*4);
                var head=foot+Vector3.up*(h*.71f)+inward*9;
                var a=foot-Vector3.up*85;
                var b=head-axis*27-inward*19;
                var c=head+axis*21-inward*15+Vector3.up*13;
                var d=head+axis*12+inward*12-Vector3.up*16;
                var e=head-axis*18+inward*7-Vector3.up*3;
                var tip=new Color32(235,0,0,255);
                var heel=new Color32(58,0,0,255);
                batch.Face(b,c,d,e,new Color32(255,255,0,255));
                void Side(Vector3 l,Vector3 k) =>
                    batch.Face(a+(l-head)*1.35f,l,k,a+(k-head)*1.35f,heel,tip);
                Side(b,c); Side(c,d); Side(d,e); Side(e,b);
            }
        }
        batch.Flush("Blue ice shelf");
    }
}
