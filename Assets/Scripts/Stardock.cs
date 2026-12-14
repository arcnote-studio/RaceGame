using UnityEngine;
using static AeroMesh;

// 惑星を周回する造船所。飛行方向に沿って艤装中の船や開いたドックが見える。
static class Stardock
{
    static readonly Color32 Violet=new(145,98,255,255), Coral=new(244,88,48,180),
        Solar=new(48,45,137,180), Panel=new(81,105,210,180), Shadow=new(23,26,53,180);

    public static void Build(Track t,Transform parent)
    {
        // 前半・後半でドックの向きが入れ替わる。飛行範囲の対角よりも大きい開口を残す。
        foreach(float z in new[]{.046f,.138f,.226f,.364f,.543f,.641f,.735f,.899f})
        {
            t.Frame(z*t.Length,out var p,out var f,out _,out var u);
            var dock=new AeroMesh {origin=p,rotation=Quaternion.LookRotation(f,u)};
            Dock(dock,z*826);
            dock.Attach("Open drydock",parent);
        }
        for(int i=0;i<12;i++)
        {
            float s=t.Length*(i+.43f)/12;
            int side=i%2==0?1:-1;
            t.Frame(s,out var p,out var f,out var r,out var u);
            var m=new AeroMesh();
            if(i%3==0)
            {
                m.origin=p+side*r*302+u*(i%2==0?77:-32);
                m.rotation=Quaternion.LookRotation(f,u)*Quaternion.Euler(-6,0,side*16);
                Freighter(m);
                m.Attach("Orbital freighter",parent);
            }
            else
            {
                m.origin=p+side*r*363+u*(i%3==2?-93:49);
                m.rotation=Quaternion.LookRotation(f,u)*Quaternion.Euler(33,17,side*65);
                Generator(m);
                m.Attach("Photovoltaic array",parent);
            }
        }

        // 彩度を抑えた岩片を遠方に集め、近景の発光マーカーと区別する。
        var random=new System.Random(4931);
        int Pick(int min,int max) => random.Next(min,max);
        for(int j=0;j<20;j++)
        {
            var m=new AeroMesh();
            float s=t.Length*(j+.51f)/20;
            int side=j%2==0?-1:1;
            for(int i=0;i<16;i++)
            {
                m.origin=t.Point(s+Pick(-340,340),side*Pick(418,895),Pick(-312,311));
                if(t.DistanceToTrackXZ(m.origin)<290) continue;
                m.rotation=Quaternion.Euler(Pick(0,360),Pick(0,360),Pick(0,360));
                float radius=i%5==0?Pick(37,66):Pick(5,26);
                m.Loft(i%3==0?Steel:Shadow,5+i%3,
                    R(-radius,0),S(-.55f*radius,.78f*radius,.63f*radius),
                    S(.2f*radius,radius,radius*.79f,0,.24f*radius),
                    S(.86f*radius,radius*.65f,radius*.52f),R(1.3f*radius,0));
            }
            if(!m.Empty) m.Attach("Outer belt",parent);
        }
    }

    static void Dock(AeroMesh m,float spin)
    {
        for(int j=0;j<3;j++)
        {
            float a=spin+120*j;
            Color32 light=j==0?Gold:Violet;
            m.Arc(Navy,26,a,a+92,R(-37,189),R(36,189),R(43,203),R(43,234),R(-35,234),R(-37,189));
            m.Arc(Ivory,26,a+2,a+90,R(-41,207),R(-41,228),R(-35,237),R(4,237));
            m.Arc(light,26,a,a+92,R(-39,192),R(-39,198));
            m.Arc(Aqua,24,a+5,a+87,R(-34,188),R(-31,188));
            for(int k=0;k<6;k++)
            {
                float start=a+k*16;
                m.Arc(Shadow,3,start,start+5,R(-43,199),R(-43,244),R(41,244),R(41,200));
                m.Arc(k==0?Coral:Steel,3,start+1,start+4,R(-45,212),R(-45,246),R(35,246));
                m.Arc(White,3,start,start+5,R(-46,201),R(-46,204));
            }
            for(int k=0;k<3;k++)
            {
                float z=-33+k*29;
                m.Arc(Steel,10,a+92,a+120,R(z,209),R(z+4,209));
                m.Arc(light,10,a+92,a+120,R(z,208),R(z+1,208));
            }
        }
    }

    static void Freighter(AeroMesh m)
    {
        // 船尾の三基のノズル、コンテナの間を通るキール、上面の管制ブリッジ。
        m.Loft(Navy,10,S(-162,62,38),S(-101,72,51),S(91,58,36),S(180,34,23),R(201,0));
        m.Loft(Ivory,10,S(73,64,40),S(158,51,32),S(191,26,14),R(200,0));
        m.Loft(Shadow,8,S(65,19,12,37),S(105,20,21,53),S(131,16,15,55),S(148,0,0,55));
        m.Loft(Aqua,8,S(103,21,22,53),S(108,21,22,53));
        for(int k=-1;k<=1;k++)
        {
            float x=k*43,y=k==0?14:-12;
            m.Loft(Steel,16,S(-196,24,24,y,x),S(-183,29,29,y,x),S(-138,25,25,y,x));
            m.Loft(Shadow,16,S(-196,24,24,y,x),S(-196,20,20,y,x),S(-174,17,17,y,x));
            m.Loft(Aqua,16,S(-197,22,22,y,x),S(-197,19,19,y,x));
            m.Loft(Violet,16,S(-182,18,18,y,x),S(-182,0,0,y,x));
        }
        for(int k=0;k<5;k++)
        {
            float z=-126+39*k;
            m.Loft(k%3==0?Coral:Ivory,8,S(z,54,47),S(z+4,78,55),S(z+32,78,55),S(z+36,54,47));
            m.Loft(Shadow,8,S(z+7,79,56),S(z+12,79,56));
            for(int i=0;i<8;i++)
                m.Arc(i%2==0?Aqua:Gold,1,i*45+17,i*45+28,S(z+8,78,56),S(z+11,78,56));
        }
    }

    static void Generator(AeroMesh m)
    {
        m.Loft(Ivory,14,R(-112,0),R(-98,29),R(-68,31),R(-51,18),R(68,18),R(84,25),R(112,0));
        m.Loft(Coral,14,R(-89,32),R(-73,32));
        m.Loft(Violet,14,R(-4,19),R(5,19));
        for(int side=-1;side<=1;side+=2)
        {
            m.Face(Ivory,new(0,0,-4),new(side*159,0,-4),new(side*159,0,4),new(0,0,4));
            for(int j=0;j<5;j++)
            {
                float x=(27+j*26)*side;
                for(int k=-3;k<3;k++)
                {
                    float z=k*34;
                    m.Face((k+j)%2==0?Panel:Solar,new(x,0,z),new(x+side*24,0,z),new(x+side*24,0,z+33),new(x,0,z+33));
                    m.Face(Steel,new(x,0,z),new(x+side,0,z),new(x+side,0,z+34),new(x,0,z+34));
                }
            }
            for(int k=-1;k<=1;k+=2)
                m.Face(Gold,new(side*25,0,k*103),new(side*158,0,k*103),new(side*158,0,k*105),new(side*25,0,k*105));
        }
    }
}
