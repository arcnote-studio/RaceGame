using UnityEngine;
using static AeroMesh;

// 一対の独立推進器と中央のキャノピー。全機が外形メッシュを共有し塗装と噴射光を変える。
public sealed class Airframe
{
    static Mesh body, exhaust;
    readonly MeshRenderer hull;
    readonly MeshRenderer[] jets = new MeshRenderer[2];
    readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
    public Airframe(Transform ship)
    {
        if (body == null) body = Build();
        if (exhaust == null) exhaust = JetMesh();
        hull=Put(ship,body,RaceArt.Shell);
        for(int i=0;i<2;i++)
        {
            jets[i]=Put(ship,exhaust,RaceArt.Plume);
            jets[i].transform.localPosition = new Vector3(i==0 ? -1.94f : 1.94f,0,-1.65f);
        }
    }
    public void Paint(Color color)
    {
        paint.SetColor("_Tint",color);
        hull.SetPropertyBlock(paint);
        Color plume = new Color(.035f,.79f,1f);
        if (color.g>.6f && color.r>.5f) plume = new Color(1f,.59f,.055f);
        else if (color.b>.6f && color.r>.4f) plume = new Color(.63f,.22f,1f);
        paint.SetColor("_Tint",plume);
        foreach(var jet in jets) jet.SetPropertyBlock(paint);
    }
    public void Drive(float speed, bool boost)
    {
        float flicker = 1+Mathf.Sin(Time.time*43f)*.033f;
        float length=(1.54f+speed*2.1f+(boost?1.82f:0))*flicker;
        foreach(var jet in jets) jet.transform.localScale=new Vector3(1,1,length);
    }

    static Mesh JetMesh()
    {
        var b=new MeshBuilder();
        for(int k=0;k<2;k++)
        {
            Vector3 d=(k==0?Vector3.right:Vector3.up)*.88f;
            b.AddQuad(-d,-d*.76f-Vector3.forward,d*.76f-Vector3.forward,d,Vector3.up);
        }
        return RaceArt.Own(b.ToMesh("Ion stream"));
    }

    static Mesh Build()
    {
        var m = new AeroMesh();
        // 上面を絞り、尾部に向かって細くなる中央船体
        Section[] fuselage = {
            S(-2.58f,.024f,.032f,-.01f), S(-2.38f,.19f,.14f,.02f),
            S(-1.44f,.58f,.33f,.075f), S(-.78f,.96f,.47f,.065f),
            S(-.26f,1.08f,.51f,.06f),S(.84f,.91f,.5f,.06f),
            S(1.87f,.64f,.385f,.025f),S(2.84f,.29f,.21f,-.03f),
            S(3.36f,.022f,.035f,-.11f)
        };
        m.Arc(Pearl,22,0,180,fuselage);
        m.Arc(Ink,14,180,360,fuselage);
        m.Loft(Ink,28,S(-.91f,.06f,.02f,.41f),S(-.47f,.51f,.21f,.49f),S(.23f,.66f,.33f,.5f),S(.97f,.59f,.31f,.487f),S(1.83f,.23f,.135f,.34f),S(2.09f,.04f,.04f,.28f));
        m.Loft(Glass,32,S(-.77f,.055f,.04f,.5f),S(-.47f,.46f,.23f,.52f),S(.2f,.624f,.43f,.51f),S(.76f,.59f,.443f,.489f),S(1.16f,.468f,.323f,.467f),S(1.79f,.175f,.11f,.381f),S(1.94f,.01f,.02f,.36f));
        m.Loft(Steel,24,S(-.31f,.543f,.325f,.49f),S(-.27f,.552f,.333f,.49f));
        m.Loft(Ink,14,S(-2.57f,.03f,.04f),S(-2.1f,.145f,.094f,.2f),S(-1.17f,.184f,.125f,.383f),S(-.74f,.09f,.04f,.49f));
        m.Loft(Aqua,10,S(-2.41f,.026f,.028f,.115f),S(-2.03f,.057f,.045f,.28f),S(-1.28f,.063f,.055f,.435f),S(-1.02f,.021f,.024f,.478f));
        for(int sign=-1;sign<=1;sign+=2)
        {
            // 楔形のカラーラインと吸気口
            float Side(float angle) => sign==1 ? angle : 180-angle;
            m.Arc(Team,8,Side(14),Side(46),
                S(-2.49f,.119f,.089f,.02f),S(-1.45f,.606f,.35f,.075f),S(-.78f,.976f,.488f,.065f),
                S(-.25f,1.099f,.525f,.06f),S(.85f,.924f,.52f,.06f),S(2.75f,.33f,.235f,-.03f));
            m.Arc(Team,3,Side(54),Side(59),S(-1.71f,.478f,.31f,.074f),S(-.78f,.987f,.49f,.062f),S(-.26f,1.106f,.525f,.06f),S(.62f,.97f,.524f,.06f));
            m.Loft(Ink,12,S(-1.12f,.037f,.04f,.057f,.64f*sign),S(-.91f,.239f,.161f,.061f,.79f*sign),
                S(.014f,.232f,.216f,.05f,.961f*sign),S(.994f,.09f,.1f,.02f,.94f*sign));
            m.Loft(Aqua,10,S(-1.105f,.065f,.03f,.072f,.681f*sign),S(-.987f,.14f,.045f,.1f,.845f*sign));
            m.Loft(Steel,8,S(-.61f,.32f,.062f,-.08f,sign*1.18f),S(.21f,.56f,.147f,-.07f,sign*1.25f),S(.65f,.48f,.08f,-.07f,sign*1.32f));
            Pod(m,sign);
        }
        return m.Bake("Aero racer");
    }

