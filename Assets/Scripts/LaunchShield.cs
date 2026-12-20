using System.Collections.Generic;
using UnityEngine;

public sealed class LaunchShield
{
    readonly MeshRenderer shell;
    readonly Material material;
    static readonly int Life = Shader.PropertyToID("_Life");
    static readonly int Strike = Shader.PropertyToID("_Strike");
    const float DischargeTime=.32f;
    float struckAt=-1;
    Vector3 source;

    // 正二十面体を分割し、隣り合う面の中心をつなぐ。元の頂点12か所だけが五角形。
    // 継ぎ目のない球を全機で共用。UV.x はタイル中心が1、共有する辺が0。
    static Mesh BuildGeometry()
    {
        var points=new List<Vector3>(1922) { Vector3.up, Vector3.down };
        var faces=new List<(int,int,int)>();
        for(int k=0;k<10;k++)
        {
            float angle=k*Mathf.PI/5;
            points.Add(new Vector3(2*Mathf.Cos(angle), k%2==0 ? 1 : -1, 2*Mathf.Sin(angle)).normalized);
        }
        for(int k=0;k<10;k++)
        {
            int a=2+k,b=2+(k+1)%10,c=2+(k+2)%10;
            faces.Add((a,b,c));
            faces.Add((k%2,a,c));
        }

        var edges=new Dictionary<(int,int),int>();
        int Mid(int a,int b)
        {
            var key=a<b?(a,b):(b,a);
            if(edges.TryGetValue(key,out int mid)) return mid;
            edges.Add(key,points.Count);
            points.Add((points[a]+points[b]).normalized);
            return points.Count-1;
        }
        for(int level=0;level<3;level++)
        {
            edges.Clear();
            var next=new List<(int,int,int)>(4*faces.Count);
            foreach(var (a,b,c) in faces)
            {
                int ab=Mid(a,b),bc=Mid(b,c),ca=Mid(c,a);
                next.Add((a,ab,ca)); next.Add((b,bc,ab));
                next.Add((c,ca,bc)); next.Add((ab,bc,ca));
            }
            faces=next;
        }

        var uv=new List<Vector2>(points.Capacity);
        for(int k=0;k<points.Count;k++) uv.Add(new Vector2(1,Mathf.Repeat(k*.618034f,1)));
        var triangles=new List<int>(faces.Count*9);
        edges.Clear();
        void Join(int a,int b,int corner)
        {
            var key=a<b?(a,b):(b,a);
            if(!edges.TryGetValue(key,out int other)) { edges.Add(key,corner); return; }
            if(Vector3.Dot(points[a],Vector3.Cross(points[corner],points[other]))<0)
                (corner,other)=(other,corner);
            triangles.Add(a); triangles.Add(corner); triangles.Add(other);
            triangles.Add(b); triangles.Add(other); triangles.Add(corner);
        }
        foreach(var (a,b,c) in faces)
        {
            int v=points.Count;
            points.Add((points[a]+points[b]+points[c]).normalized);
            uv.Add(Vector2.zero);
            Join(a,b,v); Join(b,c,v); Join(c,a,v);
        }
        var mesh=new Mesh {name="Hex shield"};
        mesh.SetVertices(points);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(triangles,0);
        return RaceArt.Own(mesh);
    }

    public LaunchShield(Transform ship)
    {
        if (!RaceArt.Shield) RaceArt.Shield = BuildGeometry();
        material = RaceArt.Own(new Material(Resources.Load<Shader>("LaunchShield")));
        shell = AeroMesh.Put(ship, RaceArt.Shield, material);
        shell.transform.localScale = Vector3.one*4.22f;
        shell.transform.localPosition = new Vector3(0,.50f,.22f);
        shell.enabled = false;
    }

    public void Contact(Vector3 approach)
    {
        // 散弾の同時着弾や連続照射で点滅を毎フレームやり直さない。
        if(Time.time-struckAt<.48f) return;
        source=shell.transform.InverseTransformDirection(-approach).normalized;
        if(source.sqrMagnitude<.5f) source=Vector3.back;
        struckAt=Time.time;
    }

    public void Draw(float remaining, bool guard)
    {
        if (remaining <= 0 && !guard)
        {
            if (shell.enabled) shell.enabled = false;
            struckAt=-1;
            return;
        }
        shell.enabled = true;
        float age=Mathf.Clamp01((Time.time-struckAt)/DischargeTime);
        material.SetFloat(Life, guard ? -1 : remaining);
        material.SetVector(Strike,new Vector4(source.x,source.y,source.z,age));
    }

    public void DrawArcs(ShotTrails trails,bool player)
    {
        float age=(Time.time-struckAt)/DischargeTime;
        if(shell.enabled && age>=0 && age<1)
            trails.Discharge(shell.transform,source,age,player);
    }
}
