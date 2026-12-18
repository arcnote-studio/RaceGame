using UnityEngine;
using static AeroMesh;

// 外殻は描画専用。Track の磁気チューブのリストには加えない。
static class AbyssGallery
{
    const int Divisions=40;
    static readonly Color32 Alloy=new(39,68,92,180);
    static readonly Color32 Trim=new(189,226,219,180);
    static readonly Color32 Mint=new(56,255,195,255);

    public static void Build(Track track,Transform parent)
    {
        var glass=RaceArt.Own(new Material(Resources.Load<Shader>("OceanGlass")));
        int bays=Mathf.CeilToInt(track.Length/154);
        const int steps=14;
        var panels=new MeshBuilder();
        var beams=new AeroMesh();
        var last=new Vector3[Divisions];
        for(int bay=0;bay<bays;bay++)
        {
            for(int i=0;i<=steps;i++)
            {
                float t=(bay+i/(float)steps)/bays;
                float s=t*track.Length;
                track.Frame(s,out var p,out var f,out var r,out var up);
                var bd=track.Bounds2D(s);
                float w=bd.x+17, h=bd.y+17;
                if(i==0)
                {
                    beams.origin=p;beams.rotation=Quaternion.LookRotation(f,up);
                    Rib(beams,w,h,bay%4==0);
                    beams.origin=Vector3.zero;beams.rotation=Quaternion.identity;
                }
                for(int j=0;j<=Divisions;j++)
                {
                    float a=j*Mathf.PI*2/Divisions;
                    float x=Mathf.Cos(a),y=Mathf.Sin(a);
                    var q=p+r*(x*w)+up*(y*h);
                    var normal=(r*(x/w)+up*(y/h)).normalized;
                    panels.verts.Add(q);
                    panels.normals.Add(-normal);
                    panels.uvs.Add(new Vector2(j/(float)Divisions,i/(float)steps));
                    if(i>0 && j>0)
                    {
                        int v=panels.verts.Count-1,b=v-Divisions-1;
                        panels.tris.Add(b-1);panels.tris.Add(v-1);panels.tris.Add(v);
                        panels.tris.Add(b-1);panels.tris.Add(v);panels.tris.Add(b);
                        if(j>Divisions/2)
                            track.CrashQuad(panels.verts[b-1],panels.verts[v-1],panels.verts[v],panels.verts[b]);
                    }
                    // 斜め上下に4本の縦桁。継ぎ目と航路の照明を区別する。
                    if(j%10!=5) continue;
                    var cross=(up*(y>0?1:-1)-r*(x>0?1:-1)).normalized;
                    q-=normal*1.8f;
                    if(i>0)
                    {
                        var prev=last[j];
                        beams.Face(Alloy,prev-cross*2,q-cross*2,q+cross*2,prev+cross*2);
                        if(i%steps!=1)
                        {
                            var v=prev-normal*.22f;
                            var next=q-normal*.22f;
                            beams.Face(Mint,v-cross*.37f,next-cross*.37f,next+cross*.37f,v+cross*.37f);
                        }
                    }
                    last[j]=q;
                }
            }
            if(bay%4!=3 && bay+1<bays)continue;
            Put(parent,RaceArt.Own(panels.ToMesh("Glass canopy")),glass);
            beams.Attach("Pressure frames",parent);
            panels=new MeshBuilder();beams=new AeroMesh();
        }
        Reef.Build(track,parent);
    }

    static void Rib(AeroMesh m,float w,float h,bool station)
    {
        float thick=station?5:2;
        m.Loft(Alloy,Divisions,S(-thick,w+2,h+2),S(-thick,w-4,h-4),
            S(thick,w-4,h-4),S(thick,w+2,h+2),S(-thick,w+2,h+2));
        m.Loft(Trim,Divisions,S(-thick-.25f,w+1,h+1),S(-thick-.25f,w-1,h-1));
        for(int i=0;i<8;i++)
        {
            float a=i*45;
            m.Arc(Trim,2,a-4,a+4,S(-thick-3,w,h),S(-thick-3,w-6,h-6),
                S(thick+3,w-6,h-6),S(thick+3,w,h));
            m.Arc(station?White:Mint,2,a-3,a+3,S(-thick-3.3f,w-3,h-3),S(-thick-3.3f,w-5,h-5));
        }
    }
}