    static void Pod(AeroMesh m, int side)
    {
        m.origin=new Vector3(side*1.94f,0,0);
        // 断面をずらして前に向かって内側へ収束させる
        var shell = new[] {
            S(-1.36f,.56f,.55f),S(-1.12f,.664f,.615f,.02f),S(-.53f,.714f,.644f,.064f),
            S(.19f,.66f,.595f,.092f),S(.91f,.556f,.46f,.089f,-side*.067f),
            S(1.65f,.361f,.307f,.05f,-side*.23f),S(2.31f,.078f,.096f,.015f,-side*.43f),
            S(2.46f,.015f,.013f,0,-side*.456f)};
        m.Arc(Pearl,22,-16,196,shell);
        m.Arc(Ink,15,196,344,shell);
        m.Arc(Team,9,side==1?0:141,side==1?39:180,
            S(-1.45f,.606f,.55f),S(-1.13f,.717f,.632f,.025f),S(-.54f,.755f,.67f,.069f),
            S(.28f,.701f,.61f,.088f),S(1.45f,.403f,.355f,.071f,-side*.177f));
        m.Arc(Team,4,side==1?87:76,side==1?104:93,
            S(-1.185f,.669f,.627f,.023f),S(-.53f,.738f,.665f,.067f),S(.19f,.668f,.603f,.095f),
            S(.91f,.565f,.469f,.092f,-side*.067f),S(1.94f,.29f,.24f,.034f,-side*.306f));
        m.Arc(Steel,19,0,180,S(-.91f,.689f,.641f,.042f),S(-.885f,.693f,.644f,.043f));
        // 小型の垂直フィン、ウイング端の灯火
        float x = .28f*side;
        m.Loft(Team,8,S(-1.02f,.033f,.13f,.83f,x*1.36f),S(-.91f,.058f,.366f,.905f,x*1.24f),
            S(-.7f,.066f,.4f,.881f,x*1.18f),S(.126f,.051f,.085f,.617f,x));
        m.Loft(Aqua,8,S(-1.026f,.035f,.067f,.82f,x*1.36f),S(-.994f,.052f,.094f,.86f,x*1.36f));
        // 同心円のノズル、放射状のタービン羽根、中心光
        m.Loft(Ink,36,R(-1.526f,.59f),R(-1.38f,.607f),R(-1.21f,.539f));
        m.Loft(Steel,36,R(-1.55f,.531f),R(-1.55f,.581f),R(-1.513f,.599f));
        m.Loft(Ink,36,R(-1.556f,.018f),R(-1.545f,.536f),R(-1.476f,.549f));
        for(int j=0;j<18;j++)
        {
            float a=j*20;
            m.Arc(Steel,2,a,a+8,R(-1.571f,.36f),R(-1.568f,.51f));
            m.Arc(Pearl,2,a,a+14,R(-1.56f,.545f),R(-1.56f,.573f));
        }
        m.Loft(Aqua,36,R(-1.58f,.339f),R(-1.58f,.376f));
        m.Loft(Glass,28,R(-1.592f,.12f),R(-1.585f,.341f));
        m.Loft(Aqua,28,R(-1.622f,.16f),R(-1.61f,.27f));
        m.Loft(White,28,R(-1.655f,0),R(-1.65f,.173f));
        m.origin=Vector3.zero;
    }
}
