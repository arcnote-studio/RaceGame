using System.Collections.Generic;
using UnityEngine;

// 近くの地形・建物を区画ごとに結合。色のαは Landscape.shader の材質番号。
sealed class LandscapeBatch : MeshBuilder
{
    public const float Sea = -85f;
    public const byte Metal = 0, Windows = 50, Sign = 100, Rock = 150, Water = 200, Foliage = 250;
    readonly List<Color32> colors = new List<Color32>();
    readonly Material material;
    readonly Transform parent;

    public LandscapeBatch(Material material,Transform parent)
    {
        this.parent=parent;
        this.material=material;
    }

    public LandscapeBatch(Track track,Transform parent)
    {
        this.parent=parent;
        material=RaceArt.CourseMaterial("Landscape");
        material.SetFloat("_Route",track.CourseId);
        if(track.CourseId==Track.JadeRiftId || track.CourseId==Track.TidalId ||
           track.CourseId==Track.Split || track.CourseId==Track.Driver)
            material.SetTexture("_Gneiss",Resources.Load<Texture2D>("JadeGneiss"));
        // ほぼ全周が宇宙空間の筒。開口部から海面は見せない。
        if(track.CourseId==Track.Infinity) return;
        if(track.CourseId==Track.JadeRiftId)
        {
            Lagoon(Sea);
            return;
        }
        Bounds bounds=track.GetBounds();
        Vector3 c=bounds.center;
        float w=bounds.extents.x+2400, d=bounds.extents.z+2400;
        c.y=Sea;
        Face(c+new Vector3(-w,0,-d),c+new Vector3(-w,0,d),c+new Vector3(w,0,d),c+new Vector3(w,0,-d),
            new Color32(255,255,255,Water));
        Flush("Water");
    }

    // CORAL REEFとJADE RIFTではカメラ周辺を8m間隔で分割。最外周は水平線まで伸ばす。
    public void Lagoon(float height)
    {
        const int extent=41, stride=extent*2+1;
        static float Offset(int n) => Mathf.Abs(n)==extent ? n*200 : n*8;
        for (int z=-extent;z<=extent;z++)
        for (int x=-extent;x<=extent;x++)
        {
            int i=verts.Count;
            verts.Add(new Vector3(Offset(x),height,Offset(z)));
            normals.Add(Vector3.up);
            colors.Add(new Color32(255,255,255,Water));
            uvs.Add(Vector2.zero);
            if (x==-extent || z==-extent) continue;
            tris.Add(i-stride-1); tris.Add(i-1); tris.Add(i);
            tris.Add(i-stride-1); tris.Add(i); tris.Add(i-stride);
        }
        Flush("Lagoon");
    }

    public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
    {
        AddQuad(a,b,c,d,Vector3.Cross(b-a,d-a).normalized);
        for (int i=0;i<4;i++) colors.Add(color);
        if (color.a!=Windows) return;
        // 単位はm。異なる幅の壁でも窓の間隔を保つ。
        int v=uvs.Count-4;
        float w=Vector3.Distance(a,d), h=Vector3.Distance(a,b);
        uvs[v+1]=new Vector2(0,h);
        uvs[v+2]=new Vector2(w,h);
        uvs[v+3]=new Vector2(w,0);
    }

    // 道なりの帯では、手前と奥で色を分けて橋の下の明暗をつなぐ。
    public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 near,Color32 far)
    {
        Face(a,b,c,d,near);
        colors[colors.Count-3]=colors[colors.Count-2]=far;
    }

    public void Triangle(Vector3 a,Vector3 b,Vector3 c,Color32 color)
    {
        int v=verts.Count;
        Vector3 n=Vector3.Cross(b-a,c-a).normalized;
        verts.Add(a); verts.Add(b); verts.Add(c);
        for (int i=0;i<3;i++)
        {
            normals.Add(n); colors.Add(color); uvs.Add(Vector2.zero); tris.Add(v+i);
        }
    }

    public void Box(Vector3 center,Quaternion rotation,Vector3 size,Color32 color)
    {
        AddBox(center,rotation,size);
        while(colors.Count<verts.Count) colors.Add(color);
    }

    public void Flush(string name)
    {
        if(verts.Count==0) return;
        Mesh mesh=RaceArt.Own(ToMesh(name));
        mesh.SetColors(colors);
        AeroMesh.Put(parent,mesh,material);
        mesh.UploadMeshData(true);
        verts.Clear(); tris.Clear(); uvs.Clear(); normals.Clear(); colors.Clear();
    }
}
