using UnityEngine;

// 高度0の滑走路を基準に建設。砲座と灯具だけがコースの射撃位置を参照する。
sealed class NightBase
{
    readonly Track path;
    readonly LandscapeBatch m;
    readonly ScenicLights bulbs;
    static readonly Color32 Hull=new(84,101,126,0), Edge=new(131,153,179,0),
        Black=new(30,39,63,0), Deck=new(38,49,68,120), Paint=new(184,185,175,0),
        Brass=new(231,133,34,0), Warm=new(255,152,47,255), Red=new(255,30,15,255),
        Blue=new(45,180,255,255), White=new(184,222,255,255),
        Glass=new(62,167,223,182), Windows=new(235,149,67,182);
    Vector3 o;
    Quaternion q;

    public static void Build(Track track,Transform parent)=>new NightBase(track,parent).Construct();
    NightBase(Track track,Transform parent)
    {
        path=track;
        var skin=RaceArt.CourseMaterial("NightBase");
        skin.SetTexture("_BlastDoor",Resources.Load<Texture2D>("BlastDoor"));
        m=new LandscapeBatch(skin,parent);
        bulbs=new ScenicLights(parent);
    }

    void Set(float s,float shift=0)
    {
        path.Frame(s,out o,out var f,out var r,out _);
        f.y=0; o.y=0; o+=r*shift;
        q=Quaternion.LookRotation(f);
    }
    Vector3 P(float x,float y,float z)=>o+q*new Vector3(x,y,z);
    void Box(float x,float y,float z,float w,float h,float d,Color32 c,float bank=0,float pitch=0)
        =>m.Box(P(x,y,z),q*Quaternion.Euler(pitch,0,bank),new Vector3(w,h,d),c);
    void Beacon(float x,float y,float z,Color32 c,float radius=11)
    {
        Box(x,y,z,2.4f,1.2f,2.4f,c);
        bulbs.Light(P(x,y,z),c,radius);
    }
    void Flush(string name) { m.Flush(name); bulbs.Flush(); }

    void Construct()
    {
        path.Patrol.Clear();
        var center=path.GetBounds().center;
        m.Box(new Vector3(center.x,-4,center.z),Quaternion.identity,new Vector3(11400,5.6f,11300),Deck);
        Flush("Airfield");
        Apron();
        foreach(float station in new[]{1810,2890,3880,5470,7330,8460,9530,10580,12770,14330})
        {
            Park(station,-1);
            Park(station+58,-1);
            Park(station+176,1);
            Park(station+234,1);
            Flush("Flight line");
        }
        Dish(1030,-1); Dish(4050,1); Dish(9480,-1); Dish(13270,-1); Dish(15260,1);
        Flush("Radar");
        // 入口の防壁、指令棟を支える橋脚、長い格納庫、帰投時の開口部。
        Portal(1430,103,true);
        Portal(3260,98,false);
        Portal(3390,98,false);
        foreach(var h in Track.Hangars) Hangar(h);
        Portal(15760,210,true);

        foreach(var b in Track.Batteries)
        {
            if(b.barrage) { GunDeck(b,1); GunDeck(b,-1); }
            else Tower(b.s,b.side,b.height,b);
        }
        Tower(530,1,134);
        Tower(1580,1,170);
        Tower(2140,-1,135);
        Tower(4070,-1,137);
        Tower(6610,1,224);
        Tower(10850,-1,182);
        Tower(13160,1,165);
        Tower(14670,1,204);
        Tower(16680,-1,180);
        Flush("Watch stations");
        // 平地の向こうに基地を囲む山稜。上空区間からは誘導路と格納庫群を見下ろせる。
        var rng=new System.Random(197);
        var ring=new Vector3[321];
        for(int i=0;i<320;i++)
        {
            float a=i*Mathf.PI/160;
            float ridge=27+Mathf.PerlinNoise(i*.092f,1.21f)*128+rng.Next(0,32);
            Vector3 offset=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*rng.Next(3870,4050);
            ring[i]=new Vector3(center.x,ridge,center.z)+offset;
        }
        ring[320]=ring[0];
        Vector3 Foot(Vector3 high)=>new Vector3(Mathf.Lerp(center.x,high.x,.91f),-5,Mathf.Lerp(center.z,high.z,.91f));
        for(int i=0;i<320;i++)
        {
            m.Triangle(Foot(ring[i]),ring[i],ring[i+1],Black);
            m.Triangle(Foot(ring[i]),ring[i+1],Foot(ring[i+1]),Hull);
        }
        Flush("Night ridge");
    }

