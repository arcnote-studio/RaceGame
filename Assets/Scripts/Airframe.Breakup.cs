using UnityEngine;

// 組み立てた機体の面をそのまま使い、塗装を引き継いで回転中心ごとに飛ばす。
public sealed partial class Airframe
{
    struct Piece
    {
        public MeshRenderer renderer;
        public Vector3 pivot,extents,position,velocity,axis;
        public Quaternion rotation;
        public float spin,life;
        public bool bounced;
    }

    Piece[] pieces;
    Vector3[] skin;
    Mesh source;
    float scatteredAt=-10;

    // 回転で翼や機首が先に当たる。接地間際だけ外装頂点を投影する。
    internal Vector3 Lowest(Quaternion pose,Vector3 normal)
    {
        if(source!=hullFilter.sharedMesh)
        {
            source=hullFilter.sharedMesh;
            skin=source.vertices;
        }
        var direction=Quaternion.Inverse(pose)*normal;
        float min=float.PositiveInfinity;
        Vector3 bottom=default;
        foreach(var point in skin)
        {
            float h=Vector3.Dot(point,direction);
            if(h<min) { min=h; bottom=point; }
        }
        return pose*bottom;
    }

    static int Section(Vector3 p)
    {
        int side=p.x<0?0:1;
        float x=Mathf.Abs(p.x);
        if(x>1.98f) return side;                       // 翼端
        if(p.z<-1.52f) return x<.56f?2:3+side;        // ノズル
        if(p.z>1.25f) return 5;                       // 機首
        if(x>1.02f) return 6+side;                    // 翼根・サイドポッド
        if(p.y>.42f) return 8;                        // キャノピー・背面
        return 9+side;
    }

    void BuildPieces(Transform parent)
    {
        var groups=new AeroMesh[11];
        var indices=source.triangles;
        var colors=source.colors32;
        // AeroMesh.Join は四角形1枚を a,b,c,c,d,a の順に格納する。
        for(int j=0;j<indices.Length;j+=6)
        {
            int i=indices[j];
            var a=skin[i]; var b=skin[indices[j+1]];
            var c=skin[indices[j+2]]; var d=skin[indices[j+4]];
            int slot=Section((a+b+c+d)*.25f);
            (groups[slot]??=new AeroMesh()).Face(colors[i],a,b,c,d);
        }
        pieces=new Piece[groups.Length];
        for(int i=0;i<groups.Length;i++)
        {
            if(groups[i]==null) continue;
            var mesh=groups[i].Bake(source.name+" fragment "+i);
            pieces[i].pivot=mesh.bounds.center;
            pieces[i].extents=mesh.bounds.extents;
            pieces[i].renderer=AeroMesh.Put(parent,mesh,RaceArt.Shell);
        }
    }

    internal void BreakApart(Transform parent,Vector3 center,Quaternion pose,Track.CrashFloor floor,float age)
    {
        if(pieces==null) BuildPieces(parent);
        hull.enabled=false;
        scatteredAt=age;
        var colors=new MaterialPropertyBlock();
        hull.GetPropertyBlock(colors);
        Vector3 up=floor.normal;
        for(int i=0;i<pieces.Length;i++)
        {
            ref var part=ref pieces[i];
            if(part.renderer==null) continue;
            part.renderer.SetPropertyBlock(colors);
            part.renderer.enabled=true;
            var offset=pose*part.pivot;
            part.rotation=pose;
            part.position=center+offset;
            float a=i*2.39996f;
            var spread=Vector3.ProjectOnPlane(offset+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.78f,up).normalized;
            part.velocity=spread*(6+i*7%9)+up*(7+i*3%8);
            part.axis=Vector3.Cross(up,spread)+up*.45f;
            part.spin=(i%2==0?1:-1)*(284+i*111%484);
            part.life=1.15f+i*17%9*.071f;
            part.bounced=false;
        }
        MovePieces(floor,age,0);
    }

    internal void MovePieces(Track.CrashFloor floor,float age,float dt)
    {
        if(pieces==null) return;
        float t=age-scatteredAt;
        bool wet=floor.kind is SurfaceWake.Surface.Water or SurfaceWake.Surface.Lava;
        for(int i=0;i<pieces.Length;i++)
        {
            ref var part=ref pieces[i];
            if(part.renderer==null || !part.renderer.enabled) continue;
            if(t>=part.life) { part.renderer.enabled=false; continue; }
            part.rotation=Quaternion.AngleAxis(part.spin*dt,part.axis)*part.rotation;
            float scale=Mathf.SmoothStep(0,1,(part.life-t)/.42f);
            part.velocity-=Vector3.up*(32*dt);
            part.position+=part.velocity*dt;
            float gap=floor.Gap(part.position);
            // 翼端までの長さは回転角で変わる。跳ね返る高さを破片ごとに合わせる。
            var n=Quaternion.Inverse(part.rotation)*floor.normal;
            float extent=Vector3.Dot(part.extents,new Vector3(Mathf.Abs(n.x),Mathf.Abs(n.y),Mathf.Abs(n.z)));
            float bottom=extent*scale*Mathf.Clamp01(t*10);
            if(gap<bottom)
            {
                float vn=Vector3.Dot(part.velocity,floor.normal);
                if(wet && vn<0) { part.renderer.enabled=false; continue; }
                part.position+=floor.normal*(bottom-gap);
                if(vn<0)
                {
                    part.velocity=Vector3.ProjectOnPlane(part.velocity,floor.normal)*.74f
                        -floor.normal*(vn*(part.bounced?0:.36f));
                    part.spin*=.53f;
                    part.bounced=true;
                }
            }
            var tr=part.renderer.transform;
            tr.localScale=Vector3.one*scale;
            tr.SetPositionAndRotation(part.position-part.rotation*(part.pivot*scale),part.rotation);
        }
    }
}
