using System.Collections.Generic;
using UnityEngine;

// 地形の頂点をコースの近くでだけ山の断面に合わせる。最寄りの区間は構築時に一度だけ検索。
// 地表の高さは巻き上げにも使うため、描画と同じ三角形で補間する。
sealed class DesertTerrain : IHeightField
{
    const int Tile=40, Step=24;
    readonly int width,depth;
    readonly float[] heights;
    float[] shadow;
    readonly Vector3 origin,right,forward;
    internal readonly Vector3 lake;
    const float Water=-.55f;

    public DesertTerrain(Track track)
    {
        track.Frame(track.Length*Track.OasisAt,out var p,out _,out right,out _);
        forward=Vector3.Cross(right,Vector3.up);
        lake=p-right*42;
        lake.y=Water;
        Bounds bounds=track.GetBounds();
        origin=bounds.min-new Vector3(2250,0,2250);
        origin.y=0;
        int Size(float span)=>Tile*Mathf.CeilToInt((span+4500)/(Tile*Step))+1;
        width=Size(bounds.size.x); depth=Size(bounds.size.z);
        heights=new float[width*depth];
        shadow=new float[heights.Length];
        var proximity=new float[heights.Length];
        for(int i=0;i<proximity.Length;i++) proximity[i]=580*580;
        int n=Mathf.CeilToInt(track.Length/38);
        var a=track.Point(0,0,0)-origin;
        for(int i=0;i<n;i++)
        {
            var b=track.Point((i+1)*track.Length/n,0,0)-origin;
            float dx=b.x-a.x,dz=b.z-a.z,inv=1/(dx*dx+dz*dz);
            int cx=Mathf.RoundToInt(a.x/Step),cz=Mathf.RoundToInt(a.z/Step);
            for(int z=cz-27;z<=cz+27;z++)
            for(int x=cx-27;x<=cx+27;x++)
            {
                int j=z*width+x;
                float u=x*Step-a.x,v=z*Step-a.z;
                float k=Mathf.Clamp01((dx*u+dz*v)*inv);
                u-=dx*k; v-=dz*k;
                float sq=u*u+v*v;
                if(sq>=proximity[j]) continue;
                proximity[j]=sq;
                heights[j]=(i+k)/n;
            }
            a=b;
        }
        for(int z=0;z<depth;z++)
        for(int x=0;x<width;x++)
        {
            int j=z*width+x;
            Vector3 w=origin+new Vector3(x*Step,0,z*Step);
            float dist=Mathf.Sqrt(proximity[j]),s=heights[j];
            float ridge=Track.SandLevel(s);
            float valley=Mathf.SmoothStep(0,1,(dist-122)/451);
            float relief=Mathf.SmoothStep(0,1,(dist-100)/144);
            // 上空を飛ぶ区間はコースの真下まで砂丘を連ねる。
            relief=Mathf.Max(relief,Mathf.SmoothStep(0,1,Mathf.Min(s-.604f,.778f-s)/.047f));
            float angle=w.z*.017f+w.x*.0081f+1.28f*Mathf.Sin(w.x*.01f-w.z*.006f);
            float crest=1-Mathf.Abs(Mathf.Sin(angle))+.17f*Mathf.Sin(angle*2);
            float waves=crest*(35+13*Mathf.Cos(w.x*.005f+w.z*.019f))+
                17*Mathf.Sin(.016f*w.x+.011f*w.z)+11*Mathf.Sin(w.z*.026f-w.x*.02f);
            float floor=ridge*(1-valley)+relief*waves+1.15f*Mathf.Sin(angle*2.7f);
            // オアシスの岸だけを浅く切り下げて、水面を地形から出す。
            float pool=PoolRadius(w);
            if(pool<1.5f) floor=Mathf.Lerp(-8,Mathf.Max(floor,3),Mathf.SmoothStep(0,1,(pool-.73f)/.45f));
            heights[j]=floor;
        }
    }

    float PoolRadius(Vector3 w)
    {
        var offset=w-lake;
        float a=Vector3.Dot(offset,right)/156,b=Vector3.Dot(offset,forward)/234;
        a+=.14f*Mathf.Sin(4*b);
        return Mathf.Sqrt(a*a+b*b)+.044f*Mathf.Sin(6*a+3*b);
    }

    public float Level(Vector3 w,out bool wet)
    {
        float x=Mathf.Clamp((w.x-origin.x)/Step,0,width-2);
        float z=Mathf.Clamp((w.z-origin.z)/Step,0,depth-2);
        int i=(int)z*width+(int)x;
        x-=(int)x; z-=(int)z;
        float h=x+z<=1 ? heights[i]*(1-x-z)+x*heights[i+1]+z*heights[i+width] :
            heights[i+width+1]*(x+z-1)+(1-x)*heights[i+width]+(1-z)*heights[i+1];
        wet=h<Water && (w-lake).sqrMagnitude<380*380 && PoolRadius(w)<1.25f;
        return wet ? Water : h;
    }

