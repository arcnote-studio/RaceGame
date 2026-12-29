using UnityEngine;
using static UnityEngine.Mathf;

public partial class Track
{
    internal PolarField Snow { get; set; }
}

// POLAR ARC。飛行断面を変えず、その下に風紋の雪原を敷く。
// 撃墜と粉雪は描画した三角形と同じ高さを参照する。
sealed class PolarField : IHeightField
{
    const int Tile=40, Step=26;
    readonly Vector3 origin;
    readonly int width,depth;
    readonly float[] height;
    float[] shade;
    readonly System.Random rng=new(1803);
    float Pick(float a,float b) => Lerp(a,b,(float)rng.NextDouble());

    public PolarField(Track track,Transform parent)
    {
        var bounds=track.GetBounds();
        origin=new Vector3(bounds.min.x-2250,0,bounds.min.z-2250);
        int Size(float span)=>Tile*CeilToInt((span+4500)/(Tile*Step))+1;
        width=Size(bounds.size.x); depth=Size(bounds.size.z);
        height=new float[width*depth];
        shade=new float[height.Length];
        Sculpt(track);
        var mat=RaceArt.CourseMaterial("PolarShelf");
        mat.SetTexture("_Grain",Resources.Load<Texture2D>("JadeGneiss"));
        var ice=new LandscapeBatch(mat,parent);
        Bridge(track,ice,.048f,1);
        Bridge(track,ice,.708f,-1);
        ice.Flush("Polar ice bridges");
        Shelves(track,ice);
        DrawSnow(mat,parent);
        shade=null;
    }

