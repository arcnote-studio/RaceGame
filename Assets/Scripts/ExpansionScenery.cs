using UnityEngine;
using static LandscapeBatch;
using static Track;

// コースの法線に沿った手前のセットと、全ての飛行経路を避ける遠景を別々に配置する。
// ローカル乱数と区画単位の静的メッシュを使い、プレイ中はギミックだけが移動する。
sealed partial class ExpansionScenery
{
    readonly Track track;
    readonly int id;
    readonly LandscapeBatch mesh;
    readonly Grove trees;
    readonly System.Random random;
    readonly float ground;
    static readonly Quaternion I=Quaternion.identity;
    static readonly Vector3 U=Vector3.up, R=Vector3.right, F=Vector3.forward;
    static readonly Color32
        steel=new(159,184,203,Metal), dark=new(37,49,74,Metal), stone=new(196,206,214,Rock),
        chalk=new(229,226,209,Metal), orange=new(255,94,17,Metal), teal=new(19,137,166,Metal),
        gold=new(255,170,38,Sign), ice=new(77,231,255,Sign), pink=new(255,42,134,Sign),
        scarlet=new(231,35,28,Sign), leaf=new(43,148,88,Foliage), red=new(156,19,39,Metal);

    public static void Build(Track t,Transform parent) => new ExpansionScenery(t,parent);

    ExpansionScenery(Track t,Transform parent)
    {
        track=t;
        id=t.CourseId;
        random=new System.Random(43029+id);
        var material=RaceArt.CourseMaterial("Landscape");
        material.SetFloat("_Route",id);
        material.SetTexture("_Gneiss",Resources.Load<Texture2D>("JadeGneiss"));
        mesh=new LandscapeBatch(material,parent);
        if(id==Garden || id==Coral) trees=new Grove(parent,id);
        if(id==Dragon)
        {
            harbour=HarbourMaterial(parent);
            harbourGlow=new ScenicLights(parent);
        }
        ground=id==Runway?-26:Tide;
        var bounds=t.GetBounds();
        var c=bounds.center;
        c.y=ground;
        if(id==Coral) mesh.Lagoon(ground);
        else if(id!=Garden && id!=Core && id!=Storm)
        {
            Vector3 w=R*(bounds.extents.x+2500),d=F*(bounds.extents.z+2500);
            mesh.Face(c-w-d,c-w+d,c+w+d,c+w-d,new Color32(255,255,255,Water));
            mesh.Flush("Basin");
        }
        if(id==Runway)
        {
            Airstrip(new(0,ground+1,480));
            Airstrip(new(634,ground+1,480));
        }
        if(id==Dragon || id==Mirage || id==Glacier || id==Dam || id==Coral || id==Port)
            Skyline(bounds);
        float step=id switch { Dragon=>119, Port=>288, Glacier=>159, Core=>540, Storm=>388, _=>239 };
        for(int i=0;i*step<t.Length;i++)
        {
            float s=i*step;
            t.Frame(s,out var p,out var f,out _,out _);
            f.y=0;
            var q=Quaternion.LookRotation(f);
            for(int side=-1;side<=1;side+=2)
            {
                float range=id switch { Dragon=>177,Glacier=>170,Port=>242,Runway=>215,_=>294 };
                var v=p+q*R*(side*(range+Pick(0,68)));
                if(id==Coral || id==Garden)
                {
                    // 海上や空中で島が等間隔に並ばないようにする。交差する別区間も避ける。
                    v+=q*F*Pick(-89,89)+q*R*(side*Pick(-44,235));
                }
                float space=t.DistanceToTrackXZ(v)-(id==Runway || id==Glacier?105:id==Dragon?114:159);
                if(space<30) continue;
                float w=Mathf.Min(space,120);
                v.y=ground;
                switch(id)
                {
                    case Dragon:
                        if((i+side)%14==0 && i>3 && w>60) Pagoda(v,q,w*.77f,5);
                        else if((i+side)%7==0 && i>4 && w>48) Junk(v,q);
                        else HarbourBlock(v,q,side,i,p.y,w);
                        break;
                    case Coral: Island(v,w*Pick(.39f,1.0f),Pick(5,21)); break;
                    case Mirage: Mesa(v,w,Pick(95,313)); break;
                    case Garden:
                        v.y=p.y+Pick(-177,134);
                        Island(v,w*Pick(.51f,1),Pick(64,135));
                        break;
                    case Glacier: Ridge(v,w,Mathf.Min(920,p.y+Pick(-36,386))); break;
                    case Port:
                        if(w>89) Dock(v,q,side,i);
                        break;
                    case Dam:
                        if(w>86 && i%3==0) Spillway(v,q,side,p.y+110);
                        else Ridge(v,w,p.y+Pick(92,510));
                        break;
                    case Runway:
                        if(w>77 && v.z>-1340 && v.z<2240) Airport(v,q,i);
                        break;
                    case Storm:
                        v.y=p.y+Pick(-56,210);
                        Turbine(v,q,w);
                        break;
                    case Core:
                        v.y=p.y+Pick(-145,145);
                        Spindle(v,q,w,i);
                        break;
                }
            }
            if(id==Dragon && i%4==1 && !t.InTube(s,152) && Mathf.Abs(t.CurvatureH(s))<.002f)
                Lanterns(p,q);
            if(i%4==3)
            {
                mesh.Flush("Course district");
                harbour?.Flush("Shop fronts");
            }
        }
        trees?.Flush();
        mesh.Flush("Landmarks");
        harbour?.Flush("Harbour");
        harbourGlow?.Flush();
        t.BuildHazardModels(material);
    }

