using System.Collections.Generic;
using UnityEngine;
using Surface = SurfaceWake.Surface;

interface IHeightField
{
    float Ground(Vector3 p);
}

public partial class Track
{
    // 地表が平面でないコースでは描画用の床の四角形だけを残す。
    // 撃墜時に一度だけ直下の面を探す。通常飛行の衝突判定やコライダーは増やさない。
    readonly List<(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Surface kind)> floors = new();

    internal void CrashQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Surface kind=Surface.Dust)
        => floors.Add((a,b,c,d,kind));

    internal void CrashDeck(Vector3 center,Quaternion rotation,float width,float depth)
    {
        var r=rotation*Vector3.right*(width*.5f);
        var f=rotation*Vector3.forward*(depth*.5f);
        CrashQuad(center-r-f,center-r+f,center+r+f,center+r-f);
    }

    internal readonly struct CrashFloor
    {
        public readonly Vector3 point,normal;
        public readonly Surface kind;
        readonly IHeightField terrain;
        public CrashFloor(Vector3 p,Vector3 n,Surface type,IHeightField land)
        {
            point=p; normal=n; kind=type; terrain=land;
        }
        public float Gap(Vector3 p) => terrain!=null
            ? (p.y-terrain.Ground(p))*normal.y : Vector3.Dot(p-point,normal);
    }

    internal bool FindCrashFloor(Vector3 origin,float x,out CrashFloor floor)
    {
        floor=default;
        if(CourseId==Dunes && Sand==null) return false;
        float level=SurfaceWake.SurfaceAt(this,origin,x,out var kind);
        Vector3 normal=Vector3.up;
        IHeightField terrain=Sand;
        if(kind==Surface.Snow) terrain=Snow;
        if (terrain!=null && kind is Surface.Sand or Surface.Snow)
            normal=new Vector3(terrain.Ground(origin-Vector3.right)-terrain.Ground(origin+Vector3.right),
                               2,terrain.Ground(origin-Vector3.forward)-terrain.Ground(origin+Vector3.forward)).normalized;

        // 同じ平面位置を橋の上下で飛べる。機体より上の床は無視する。
        void Test(Vector3 a,Vector3 b,Vector3 c,Surface type)
        {
            var ab=b-a; var ac=c-a; var q=origin-a;
            float det=ab.x*ac.z-ab.z*ac.x;
            if(Mathf.Abs(det)<.001f) return;
            float u=(q.x*ac.z-q.z*ac.x)/det;
            if(u<-.0001f || u>1.0001f) return;
            float v=(ab.x*q.z-ab.z*q.x)/det;
            if(v<-.0001f || u+v>1.0001f) return;
            float y=a.y+ab.y*u+ac.y*v;
            if(y>origin.y || y<=level) return;
            level=y;
            normal=Vector3.Cross(ab,ac).normalized;
            if(normal.y<0) normal=-normal;
            kind=type;
        }
        foreach(var quad in floors)
        {
            Test(quad.a,quad.b,quad.c,quad.kind);
            Test(quad.a,quad.c,quad.d,quad.kind);
        }
        if(origin.y-level>91) return false;
        origin.y=level;
        floor=new CrashFloor(origin,normal,kind,terrain);
        return true;
    }
}
