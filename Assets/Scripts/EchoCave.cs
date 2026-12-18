using UnityEngine;
using static AeroMesh;

// 飛行断面の外に洞壁を張り、天井から伸びる鍾乳石、床から育つ石筍、石柱を重ねる。
static class EchoCave
{
    const int Sides=36;
    static readonly Color32 Calcite=new(235,208,173,0);
    static readonly Color32 Limestone=new(166,164,187,0);
    static readonly Color32 Lake=new(0,0,0,65);
    static readonly Color32 Glow=new(80,244,232,155);

    public static void Build(Track track,Transform parent)
    {
        var surface=OwnMaterial(track);
        var random=new System.Random(1204);
        float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());
        var previous=new Vector3[Sides];
        var ring=new Vector3[Sides];
        int steps=Mathf.CeilToInt(track.Length/17);
        var mesh=new AeroMesh();
        for(int i=0;i<=steps;i++)
        {
            float s=i*track.Length/steps;
            track.Frame(s,out var p,out var f,out var r,out var up);
            var bd=track.Bounds2D(s);
            float v=i==steps ? 0:s;
            float chamber=55+35*Mathf.Sin(v*.008f)+17*Mathf.Sin(v*.029f);
            float w=bd.x+40+chamber*.21f,h=bd.y+49+chamber;
            for(int j=0;j<Sides;j++)
            {
                float a=j*Mathf.PI*2/Sides;
                float scale=1+.053f*Mathf.Sin(7*a+.023f*v)+.037f*Mathf.Cos(11*a-.07f*v)
                    +.056f*Mathf.PerlinNoise(Mathf.Cos(a)*5+4,v*.041f);
                var dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                dir*=scale/Track.BoundsRatio(dir,Vector2.one,3.5f);
                ring[j]=p+r*(w*dir.x)+up*(h*dir.y);
            }
            if(i==0){(ring,previous)=(previous,ring);continue;}
            mesh.rotation=Quaternion.identity;
            mesh.origin=Vector3.zero;
            for(int j=0;j<Sides;j++)
            {
                int k=(j+1)%Sides;
                mesh.Face(Limestone,previous[j],ring[j],ring[k],previous[k]);
                if (j>=Sides/2) track.CrashQuad(previous[j],ring[j],ring[k],previous[k]);
            }
            (ring,previous)=(previous,ring);
            // 最低部の大空洞だけに水平な湖を張る。水面を上り坂に沿わせない。
            if(p.y<185)
            {
                Vector3 left=track.Point(s-track.Length/steps,-194,0),right=track.Point(s-track.Length/steps,194,0);
                Vector3 l=p-r*194,rr=p+r*194;
                left.y=right.y=l.y=rr.y=-38;
                mesh.Face(Lake,left,l,rr,right);
            }

            if(!track.InTube(s,-50))
            {
                int sign=i%2==0?1:-1;
                // 束ごとに異なる長さの先端が自由飛行の上下限を示す。
                float x=Range(-.91f,.91f)*bd.x;
                float limit=bd.y+Range(22,58);
                for(int k=0;k<3;k++)
                {
                    float rad=Range(5,14)*(k==0?1.35f:.71f);
                    float tip=limit+(k==0?0:Range(22,62));
                    var basePoint=p+r*(x+rad*(k==0?0:k==1?-1.16f:1.43f))+f*Range(-6,6);
                    float root=h+24;
                    if(root-tip>21)
                        Spire(mesh,basePoint+up*(sign*tip),up*sign,f,root-tip,rad,Range(-5,5),Calcite);
                }
                if(i%3==0)
                {
                    float side=i%4<2?-1:1;
                    float reach=bd.x+Range(32,42);
                    var axis=p+r*(side*reach);
                    float size=Range(12,21);
                    Spire(mesh,axis-up*26,up,f,h+58,size,-2,Limestone);
                    Spire(mesh,axis+up*22,-up,f,h+60,size*.93f,3,Calcite);
                    for(int k=0;k<5;k++)
                    {
                        mesh.origin=axis-r*(side*(size+1))+up*Range(-63,42)+f*Range(-9,9);
                        mesh.rotation=Quaternion.LookRotation(up-r*(side*.37f)+f*Range(-.4f,.4f),f);
                        float radius=Range(1.2f,3.2f),len=Range(6,18);
                        mesh.Loft(Glow,5,R(-3,radius*.48f),R(len*.6f,radius),R(len,.1f));
                    }
                }
            }
            if(i%23!=0 && i!=steps) continue;
            Put(parent,mesh.Bake("Calcite gallery"),surface);
            mesh=new AeroMesh();
        }
    }

    static void Spire(AeroMesh m,Vector3 tip,Vector3 axis,Vector3 f,float length,float r,float lean,Color32 c)
    {
        m.origin=tip;
        m.rotation=Quaternion.LookRotation(axis,f);
        m.Loft(c,8,R(0,.24f),R(5,r*.22f),S(length*.24f,r*.55f,r*.51f,lean*.27f),
            S(length*.31f,r*.59f,r*.72f,lean*.28f),S(length*.6f,r*.75f,r*.84f,lean*.62f),
            S(length*.92f,r*1.48f,r*1.25f,lean),S(length,r*1.65f,r*1.53f,lean));
    }

    public static Material OwnMaterial(Track track)
    {
        var material=RaceArt.Own(new Material(Resources.Load<Shader>("DeepScenery")));
        material.SetFloat("_Route",track.CourseId);
        material.SetTexture("_Stone",Resources.Load<Texture2D>("JadeGneiss"));
        return material;
    }
}