    float Pick(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
    void Box(Vector3 p,Quaternion q,float x,float y,float z,Color32 color)=>mesh.Box(p,q,new(x,y,z),color);
    void Beam(Vector3 a,Vector3 b,float size,Color32 color)
    {
        var d=b-a;
        var up=Mathf.Abs(d.normalized.y)>.97f?F:U;
        Box((a+b)*.5f,Quaternion.LookRotation(d,up),size,size,d.magnitude+.36f*size,color);
    }
    static Vector3 Radial(float angle)=>new(Mathf.Sin(angle),0,Mathf.Cos(angle));

    // 截頭円錐。高低差や樹冠、灯籠、管制塔を小さなメッシュにまとめる。
    void Cone(Vector3 p,float low,float high,float h,Color32 color,int n=9)
    {
        Vector3 a=F;
        for(int i=1;i<=n;i++)
        {
            var b=Radial(i*(2*Mathf.PI/n));
            var top=p+h*U;
            if(high==0) mesh.Triangle(p+a*low,top,p+b*low,color);
            else
            {
                mesh.Face(p+a*low,top+a*high,top+b*high,p+b*low,color);
                mesh.Triangle(top+a*high,top,top+b*high,color);
            }
            a=b;
        }
    }

    void Skyline(Bounds bounds)
    {
        float spacing=id==Dragon?205:476;
        var min=bounds.min-Vector3.one*1190;
        var max=bounds.max+Vector3.one*1190;
        for(float z=min.z;z<max.z;z+=spacing)
        {
            for(float x=min.x;x<max.x;x+=spacing)
            {
                var v=new Vector3(x+Pick(-57,57),ground,z+Pick(-57,57));
                float d=track.DistanceToTrackXZ(v);
                if(d<spacing*1.64f || d>1680) continue;
                if(id==Dragon || id==Port)
                {
                    float height=id==Dragon?Pick(107,707):Pick(74,286);
                    if(id==Dragon) HighRise(v,I,Pick(57,118),height,random.Next(4),true);
                    else Tower(v,I,Pick(52,99),height,random.Next(8),true);
                }
                else if(id==Mirage) Mesa(v,Pick(106,311),Pick(180,480));
                else Ridge(v,Pick(282,551),id==Coral?Pick(90,387):Pick(365,1021));
            }
            mesh.Flush("Far shore");
            harbour?.Flush("Skyline");
        }
    }

    // ガラスの四面は実寸のUV。屋上から下りる光帯と、階層ごとの縁取り。
    void Tower(Vector3 v,Quaternion q,float width,float height,int seed,bool far=false)
    {
        Color32 light=(seed&3) switch { 0=>pink,1=>gold,2=>ice,_=>scarlet };
        Color32 tint=new((byte)Pick(32,74),(byte)Pick(40,83),(byte)Pick(73,139),Windows);
        float w=width*.5f;
        Vector3 roof=v+U*height;
        for(int i=0;i<4;i++)
        {
            var rot=q*Quaternion.Euler(0,i*90,0);
            Vector3 a=v+rot*(F-R)*w,b=v+rot*(F+R)*w;
            mesh.Face(a,a+height*U,b+height*U,b,tint);
            if(!far) Beam(a+U*17,a+U*height,2.4f,light);
        }
        Box(roof,q,width+3,3,width+3,light);
        Box(roof+U*8,q,width*.69f,15,width*.69f,dark);
        if(far) return;
        for(float y=24;y<height-15;y+=57)
            Box(v+U*y,q,width+2,2.7f,width+2,light);
        float tip=height*.22f;
        Beam(roof,roof+U*tip,3,steel);
        Box(roof+U*tip,q,4,6,4,scarlet);
    }

    void Pagoda(Vector3 v,Quaternion q,float w,int tiers)
    {
        Cone(v,w,w*.84f,84,dark,8);
        v+=84*U;
        for(int j=0;j<tiers;j++)
        {
            float h=w*.78f;
            Box(v+U*h*.5f,q,w*1.07f,h,w*1.07f,red);
            Box(v+U*h*.54f,q,w*1.13f,h*.31f,w*1.13f,gold);
            v+=U*h;
            for(int face=0;face<4;face++)
            {
                var rot=q*Quaternion.Euler(0,face*90,0);
                Vector3 a=v+rot*(F-R)*w+U*(w*.14f), b=v+rot*(F+R)*w+U*(w*.14f);
                Vector3 m=v+rot*F*w-U*(w*.11f),top=v+U*(w*.57f);
                mesh.Triangle(a,top,m,dark);
                mesh.Triangle(m,top,b,dark);
                Beam(a,m,3.4f,gold); Beam(m,b,3.4f,gold); Beam(a,top,2,scarlet);
                Beam(a,a-U*12,2,red);
                Cone(a-U*16,4,4,9,scarlet,6);
                harbourGlow.Light(a-U*12,scarlet,23);
            }
            w*=.9f;
        }
        Cone(v+U*w*.45f,w*.16f,0,46,gold);
    }

    void Lanterns(Vector3 p,Quaternion q)
    {
        Vector3 prev=p-q*R*126+U*151;
        for(int i=0;i<=12;i++)
        {
            var a=p+q*R*(21*i-126)+U*(121+(i-6)*(i-6)*.834f);
            if(i!=0) Beam(prev,a,1.3f,gold);
            if(i==0 || i==12) Beam(a,new(a.x,ground,a.z),4,red);
            prev=a;
            harbourGlow.Light(a-U*11,new Color32(255,103,40,Sign),37);
            Cone(a-U*16,6,7,8,scarlet);
            Cone(a-U*8,7,3,6,scarlet);
            Cone(a-U*18,3,5,3,gold);
            Beam(a-U*24,a-U*16,1.7f,gold);
        }
    }

    void Junk(Vector3 v,Quaternion q)
    {
        Box(v,q,23,19,69,dark);
        for(int i=0;i<2;i++)
        {
            var p=v+q*F*(i*29-16)+U*9;
            float h=55+21*i;
            Beam(p,p+U*h,2,gold);
            for(int j=0;j<5;j++)
            {
                Vector3 a=p+U*(h*j*.19f),b=a+U*h*.17f;
                mesh.Face(a-q*F*9,b-q*F*9,b+q*F*(19-j*2),a+q*F*(21-j*2),scarlet);
            }
        }
    }

    // 非対称な稜線。
    void Ridge(Vector3 v,float w,float h)
    {
        int n=13;
        var a=new Vector3[n];
        var peak=v+Radial(Pick(0,6))*w*.21f;
        for(int i=0;i<n;i++) a[i]=v+Radial(2*Mathf.PI*i/n)*w-U*22;
        for(int layer=1;layer<=5;layer++)
        {
            var b=new Vector3[n];
            float k=layer*.2f;
            for(int i=0;i<n;i++)
            {
                float r=layer==5?.115f:1-.85f*k*k;
                b[i]=Vector3.Lerp(v,peak,k)+Radial(2*Mathf.PI*i/n)*w*r*Pick(.71f,1.027f)+U*h*(k+Pick(-.088f,.043f));
            }
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                mesh.Triangle(a[i],b[i],b[j],stone);
                mesh.Triangle(a[i],b[j],a[j],stone);
                if(layer==5) mesh.Triangle(b[i],peak+h*U,b[j],stone);
            }
            a=b;
        }
        if(id==Glacier && w>65 && w<200)
        {
            for(int i=0;i<7;i++)
            {
                float size=.72f+.28f*Mathf.Cos(1.3f*i+v.x);
                Vector3 tree=v+Radial(i*2.46f)*(w-15);
                Cone(tree,2,2,51*size,dark,5);
                for(int level=0;level<4;level++)
                {
                    var branch=tree+U*(11+level*11)*size;
                    float radius=(16-2.8f*level)*size;
                    Cone(branch,radius,0,25*size,new Color32(17,80,89,Foliage),7);
                    Cone(branch+U*6*size,radius*.86f,0,21*size,new Color32(205,241,255,Foliage),7);
                }
            }
        }
    }
    // 角度ごとの起伏を上下の層で引き継ぎ、岩壁に縦の割れ目と風化した棚を作る。
    // 既存の外径を越えないようにし、コース配置用の乱数は消費しない。
    void Shelf(Vector3 v,float w,float height,float[] widths,float[] levels,Color32 surface,Color32 cap)
    {
        const int sides=16;
        float phase=v.x*.36f+v.z*.116f;
        Vector3 Point(int i,int layer)
        {
            float t=i*(Mathf.PI*2/sides);
            float cut=.889f+.062f*Mathf.Sin(phase+3*t)+.047f*Mathf.Cos(phase+7*t+layer*.38f);
            float rise=.056f*Mathf.Sin(phase+2*t+layer*.27f);
            float y=levels[layer];
            if(layer!=0 && layer!=levels.Length-1) y+=rise*Mathf.Min(1,3*(1-y));
            return v+Radial(t)*(w*cut*widths[layer])+U*(height*y);
        }
        for(int i=0;i<sides;i++)
        {
            int next=(i+1)%sides;
            var a=Point(i,0);
            var b=Point(next,0);
            for(int l=1;l<levels.Length;l++)
            {
                var c=Point(i,l);
                var d=Point(next,l);
                mesh.Face(a,c,d,b,surface);
                a=c; b=d;
            }
            mesh.Triangle(a,v+U*height,b,cap);
        }
    }
    static readonly float[] MesaRadius={1,.77f,.60f,.53f,.54f,.47f,.49f,.405f};
    static readonly float[] MesaHeight={0,.17f,.29f,.57f,.60f,.9f,.916f,1};
    static readonly float[] RockRadius={.15f,.31f,.38f,.67f,.93f,.86f};
    static readonly float[] RockHeight={0,.18f,.35f,.59f,.85f,1};
    static readonly float[] BeachRadius={1,.97f,.84f,.72f};
    static readonly float[] BeachHeight={0,.26f,.72f,1};

