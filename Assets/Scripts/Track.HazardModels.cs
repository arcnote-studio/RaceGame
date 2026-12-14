using UnityEngine;
using static LandscapeBatch;

public partial class Track
{
    // ローカル座標の可動部だけを動かし、橋脚や建物は描画バッチに残す。
    public void BuildHazardModels(Material material)
    {
        var dark=new Color32(29,43,66,Metal);
        var steel=new Color32(143,178,188,Metal);
        var amber=new Color32(255,109,22,Sign);
        var red=new Color32(251,48,24,Sign);
        var mint=new Color32(44,255,171,Sign);
        var white=new Color32(226,254,255,Sign);
        foreach(var h in Hazards)
        {
            Frame(h.s,out var p,out var f,out _,out var u);
            var root=new GameObject(h.Cue).transform;
            root.SetParent(transform,false);
            root.SetPositionAndRotation(p,Quaternion.LookRotation(f,u));
            Transform Part(string name)
            {
                var go=new GameObject(name).transform;
                go.SetParent(root,false);
                return go;
            }
            h.moving=Part("Moving");
            h.flare=Part("Warning");
            var fixedPart=new LandscapeBatch(material,root);
            var mover=new LandscapeBatch(material,h.moving);
            var beacon=new LandscapeBatch(material,h.flare);
            void Bar(LandscapeBatch batch,Vector3 a,Vector3 b,float size,Color32 color)
            {
                batch.Box((a+b)*.5f,Quaternion.LookRotation(b-a,Vector3.forward),new(size,size,(b-a).magnitude+size*.35f),color);
            }
            Quaternion I=Quaternion.identity;
            if(h.kind==Dam)
            {
                // 淡色のコンクリート、補強リブ、手前の警戒色。上下の緑の縁の間だけが開口。
                foreach(int side in new[]{-1,1})
                {
                    fixedPart.Box(new(side*326,-118,18),I,new(454,510,50),steel);
                    fixedPart.Box(new(side*112,0,0),I,new(31,334,58),dark);
                    fixedPart.Box(new(side*103,1,-32),I,new(4,226,4),amber);
                    for(int j=0;j<7;j++)
                        fixedPart.Box(new(side*(158+59*j),-96,-16),Quaternion.Euler(-7,0,0),new(13,435,36),dark);
                    fixedPart.Box(new(0,side*132,7),I,new(216,99,27),steel);
                    mover.Box(new(0,side*116,0),I,new(196,162,9),dark);
                    for(int j=0;j<11;j++)
                        mover.Box(new(0,side*(43+j*13),-6),I,new(196,9,5),steel);
                    for(int j=-4;j<=4;j++)
                    {
                        mover.Box(new(j*22,side*101,-11),I,new(3,126,6),dark);
                        mover.Box(new(j*22,side*48,-15),Quaternion.Euler(0,0,side*38),new(14,4,3),red);
                    }
                    mover.Box(new(0,side*35,-14),I,new(194,4,7),mint);
                }
            }
            else if(h.kind==Core)
            {
                var halo=new AeroMesh();
                halo.Loft(AeroMesh.Steel,56,AeroMesh.R(-8,125),AeroMesh.R(8,125),AeroMesh.R(9,138),AeroMesh.R(-9,138),AeroMesh.R(-8,125));
                halo.Loft(AeroMesh.Aqua,56,AeroMesh.R(-10,125),AeroMesh.R(-10,129));
                halo.Attach("Bearing",root);
                mover.Box(Vector3.zero,I,new(254,20,12),steel);
                mover.Box(new(0,0,-8),I,new(253,8,6),dark);
                for(int j=-10;j<=10;j++)
                {
                    mover.Box(new(j*12,0,-12),Quaternion.Euler(0,0,35),new(6,14,4),amber);
                    fixedPart.Box(Quaternion.Euler(0,0,18*j)*Vector3.up*136,Quaternion.Euler(0,0,18*j),new(6,15,19),dark);
                }
                mover.Box(Vector3.zero,I,new(26,24,22),red);
            }
            else if(h.kind==Caldera)
            {
                var volcano=new AeroMesh { origin=new(h.Side*161,-73,0),rotation=Quaternion.Euler(-90,0,0) };
                volcano.Loft(AeroMesh.Ink,21,AeroMesh.R(-285,173),AeroMesh.R(-49,77),AeroMesh.R(-6,43),AeroMesh.R(0,34));
                volcano.Loft(AeroMesh.Gold,21,AeroMesh.R(-9,49),AeroMesh.R(1,34),AeroMesh.R(1,0));
                volcano.Attach("Vent",root);
                var ball=new AeroMesh();
                ball.Loft(AeroMesh.Gold,12,AeroMesh.R(-16,0),AeroMesh.R(-11,12),AeroMesh.R(2,16),AeroMesh.R(13,10),AeroMesh.R(16,0));
                ball.Attach("Ejecta",h.moving);
                for(int i=0;i<18;i++)
                {
                    var q=Quaternion.Euler(i*47,i*109,21);
                    mover.Box(q*Vector3.forward*13,q,new(7,6,4),i%3==0?red:dark);
                    var a=Quaternion.Euler(0,i*137,0)*Vector3.forward*(9+i%4*4);
                    beacon.Box(a+Vector3.up*(10+i%5*8),q,new(4,18,3),i%2==0?amber:red);
                }
                h.flare.localPosition=new(h.Side*161,-70,0);
            }
            else
            {
                // 前兆は細い分岐と上下の発光点。放電時は中央の幹だけを太くする。
                for(int i=0;i<17;i++)
                {
                    Vector3 Bolt(int k)=>new(Mathf.Sin(k*7.73f)*8,k*19-146,0);
                    var a=Bolt(i);var b=Bolt(i+1);
                    Bar(mover,a,b,6,new Color32(104,129,255,Sign));
                    Bar(mover,a-Vector3.forward*4,b-Vector3.forward*4,2.4f,white);
                    if(i%3==0) Bar(mover,b,b+new Vector3((i%2==0?-1:1)*31,-27,3),1.5f,white);
                    Bar(beacon,a,b,.94f,amber);
                }
                for(int i=-1;i<=1;i+=2)
                {
                    beacon.Box(new(0,80*i,0),I,new(38,3,6),amber);
                    for(int k=-1;k<=1;k+=2)
                        Bar(beacon,new(0,i*67,0),new(k*14,i*79,0),3,amber);
                }
            }
            fixedPart.Flush("Structure"); mover.Flush("Obstacle"); beacon.Flush("Signal");
        }
        AnimateHazards();
    }

    void AnimateHazards()
    {
        foreach(var h in Hazards)
        {
            if(!h.moving) continue;
            float time=Time.time;
            if(h.kind==Dam) h.moving.localPosition=Vector3.up*h.Gap(time);
            else if(h.kind==Core) h.moving.localRotation=Quaternion.Euler(0,0,h.Angle(time)*Mathf.Rad2Deg);
            else if(h.kind==Caldera)
            {
                h.moving.localPosition=h.Lava(time);
                h.moving.localRotation=Quaternion.Euler(49*time,160*time,64*time);
                h.moving.gameObject.SetActive(h.Age(time)>.69f && h.Age(time)<4);
                h.flare.localScale=Vector3.one*(.1f+Mathf.Clamp01(1.4f-Mathf.Abs(h.Age(time)-.66f)*1.85f));
            }
            else
            {
                h.flare.localPosition=h.moving.localPosition=Vector3.right*h.StormX(time);
                h.flare.gameObject.SetActive(h.Age(time)<2.25f);
                h.moving.gameObject.SetActive(h.Live(time));
            }
        }
    }
}