    // 駐機中の双発機。機首を誘導路側に向け、主翼と尾翼の輪郭を残す。
    void Park(float s,int side)
    {
        Set(s,side*147);
        q*=Quaternion.Euler(0,-side*65,0);
        var nose=P(0,5,24);
        for(int k=-1;k<=1;k+=2)
        {
            Vector3 spine=P(0,9,5),flank=P(k*4,5,5),root=P(k*6,6,-13);
            m.Triangle(nose,flank,spine,Edge);
            m.Triangle(nose,P(0,3,3),flank,Hull);
            m.Face(spine,flank,root,P(0,7,-14),Hull);
            m.Face(flank,P(k*22,4,-9),P(k*21,4,-12),root,Edge);
            m.Face(root,P(k*10,17,-20),P(k*10,16,-16),P(k*5,6,-5),Paint);
            Box(k*4,4,-6,4,5,20,Black);
            Box(k*4,4,-16,4.4f,4.4f,1,Edge);
            Box(k*4,4,-17,3,3,1,Black);
            Box(k*5,1,-7,1,3,3,Black);
            Beacon(k*21,4,-11,k==1?Blue:Red,7);
        }
        Box(0,8,8,4,2,9,Glass,0,18);
        Box(0,1,13,1,5,1,Black);
    }

    void Dish(float s,int side)
    {
        Set(s,side*317);
        Box(0,54,0,22,108,22,Hull);
        Box(0,101,0,38,8,41,Glass);
        Box(0,109,0,45,7,45,Edge);
        Box(0,130,0,9,42,9,Black);
        o=P(0,151,0);
        q*=Quaternion.Euler(28,side*38,0);
        Vector3 Rim(int i)=>P(52*Mathf.Cos(i*Mathf.PI/12),52*Mathf.Sin(i*Mathf.PI/12),-19);
        for(int i=0;i<24;i++)
        {
            m.Triangle(o,Rim(i),Rim(i+1),i%2==0?Paint:Edge);
            if(i%6==0) Beacon(52*Mathf.Cos(i*Mathf.PI/12),52*Mathf.Sin(i*Mathf.PI/12),-20,Red);
        }
        Box(0,0,-24,3,3,48,Black);
        Beacon(0,0,-49,Red,25);
    }