    void Mesa(Vector3 v,float w,float h)
    {
        Shelf(v,w,h,MesaRadius,MesaHeight,stone,stone);
    }

    void Island(Vector3 v,float w,float h)
    {
        bool air=id==Garden;
        if(air) Shelf(v,w,h,RockRadius,RockHeight,stone,leaf);
        else
        {
            var sand=new Color32(255,225,163,Foliage);
            Shelf(v,w,h,BeachRadius,BeachHeight,sand,sand);
        }
        v+=U*h;
        Cone(v,w*.621f,w*.565f,7,leaf,13);
        if(air)
        {
            Cone(v-U*h*.4f,w*.68f,w*.7f,3,gold);
            Cone(v-U*(h+13),w*.12f,w*.22f,13,ice);
        }
        int treeCount=Mathf.CeilToInt(w*.052f);
        for(int i=0;i<treeCount;i++)
        {
            var dir=Radial(i*2.4f);
            var p=v+dir*Pick(.08f,.62f)*w;
            float height=Pick(25,54);
            // ヤシだけは葉の広がりにも個体差をつける。島の配置に使う乱数列は保つ。
            if(!air) height+=Pick(12,26)*.45f;
            trees.Plant(p+U*4,air?height+18:height);
        }
    }

    void Dock(Vector3 v,Quaternion q,int side,int index)
    {
        var r=q*R*side;
        var f=q*F;
        Box(v,q,139,31,158,dark);
        v+=16*U;
        Box(v,q,142,3,161,steel);
        for(int x=0;x<5;x++) for(int z=0;z<3;z++)
        {
            int levels=random.Next(1,6);
            for(int i=0;i<levels;i++)
            {
                var tint=random.Next(5) switch {0=>chalk,1=>teal,2=>orange,3=>steel,_=>red};
                Box(v+r*(x*24-40)+f*(49*z-49)+U*(9+i*18),q,22,17,46,tint);
            }
        }
        if(index%3==1) return;
        for(int i=-1;i<=1;i+=2)
        {
            var top=v+U*235+f*i*22;
            Beam(v+f*i*61-r*56,top-r*23,11,orange);
            Beam(v+f*i*61+r*56,top+r*23,11,orange);
            Beam(top-r*95,top+r*74,11,orange);
            Beam(top-r*43,top+U*64,5,orange);
            Beam(top-r*95,top+U*64,2,steel);
            Beam(top+r*74,top+U*64,2,steel);
            Beam(top-r*77,top-r*77-U*63,2,dark);
        }
        // 港のトラスと作業灯。手前のクレーンの骨組み越しに奥の岸が見える。
        for(int i=-4;i<=3;i++)
        {
            var a=v+U*235+r*(17*i);
            Beam(a-f*22,a+f*22+r*17,2.7f,steel);
            if(i%3==0) Box(a-U*6,q,3,3,46,gold);
        }
        Box(v+U*173-r*77,q,23,18,48,chalk);
        Box(v+U*229,q,22,29,64,teal);
        Box(v+U*291,q,8,19,54,orange);
    }