    void Sculpt(Track track)
    {
        // 近景を平原のまま保ち、コース外周の遠景だけに雪の稜線を立てる。
        var bounds=track.GetBounds();
        // なだらかな吹きだまり。低い区間では左右端、機体の傾きと隣接頂点も含めて掘り下げる。
        for(int z=0;z<depth;z++)
        for(int x=0;x<width;x++)
        {
            float u=origin.x+x*Step,v=origin.z+z*Step;
            float wind=u*.008f+v*.016f+1.7f*Sin(u*.009f-v*.003f);
            float drift=.5f+.5f*Sin(wind);
            float outer=Max(Abs(u-bounds.center.x)-bounds.extents.x,Abs(v-bounds.center.z)-bounds.extents.z);
            float ridge=0;
            if(outer>600)
            {
                float spine=1-Abs(Sin(.0053f*u+.0037f*v+Sin(.0061f*v-.0043f*u)));
                ridge=SmoothStep(0,1,(outer-600)/610)*(112+222*spine+68*Abs(Sin(wind*1.3f))
                    +33*Cos(.053f*u-.039f*v)+23*Sin(.106f*v+.057f*u));
            }
            height[z*width+x]=ridge+2+32*Sin(.0039f*u+.0024f*v)+18*Cos(.0076f*v-.006f*u)
                +29*drift*drift+5*Sin(.035f*v+.019f*u+.9f*Sin(wind));
        }
        for(float s=0;s<track.Length;s+=16)
        {
            track.Frame(s,out var p,out _,out _,out var up);
            var bd=track.Bounds2D(s);
            p-=origin;
            float low=p.y-Max(bd.y,58)-13;
            if(low>90) continue;
            float reach=bd.x+Sqrt(Max(0,1-up.y*up.y))*bd.y+50;
            int cx=RoundToInt(p.x/Step),cz=RoundToInt(p.z/Step);
            int span=CeilToInt((reach+405)/Step);
            for(int z=cz-span;z<=cz+span;z++)
            for(int x=cx-span;x<=cx+span;x++)
            {
                int i=z*width+x;
                float dx=x*Step-p.x,dz=z*Step-p.z;
                float d=Max(0,Sqrt(dx*dx+dz*dz)-reach);
                float cap=low+.0011f*d*d;
                height[i]=Min(height[i],cap);
            }
        }
        for(int z=0;z<depth;z++)
        for(int x=0;x<width;x++)
        {
            int i=z*width+x;
            float u=origin.x+x*Step,v=origin.z+z*Step;
            height[i]-=3.2f+2*Sin(v*.026f+u*.011f+Sin(v*.019f))+.95f*Cos(.043f*u-.025f*v);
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

    // 左奥からの光。接地部の濃い青と長い半影を静的な頂点色にする。
    void Shadow(Vector3 p,float radius,float h)
    {
        float r=radius*1.38f+18;
        p-=origin;
        for(int k=0;k<=4;k++)
        {
            float u=p.x+h*k*.18f,v=p.z-h*k*.12f;
            for(int z=FloorToInt((v-r)/Step);z<=CeilToInt((v+r)/Step);z++)
            for(int x=FloorToInt((u-r)/Step);x<=CeilToInt((u+r)/Step);x++)
            {
                float a=x*Step-u,b=z*Step-v;
                int i=z*width+x;
                shade[i]=Max(shade[i],(1-k*.16f)*(1-(a*a+b*b)/(r*r)));
            }
        }
    }

    void DrawSnow(Material mat,Transform parent)
    {
        var b=new MeshBuilder();
        var colors=new System.Collections.Generic.List<Color32>();
        for(int z0=0;z0<depth-1;z0+=Tile)
        for(int x0=0;x0<width-1;x0+=Tile)
        {
            for(int z=z0;z<=z0+Tile;z++)
            for(int x=x0;x<=x0+Tile;x++)
            {
                int i=z*width+x,j=b.verts.Count;
                float dx=height[z*width+Max(0,x-1)]-height[z*width+Min(width-1,x+1)];
                float dz=height[Max(0,z-1)*width+x]-height[Min(depth-1,z+1)*width+x];
                b.verts.Add(origin+new Vector3(x*Step,height[i],z*Step));
                b.normals.Add(new Vector3(dx,2*Step,dz).normalized);
                colors.Add(new Color32((byte)(255*(1-shade[i])),0,0,0));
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
    }

    // 色の赤は氷の透過光、緑は雪の被り、青は氷塊の個体差。αで地表と氷を区別。
    static Color32 Ice(float light,float cap=0,float tint=.5f) =>
        new((byte)(255*Clamp01(light)),(byte)(255*Clamp01(cap)),(byte)(255*tint),255);

    void Shelves(Track track,LandscapeBatch batch)
    {
        // 始点は開けた平原、低いS字は割れた棚氷、最終区間は風で傾いた流氷群。
        for(int i=0;i<80;i++)
        {
            float a=(i+.5f)/80;
            track.Frame(track.Length*a,out var p,out _,out var r,out _);
            bool shelf=a>.185f && a<.315f || a>.4f && a<.52f;
            bool broken=a>.88f || a<.08f;
            for(int side=-1;side<=1;side+=2)
            {
                if(!shelf && !broken && rng.Next(4)!=0) continue;
                float range=shelf ? Pick(290,446) : broken ? Pick(378,660) : Pick(462,723);
                var middle=p+r*side*range;
                float h=shelf ? Pick(112,315) : broken ? Pick(36,107) : Pick(64,231);
                if(!shelf && !broken) h+=p.y*.21f;
                if((side>0 && a<.08f) || (side<0 && a>.94f)) h*=.36f;
                int n=shelf ? 7 : 5;
                for(int j=0;j<n;j++)
                {
                    var q=middle+new Vector3(Pick(-107,107),0,Pick(-107,107));
                    float radius=Min(Pick(55,131), (track.DistanceToTrackXZ(q)-199)*.76f);
                    if(radius<14) continue;
                    float high=h*Pick(.44f,1.13f)*Clamp01(radius/64);
                    Floe(batch,q,radius,high);
                }
            }
            if(i%8==7) batch.Flush("Blue ice shelf");
        }
    }

    void Floe(LandscapeBatch batch,Vector3 p,float radius,float h)
    {
        p.y=Ground(p);
        Shadow(p,radius,h);
        float yaw=Pick(0,PI),tilt=Pick(-.67f,.67f),tint=Pick(.12f,.96f);
        var lean=new Vector3(radius*Pick(-.26f,.26f),0,radius*Pick(-.26f,.26f));
        const int count=7;
        Vector3 bottom=default,edge=default,lip=default,cap=default;
        var top=p+lean+Vector3.up*(h+radius*.13f);
        float bevel=.62f+.24f*Sin(yaw*3);
        for(int i=0;i<=count;i++)
        {
            float a=yaw+(i%count)*(2*PI/count);
            float size=radius*(.89f+.1f*Sin(3*a+.3f));
            var d=new Vector3(Cos(a)*size,0,Sin(a)*size);
            var b=p+d-Vector3.up*(radius+78);
            var c=p+lean+d*bevel+Vector3.up*Max(5,h+tilt*d.x+.126f*radius*Sin(4*a));
            var e=c-Vector3.up*(.19f*radius+2)+d*.048f;
            var k=c-d*.105f+Vector3.up*(radius*.066f);
            if(i>0)
            {
                batch.Face(bottom,edge,e,b,Ice(.09f,0,tint),Ice(.97f,0,tint));
                batch.Face(edge,lip,c,e,Ice(.94f,0,tint),Ice(1,.52f,tint));
                batch.Face(lip,cap,k,c,Ice(.98f,.93f));
                batch.Triangle(cap,top,k,Ice(1,1));
            }
            bottom=b; edge=e; lip=c; cap=k;
        }
    }

    // 二つの氷橋は飛行範囲の外で雪面までつなぐ。チューブと違い、下は開いたまま。
    void Bridge(Track track,LandscapeBatch batch,float at,int sign)
    {
        track.Frame(at*track.Length,out var p,out _,out var right,out _);
        var forward=Vector3.Cross(right,Vector3.up);
        Vector3 a=default,b=default,c=default,d=default,l=default,m=default;
        const int count=38;
        for(int i=0;i<=count;i++)
        {
            float x=(i-count/2)*19f;
            var mid=p+right*x+forward*(sign*Sin(.011f*x)*26);
            float r=Abs(x)/220;
            float open=161-35*r*r+7*Sin(x*.033f)+sign*x*.027f;
            float drop=SmoothStep(0,1,(Abs(x)-220)/72);
            float low=Lerp(p.y+open,Ground(mid)-150,drop);
            float high=p.y+212+21*Sin(x*.016f+sign)+Pick(-9,9);
            float front=Pick(48,65),back=Pick(28,55);
            var u=mid-forward*front; u.y=low;
            var v=mid+forward*back; v.y=low;
            var w=mid+forward*(back+9); w.y=high-14;
            var y=mid-forward*(front+4); y.y=high-14;
            var t=w+Vector3.up*14-forward*6;
            var q=y+Vector3.up*14+forward*6;
            if(i>0)
            {
                batch.Face(a,u,v,b,Ice(.15f));
                batch.Face(a,d,y,u,Ice(.39f),Ice(1,.18f));
                batch.Face(b,c,w,v,Ice(.33f),Ice(.96f,.17f));
                batch.Face(d,l,q,y,Ice(1,.89f));
                batch.Face(c,m,t,w,Ice(1,.9f));
                batch.Face(l,m,t,q,Ice(1,1));
            }
            if(i==0 || i==count)
            {
                batch.Face(u,v,w,y,Ice(.26f),Ice(.94f));
                batch.Face(y,w,t,q,Ice(1,1));
            }
            a=u; b=v; c=w; d=y; l=q; m=t;
            if(i%3==0) Shadow(mid,85,high-Ground(mid));
        }
        for(int side=-1;side<=1;side+=2)
        for(int i=0;i<12;i++)
        {
            var foot=p+right*side*Pick(305,432)+forward*Pick(-116,114);
            float radius=Min(Pick(67,116),(track.DistanceToTrackXZ(foot)-200)*.76f);
            if(radius>18) Floe(batch,foot,radius,p.y-Ground(foot)+Pick(22,223));
        }
    }
}