    void Apron()
    {
        int n=Mathf.CeilToInt(path.Length/42);
        var random=new System.Random(284);
        for(int i=0;i<n;i++)
        {
            float s=i*path.Length/n,far=(i+1)*path.Length/n;
            Set(s);
            var a=o; var right=q*Vector3.right;
            Set(far);
            var b=o; var end=q*Vector3.right;
            void Band(float x,float w,float h,Color32 color)
            {
                var up=Vector3.up*h;
                m.Face(a+right*x+up,b+end*x+up,b+end*(x+w)+up,a+right*(x+w)+up,color);
            }
            Band(-102,204,0,new Color32(38,49,68,100));
            int uv=m.uvs.Count-4;
            m.uvs[uv]=new Vector2(-102,i);
            m.uvs[uv+1]=new Vector2(-102,i+1);
            m.uvs[uv+2]=new Vector2(102,i+1);
            m.uvs[uv+3]=new Vector2(102,i);
            Set((s+far)*.5f);
            Box(0,.17f,0,1.8f,.16f,17,Paint);
            for(int side=-1;side<=1;side+=2)
            {
                Band(65*side,.8f,.16f,Paint);
                Band(84*side,1.3f,.18f,Brass);
                if(s<620 || (s>14200 && s<15400))
                {
                    for(int k=0;k<4;k++) Box(side*(37+4*k),.17f,0,2,.13f,24,Paint);
                    Beacon(side*57,.52f,0,White,14);
                }
                Box(89*side,1,0,3,2,6,Hull);
                Beacon(89*side,2,0,i%5==0?Warm:Blue,13);
                if(i%3==0)
                {
                    Box(74*side,.1f,0,9,.13f,2,Paint);
                    Box(74*side,.1f,4,9,.13f,2,Paint);
                }
                if(i%4==0 && s>1500 && s<15700)
                {
                    // 滑走路沿いは曲がり角の内側にも飛行幅を確保する。
                    Set(s,side*random.Next(248,350));
                    int h=random.Next(18,77);
                    Box(0,h*.5f,0,122,h,114,Hull);
                    Box(0,h-5,0,124,5,116,i%3==0?Windows:Glass);
                    Box(0,h+2,0,128,4,122,Black);
                    Box(0,h+6,0,62,8,98,Edge);
                    Door(0,0,-58,114,h-7);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Box(sign*54,h*.45f,-60,4,h*.9f,5,Edge);
                        Beacon(sign*47,h-4,-60,Warm);
                    }
                    for(int j=0;j<3;j++)
                    {
                        Door(-side*62,0,j*32-32,29,h*.69f,true);
                        Box(-side*64,h*.7f,j*32-32,2,1,21,Warm);
                    }
                    Beacon(-side*61,h+5,-56,Red);
                    if(i%8==0)
                    {
                        Box(0,h+22,0,3,32,3,Paint);
                        Box(0,h+41,0,8,5,37,Edge,0,12);
                        Beacon(0,h+46,0,Red,18);
                    }
                    if(s>6000 && s<11200)
                    {
                        Set(s,side*random.Next(435,605));
                        Box(0,21,0,156,42,90,Black);
                        Box(0,43,0,158,4,92,Hull);
                        for(int j=0;j<6;j++) Box(0,47,j*14-34,148,5,2,Edge);
                        Beacon(-72,49,0,Red,18); Beacon(72,49,0,Red,18);
                    }
                    Set((s+far)*.5f);
                }
            }
            if(i%15==14) Flush("Runway");
        }
        Flush("Runway");
    }

    void Portal(float s,float clear,bool wall)
    {
        Set(s);
        float span=wall?482:94;
        Box(0,clear+14,0,224,28,55,Hull);
        Box(0,clear+28,0,246,8,60,Black);
        Box(0,clear+19,-28,197,6,1,Glass);
        Box(0,clear+4,-28,197,3,1,Warm);
        Box(0,clear+9,-28,197,5,2,Black);
        for(int sign=-1;sign<=1;sign+=2)
        {
            Box(sign*(107+span/2),clear*.5f+11,0,span,clear+22,54,Hull);
            Box(sign*128,clear*.5f+22,0,43,clear+46,73,Edge);
            Box(sign*128,clear+34,0,48,9,78,Windows);
            Box(sign*128,clear+42,0,56,8,84,Black);
            Box(sign*109,clear*.5f,-37,3,clear,2,Blue);
            for(int j=0;j<5;j++)
            {
                Box(sign*129,clear*(j+.5f)/5,-37,22,6,2,Brass,sign*23);
                Beacon(sign*108,clear*(j+.5f)/5,-39,White);
            }
            for(float x=169;x<span+106;x+=52)
            {
                Door(sign*(x+25),1,-28,47,clear+18);
                Box(sign*x,clear*.5f,0,10,clear+32,74,Black);
                Box(sign*x,clear*.45f,-39,11,clear*.82f,9,Edge,-sign*3);
                Beacon(sign*x,clear+18,0,Red);
            }
            Beacon(sign*128,clear+47,-39,Red,22);
        }
        Flush("Blast doors");
    }

    void Hangar(Track.Hangar hangar)
    {
        float start=hangar.start,end=hangar.end,lift=hangar.lift;
        int count=Mathf.RoundToInt((end-start)/40);
        float dz=(end-start)/count;
        for(int i=0;i<count;i++)
        {
            Set(start+dz*(i+.5f));
            Box(0,116+lift,0,245,16,dz+2,Black);
            Box(0,106+lift,0,224,5,5,Hull);
            if(hangar.open)
            {
                float y=hangar.Roof;
                path.CrashDeck(P(0,y,0),q,245,dz+2);
                Box(0,y+.1f,-dz*.5f,242,.2f,1.1f,Hull);
                for(int d=-1;d<=1;d+=2)
                {
                    Box(d*100,y+1.5f,0,5,3,dz+1,Edge);
                    Box(d*92,y+.35f,0,1.6f,.65f,dz-3,Blue);
                    Box(d*70,y+.18f,0,2,.35f,dz*.55f,Paint);
                    Box(d*111,y+2,0,13,4,24,Hull);
                    for(int slot=-2;slot<=2;slot++) Box(d*111,y+4.2f,slot*4,10,.5f,2,Black);
                    Beacon(d*100,y+3.6f,0,i%3==0?Warm:Blue,15);
                }
                if(i==0 || i==count-1)
                {
                    float z=i==0?-dz*.5f-1.25f:dz*.5f+1.25f;
                    Box(0,y-1,z,193,2,1,Blue);
                    for(int k=-5;k<=5;k++)Box(k*16,y-8,z,7,7,1,Brass,35);
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                Box(side*115,54+lift/2,0,15,108+lift,dz+2,Hull);
                Box(side*107,73,0,3,11,dz+1,Windows);
                Door(side*103,1,0,dz-4,47,true);
                Box(side*104,50,0,7,3,dz-6,Blue);
                Box(side*104,54+lift/2,-dz/2,7,108+lift,8,Edge);
                Box(side*91,94+lift,-dz/2,7,42,8,Edge,-side*46);
                Box(side*67,102+lift,0,4,2,dz-7,White);
                Box(side*22,107+lift,0,2,2,dz+1,Warm);
                Beacon(side*103,79,0,Warm);
                Beacon(side*67,100+lift,0,Blue,20);
            }
            if(i%6==5) Flush("Hangar");
        }
        Flush("Hangar");
    }

    void Door(float x,float y,float z,float width,float height,bool flank=false)
    {
        var dx=flank?Vector3.forward:Vector3.right;
        var a=P(x,y,z);
        var top=Vector3.up*height;
        var edge=q*dx*width*.5f;
        m.Face(a-edge,a-edge+top,a+edge+top,a+edge,new Color32(250,250,250,68));
    }

    // 高空から見える二基一組の砲座。曳光弾の始点と同じ座標を使用。
    void GunDeck(Track.Battery b,float bank)
    {
        var muzzle=b.GroundMount(path,bank);
        o=muzzle; o.y=0;
        var target=path.Point(b.s,0,0);
        q=Quaternion.LookRotation(Vector3.ProjectOnPlane(target-muzzle,Vector3.up));
        float h=muzzle.y;
        Box(0,3,0,102,7,85,Hull);
        Box(0,9,0,76,6,63,Edge);
        Box(0,15,0,49,8,41,Black);
        Box(0,20,0,28,7,26,Hull);
        for(int side=-1;side<=1;side+=2)
        {
            Box(side*37,9,0,3,7,60,Brass);
            Box(side*25,6,41,36,2,2,Warm);
            Beacon(side*38,13,28,Red,22);
            Box(side*6,h-6,-7,4,4,21,Edge,0,-39);
            Box(side*6,h-1,-2,5,6,7,Black,0,-39);
        }
        if(bank==b.side)
        {
            var lamp=P(25,16,24);
            Beacon(25,16,24,White,28);
            path.Patrol.Add(new Track.Searchlight(path,b.s,lamp,true,b.Range+34));
        }
    }

    void Tower(float s,float side,float height,Track.Battery weapon=null)
    {
        Set(s,side*(path.Bounds2D(s).x+45));
        float deck=height-9;
        Box(0,deck*.5f,0,27,deck,31,Black);
        for(int k=-1;k<=1;k+=2)
        {
            Box(k*14,deck*.5f,0,4,deck,33,Hull);
            Box(k*14,deck*.51f,-17,2,deck*.82f,2,Brass);
        }
        if(height>60)
        {
            Door(0,0,-16,25,(deck-24)*.5f);
            Door(0,(deck-24)*.5f,-16,25,(deck-24)*.5f);
            for(int i=1;i<5;i++)
            {
                Box(0,i*deck*.19f,0,35,2,38,Edge);
                Box(0,i*deck*.19f+1,-20,24,.9f,1,i%2==0?Warm:Blue);
            }
            Box(0,deck-18,0,49,9,47,Hull);
            Box(0,deck-9,0,44,10,43,Glass);
            Box(0,deck-3,0,51,4,52,Black);
            Box(side*19,deck+17,15,1.8f,45,2,Paint);
            Box(side*19,deck+33,15,3,5,18,Hull);
            Beacon(side*19,deck+41,15,Red,22);
            var lamp=P(-side*16,deck+4,-19);
            path.Patrol.Add(new Track.Searchlight(path,s,lamp,false,weapon!=null && !weapon.missile ? weapon.Range+34:205));
            Box(-side*16,deck+2,-19,10,7,10,Black);
            Beacon(-side*16,deck+4,-19,White,23);
        }
        Box(0,deck,0,44,3,44,Hull);
        Beacon(18,deck+2,-20,Red); Beacon(-18,deck+2,-20,Red);
        if(weapon==null) return;
        q*=Quaternion.Euler(0,side*54,0);
        Box(0,deck+4,0,17,6,14,Black);
        Box(0,deck+7,0,13,5,11,Edge);
        for(int k=-1;k<=1;k+=2)
        {
            if(weapon.missile)
            {
                Box(k*5,deck+12,0,8,7,22,Hull,0,31);
                Box(k*5,deck+18,-10,7,5,1,Black,0,31);
                Beacon(k*5,deck+18,-11,Warm);
            }
            else
            {
                Box(k*4,height,-11,2,2,25,Black);
                Box(k*4,height,-19,3,3,6,Edge);
                Beacon(k*4,height,-24,Red);
            }
        }
    }
}