    void Spillway(Vector3 v,Quaternion q,int side,float h)
    {
        var r=q*R*side;
        Box(v+U*h*.5f,q,67,h,148,steel);
        for(int j=-2;j<=2;j++)
        {
            Vector3 a=v+q*F*j*28-r*38;
            Beam(a-r*24,a+U*h,8,chalk);
            Box(a+U*h,q,38,12,13,dark);
            if(j==2) break;
            Vector3 low=a-r*40,high=a+U*h*.87f,f=q*F;
            mesh.Face(low+f*3,high+f*3,high+f*25,low+f*25,new Color32(110,205,235,Foliage));
        }
        Box(v+U*(h+21),q,34,28,130,teal);
    }

    void Airstrip(Vector3 p)
    {
        Box(p,I,174,2,3430,new Color32(37,48,69,170));
        for(int i=-19;i<=19;i++)
        {
            Vector3 m=p+F*(i*87)+U*1.22f;
            Box(m,I,4,.4f,44,chalk);
            for(int side=-1;side<=1;side+=2)
            {
                Box(m+R*(side*79),I,2,.5f,87,chalk);
                Box(m+R*(side*83),I,3,3,5,Mathf.Abs(i)>15?gold:ice);
                if(Mathf.Abs(i)>=17)
                    for(int j=0;j<5;j++) Box(m+R*(side*(19+j*11)),I,6,.4f,56,chalk);
            }
        }
        mesh.Flush("Touchdown lights");
    }
    void Airport(Vector3 v,Quaternion q,int index)
    {
        if(index%4==0)
        {
            Cone(v,22,13,163,steel);
            Cone(v+U*163,21,42,21,chalk);
            Cone(v+U*184,42,45,17,teal);
            Cone(v+U*201,45,42,3,gold);
            Cone(v+U*204,42,18,14,dark);
            Beam(v+U*212,v+U*247,4,steel);
            Box(v+U*247,q,5,6,5,scarlet);
        }
        else
        {
            Box(v+U*25,q,98,51,111,steel);
            Box(v+U*45,q,99,9,113,dark);
            Box(v+U*48,q,100,1,114,gold);
            for(int k=-2;k<=2;k++)
            {
                Box(v+U*21+q*F*k*19,q,102,38,2,steel);
                Box(v+U*41+q*F*k*19,q,103,1.47f,9,ice);
            }
            for(int i=-1;i<=1;i+=2)
            {
                Box(v+U*20+q*R*(50*i),q,3,35,90,dark);
                Box(v+U*57+q*R*(23*i),q*Quaternion.Euler(0,0,-15*i),56,5,115,chalk);
            }
        }
    }

