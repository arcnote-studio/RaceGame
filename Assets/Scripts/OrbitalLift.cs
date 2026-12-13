using UnityEngine;
using static AeroMesh;

// 二重螺旋の内側に立つ軌道塔。各フロアを通過すると上昇量を目で追える。
static class OrbitalLift
{
    static readonly Quaternion Vertical=Quaternion.Euler(-90,0,0);
    static readonly Color32 Copper=new(220,115,59,180);
    static readonly Color32 Ice=new(93,178,255,255);

    public static void Build(Track track,Transform parent)
    {
        Vector3 center=Vector3.right*(Track.SpindleX*Track.HScale);
        var m=new AeroMesh {origin=center,rotation=Vertical};
        m.Loft(Navy,32,R(-620,131),R(200,68),R(1330,64),R(1790,34),R(2220,6));
        m.Loft(Ice,20,R(2210,6),R(2500,2),R(2500,0));
        for(int i=0;i<12;i++)
        {
            float start=i*30;
            m.Arc(i%3==0?Copper:Ivory,3,start,start+12,R(-330,122),R(230,95),R(1480,84),R(1710,48),R(1960,19));
            m.Arc(i%3==0?Gold:Ice,2,start+16,start+19,R(-330,113),R(250,83),R(1470,76),R(1670,52),R(1900,28));
        }
        for(int deck=0;deck<6;deck++)
        {
            m.origin=center+Vector3.up*(80+deck*294);
            float r=deck==0||deck==5 ? 202:154;
            Color32 lights=deck%2==0 ? Ice:Gold;
            m.Loft(Navy,56,R(-92,63),R(-20,r-35),R(-10,r),R(15,r),R(38,99),R(64,58));
            m.Loft(lights,56,R(-6,r+.7f),R(0,r+.7f));
            m.Loft(Ivory,56,R(6,r+2),R(15,r+2),R(23,r-17));
            m.Loft(Copper,56,R(-15,r-11),R(-10,r+1),R(-8,r+1));
            for(int i=0;i<16;i++)
            {
                float a=i*22.5f+deck*16;
                m.Arc(Navy,3,a,a+5,R(-16,r+2),R(20,r+2));
                m.Arc(lights,4,a,a+18,R(-54,r+23),R(-50,r+23));
                m.Arc(Copper,5,a,a+20,R(-50,r+22),R(-45,r+22),R(-45,r+16),R(-50,r+16));
            }
        }
        m.Attach("Orbital elevator",parent);

        // 下りの外周には、進行方向から見て交互に通信衛星を配置。
        for(int i=0;i<15;i++)
        {
            float s=track.Length*(.53f+i*.032f);
            var p=track.Point(s,(i%2==0?1:-1)*(345+32*(i%4)),(i%3-1)*97);
            if(track.DistanceToTrackXZ(p)<316) continue;
            m=new AeroMesh {origin=p,rotation=Quaternion.Euler(24,i*37,18)};
            m.Loft(Ivory,16,R(-46,0),R(-35,16),R(22,15),R(34,7),R(35,0));
            m.Loft(Navy,16,R(-24,16),R(16,16));
            m.Loft(Gold,16,R(-21,16.2f),R(-18,16.2f));
            m.Loft(Copper,32,R(28,6),R(35,25),R(46,37),R(47,37),R(38,22),R(31,5));
            m.Loft(White,10,R(29,1),R(52,1),R(53,0));
            for(int side=-1;side<=1;side+=2)
            {
                m.Face(Ivory,new(0,-2,0),new(102*side,-2,0),new(102*side,2,0),new(0,2,0));
                for(int k=0;k<5;k++)
                {
                    float x=side*(21+k*16),b=x+side*15;
                    m.Face(Navy,new(x,-21,0),new(b,-21,0),new(b,21,0),new(x,21,0));
                    m.Face(Ice,new(x,20,0),new(b,20,0),new(b,21,0),new(x,21,0));
                }
            }
            m.Attach("Relay",parent);
        }
    }
}