    public float Ground(Vector3 w) => Level(w,out _);

    public void Shade(Vector3 center,float radius,float height)
    {
        var c=center-origin;
        float r=radius*1.53f+10;
        int span=Mathf.CeilToInt(r/Step)+1;
        // 日光と反対に伸びる足元の陰を地形の頂点色に焼く。
        for(int i=0;i<=3;i++)
        {
            float reach=i*height*.19f;
            float cx=(c.x+reach)/Step,cz=(c.z-reach)/Step;
            for(int z=(int)cz-span;z<=(int)cz+span;z++)
            for(int x=(int)cx-span;x<=(int)cx+span;x++)
            {
                if(x<0 || x>=width || z<0 || z>=depth) continue;
                float q=((x-cx)*(x-cx)+(z-cz)*(z-cz))*(Step*Step)/(r*r);
                int j=z*width+x;
                shadow[j]=Mathf.Max(shadow[j],(.98f-i*.185f)*Mathf.Clamp01(1-q));
            }
        }
    }

    public void Draw(Material mat,Transform parent,Track track)
    {
        var mesh=new MeshBuilder();
        var colors=new List<Color32>();
        // 烏帽子岩や岩門の足元を暗くし、地形と一体に見せる。
        foreach(var h in track.Hazards)
        {
            track.Frame(h.s,out var p,out var f,out var r,out _);
            p-=origin;
            for(int z=(int)(p.z/Step)-12;z<=(int)(p.z/Step)+12;z++)
            for(int x=(int)(p.x/Step)-12;x<=(int)(p.x/Step)+12;x++)
            {
                var v=new Vector3(x*Step,0,z*Step)-p; v.y=0;
                float side=Mathf.Abs(Vector3.Dot(v,r))/191;
                float along=Mathf.Abs(Vector3.Dot(v,f)-7)/76;
                shadow[z*width+x]=.74f*Mathf.Clamp01(1-side*side)*Mathf.Clamp01(1-along*along);
            }
        }
        for(int z0=0;z0<depth-1;z0+=Tile)
        for(int x0=0;x0<width-1;x0+=Tile)
        {
            for(int z=z0;z<=z0+Tile;z++)
            for(int x=x0;x<=x0+Tile;x++)
            {
                int i=z*width+x;
                float dx=heights[z*width+Mathf.Max(0,x-1)]-heights[z*width+Mathf.Min(width-1,x+1)];
                float dz=heights[Mathf.Max(z-1,0)*width+x]-heights[Mathf.Min(z+1,depth-1)*width+x];
                int j=mesh.verts.Count;
                var point=origin+new Vector3(x*Step,heights[i],z*Step);
                mesh.verts.Add(point);
                mesh.normals.Add(new Vector3(dx,2*Step,dz).normalized);
                float bank=1-Mathf.Clamp01(Mathf.Abs(PoolRadius(point)-1)*4);
                colors.Add(new Color32((byte)(255*(1-shadow[i])),(byte)(255*bank),255,0));
                if(x==x0+Tile || z==z0+Tile) continue;
                int b=j+Tile+1;
                mesh.tris.Add(j); mesh.tris.Add(b); mesh.tris.Add(j+1);
                mesh.tris.Add(b); mesh.tris.Add(b+1); mesh.tris.Add(j+1);
            }
            var land=RaceArt.Own(mesh.ToMesh("Windward dunes"));
            land.SetColors(colors);
            AeroMesh.Put(parent,land,mat);
            land.UploadMeshData(true);
            mesh.verts.Clear(); mesh.tris.Clear(); mesh.normals.Clear(); colors.Clear();
        }
        shadow=null;
    }

    public void Oasis(Material mat,Transform parent,Track track)
    {
        var b=new LandscapeBatch(mat,parent);
        var grove=new Grove(parent,Track.Coral);
        var blue=new Color32(255,255,255,200);
        Vector3 Shore(float angle,float radius) =>
            lake+right*(182*radius*Mathf.Cos(angle))+forward*(261*radius*Mathf.Sin(angle));
        for(int i=0;i<56;i++)
        {
            float a=i*(Mathf.PI*2/56);
            b.Triangle(lake,Shore(a,1),Shore(a+Mathf.PI*2/56,1),blue);
            if(i%13>=8) continue;
            var p=Shore(a,.95f+.065f*Mathf.Sin(i*16f));
            if(track.DistanceToTrackXZ(p)<122) continue;
            p.y=Level(p,out bool wet);
            if(!wet) grove.Plant(p-Vector3.up*1.3f,22+i*29%21);
        }
        grove.Flush();
        b.Flush("Oasis");
    }
}