    void Turbine(Vector3 hub,Quaternion q,float w)
    {
        Cone(hub-U*772,18,6,770,steel);
        Box(hub,q,19,19,36,dark);
        for(int j=0;j<3;j++)
        {
            var rot=q*Quaternion.Euler(0,0,j*120+hub.y);
            var p=hub-q*F*19;
            Beam(p,p+rot*U*w*.85f,8,steel);
            Beam(p+rot*U*w*.85f,p+rot*U*w,7,pink);
            mesh.Triangle(p+rot*U*6,p+rot*(R*15+U*29),p+rot*U*w,chalk);
        }
    }

    void Spindle(Vector3 p,Quaternion q,float w,int i)
    {
        if(i%3==0)
        {
            // 両翼の太陽電池パネルと観測ユニット。
            Box(p,q,43,47,90,steel);
            Box(p,q,44,48,21,ice);
            for(int side=-1;side<=1;side+=2)
            {
                var wing=q*Quaternion.Euler(0,0,32*i);
                Beam(p,p+wing*R*side*w,6,chalk);
                for(int j=1;j<=4;j++)
                {
                    var tile=p+wing*R*side*w*(.21f+.16f*j);
                    Box(tile,wing,w*.15f,4,94,new Color32(56,67,177,Foliage));
                    Box(tile,wing,1,5,94,steel);
                }
            }
            return;
        }
        Cone(p-U*164,31,31,328,steel);
        for(int j=-1;j<=1;j++)
        {
            var a=p+U*j*105;
            Cone(a,47,44,24,dark);
            Cone(a+U*19,48,48,5,i%2==0?ice:gold);
            for(int k=0;k<6;k++)
            {
                var rot=q*Quaternion.Euler(0,60*k+j*25,0);
                var end=a+rot*F*w;
                Beam(a,end,7,steel);
                Box(end,rot,42,63,11,dark);
                for(int l=-2;l<=2;l++) Box(end+U*l*13,rot,43,1,12,teal);
            }
        }
    }
}
