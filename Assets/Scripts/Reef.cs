using UnityEngine;
using static AeroMesh;

// 海底の岩棚、サンゴ、魚群、頭上を滑空するエイ。動きは頂点シェーダーでまとめて処理する。
static class Reef
{
    const float Floor=-142;
    static readonly Color32 Basalt=new(93,132,158,0);
    static readonly Color32 Sand=new(214,237,193,65);
    static readonly Color32 Fan=new(247,89,67,111);
    static readonly Color32 Blade=new(27,181,122,111);
    static readonly Color32 Body=new(21,65,93,196);
    static readonly Quaternion Vertical=Quaternion.Euler(-90,0,0);

    public static void Build(Track track,Transform parent)
    {
        var mat=EchoCave.OwnMaterial(track);
        var random=new System.Random(2411);
        float Range(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());
        var m=new AeroMesh();
        var area=track.GetBounds();
        float x0=area.min.x-2400,x1=area.max.x+2400,z0=area.min.z-2400,z1=area.max.z+2400;
        m.Face(Sand,new(x0,Floor,z0),new(x0,Floor,z1),new(x1,Floor,z1),new(x1,Floor,z0));
        Put(parent,m.Bake("Lagoon sand"),mat);

        for(int i=0;i<57;i++)
        {
            float s=(i+.51f)*track.Length/57;
            m=new AeroMesh();
            for(int side=-1;side<=1;side+=2)
            {
                var p=track.Point(s,side*Range(282,395),0);
                float space=track.DistanceToTrackXZ(p);
                if(space<261) continue;
                var height=Range(90,365);
                if(i%7==3)height+=169;
                p.y=Floor;
                m.origin=p;m.rotation=Vertical;
                float r=Mathf.Min(space-204,Range(62,110));
                m.Loft(Basalt,13,R(-6,r),R(28,r*.89f),S(height*.58f,r*.77f,r*.56f,5),
                    S(height*.62f,r*.78f,r*.57f,4),S(height*.93f,r*.49f,r*.4f,-7),S(height,r*.46f,r*.38f,-8),R(height+3,0));
                for(int k=0;k<8;k++)
                {
                    float a=k*2.4f;
                    Vector3 root=p+height*Vector3.up+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*r*Range(.07f,.35f);
                    int size=(int)Range(13,44);
                    m.origin=root;
                    m.rotation=Quaternion.Euler(-90,Range(0,360),0);
                    for(int j=-2;j<=2;j++)
                    {
                        float len=size*Range(.5f,1.29f);
                        float spread=j*size*.26f;
                        bool kelp=k%3==0;
                        var color=kelp ? Blade:Fan;
                        m.Loft(color,5,R(-8,2.8f),S(len*.48f,2.2f,1.8f,1,spread*.44f),
                            S(len*.84f,kelp?4:1.5f,1,0,spread),S(len,.33f,.33f,-1,spread-1));
                        if(!kelp) m.Loft(color,5,S(len*.6f,1.6f,1,0,spread*.58f),S(len*.87f,.62f,1,2,spread-6));
                    }
                }
            }
            if(!m.Empty)Put(parent,m.Bake("Reef outcrop"),mat);
        }

        for(int i=0;i<42;i++)
        {
            float s=(i+.95f)*track.Length/42;
            if(track.InTube(s,25)) continue;
            track.Frame(s,out var center,out var f,out var right,out var up);
            int side=i%2==0?1:-1;
            m=new AeroMesh();
            // エイは曲がり角の手前、ガラス天井より上に通す。
            if(i%3==0)
            {
                m.origin=center+up*198+right*(side*37);
                m.rotation=Quaternion.LookRotation((f*.34f-right*side).normalized,up);
                Manta(m);
            }
            float level=Range(-50,122);
            for(int k=0;k<28;k++)
            {
                float d=Range(-88,88);
                m.origin=center+right*(side*Range(206,258))+up*(level+Range(-24,23)+d*.21f)+f*d;
                m.rotation=Quaternion.LookRotation((f*side+right*.39f+up*.16f).normalized,up);
                float size=Range(.62f,1.87f);
                Color32 color=k%5==0 ? new(255,188,59,254):new(89,196,221,254);
                m.Loft(color,5,S(-4*size,.3f,.37f),S(1*size,1*size,1.84f*size),S(4*size,.1f,.26f));
                m.Face(color,new(0,0,-3*size),new(0,2*size,-6*size),new(0,0,-5*size),new(0,-2*size,-6*size));
            }
            var mesh=m.Bake("Pelagic life");
            var bounds=mesh.bounds;bounds.Expand(86);mesh.bounds=bounds;
            Put(parent,mesh,mat);
        }
    }

    static void Manta(AeroMesh m)
    {
        m.Loft(Body,16,S(-47,2,2),S(-18,14,5),S(19,23,9),S(38,17,5),S(43,11,1),R(44,0));
        m.Loft(Body,6,S(-127,.23f,.23f,-10),S(-85,1,1,-4),R(-33,2.6f));
        for(int side=-1;side<=1;side+=2)
        {
            m.Loft(Body,8,S(25,6,3,1,17*side),S(43,4,4,1,14*side),S(54,2,2,-4,12*side));
            for(int j=0;j<9;j++)
            {
                Vector3 Point(int k,float v)
                {
                    float t=k/9f;
                    float front=38-12*t-43*t*t;
                    float chord=4+73*Mathf.Pow(1-t,1.73f);
                    return new Vector3((10+95*t)*side,3-11*t+24*t*t+Mathf.Sin(v*Mathf.PI)*6*(1-t),front-chord*v);
                }
                for(int l=0;l<5;l++)
                {
                    Color32 tint=l==0?new Color32(115,185,195,196):new Color32(34,79,113,196);
                    tint.a=(byte)(196+j*5);
                    m.Face(tint,Point(j,l*.2f),Point(j+1,l*.2f),Point(j+1,(l+1)*.2f),Point(j,(l+1)*.2f));
                }
            }
        }
    }
}
