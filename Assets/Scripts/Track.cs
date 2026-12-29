using System.Collections.Generic;
using UnityEngine;
using static AeroMesh;

// 空中を飛ぶコース。
// 中心線（なめらかな曲線）に沿って「飛べる空間」が続く。位置は
//   s = スタートから何m進んだか, x = 中心から左右のずれ, y = 中心から上下のずれ
// で表す。飛べる空間の断面は楕円で、チューブ区間では円（筒の中）、開けた区間では横長になる。
public partial class Track : MonoBehaviour
{

    // 飛べる範囲（楕円の半径）
    public const float OpenHalfW = 170f, OpenHalfH = 95f; // 開けた区間
    public const float TubeR = 49f;                      // チューブ区間（見た目の筒はこれより少し大きい）
    const float TubeVisualR = 49.5f;
    const float Blend = 400f * Pace;                            // 区間の切り替わりの長さ
    const float Funnel = 50f * Pace;                            // 入口の何m手前で筒の大きさになるか

    public float Length { get; private set; }
    // 飛行速度と中心線の縮尺を合わせる。筒の半径、機体やゲートの寸法は変えない。
    public const float Pace = 1.15f;
    public const float HScale = 1.28f * Pace;

    public const float LightSpacing = 105f;
    const float Step = 1f;
    Vector3[] pos, fwd, right, up;
    float[] curvH, curvV;
    int count;

    readonly List<Vector2> tubes = new List<Vector2>();

    // コースの形（x, 高さ, z）。高低差を大きくして、上下にも飛び回れるように。
    static readonly Vector3[] ControlPoints =
    {
        new Vector3(0, 60, -300),
        new Vector3(0, 62, 200),
        new Vector3(0, 75, 600),
        new Vector3(110, 115, 1000),
        new Vector3(420, 160, 1220),
        new Vector3(820, 150, 1160),
        new Vector3(1020, 95, 900),
        new Vector3(978, 45, 575),
        new Vector3(1110, 35, 300),
        new Vector3(1420, 65, 150),
        new Vector3(1570, 120, -200),
        new Vector3(1452, 178, -672),
        new Vector3(978, 149, -889),
        new Vector3(610, 90, -760),
        new Vector3(310, 50, -660),
        new Vector3(80, 55, -560),
    };

    // サンスパイアは左へ大きく上昇し、長い直線を下る。ポーラーアークは左右の切り返しと連続する筒。
    static readonly Vector3[] Sunspire =
    {
        new(0,75,-310), new(0,115,130), new(-110,491,520), new(-470,784,830),
        new(-980,752,910), new(-1390,463,740), new(-1550,112,385), new(-1390,55,15),
        new(-1030,58,-125), new(-880,87,-435), new(-1035,351,-850), new(-1000,691,-1250),
        new(-640,465,-1510), new(-230,149,-1420), new(-40,76,-1090), new(0,65,-710)
    };
    static readonly Vector3[] PolarArc =
    {
        new(0,94,-300), new(0,116,110), new(268,221,480), new(235,286,860),
        new(-175,202,1190), new(-130,82,1560), new(318,50,1770), new(706,121,1620),
        new(858,223,1250), new(1194,342,1007), new(1650,186,1238), new(1990,89,995),
        new(2040,84,610), new(1790,169,305), new(1420,267,195), new(1180,179,-70),
        new(1200,58,-510), new(949,70,-855), new(508,205,-960), new(141,180,-752)
    };

    public const int PolarId = 2, NeonBayId = 3, JadeRiftId = 4;

    // 港を横切り、高層街を縫って展望区まで上がり、再び水際へ降りる。
    static readonly Vector3[] NeonBay =
    {
        new(0,116,-350), new(0,106,104), new(65,119,503), new(569,137,628),
        new(811,198,1038), new(1306,178,1108), new(1664,111,846), new(1623,103,418),
        new(1210,122,122), new(1209,195,-274), new(1662,246,-641), new(1621,234,-1093),
        new(1200,148,-1350), new(735,104,-1210), new(255,156,-1130), new(12,138,-812)
    };

    // 川沿いの谷から尾根を越え、高い鞍部から長く降下。3本の筒は山腹を貫通。
    static readonly Vector3[] JadeRift =
    {
        new(0,154,-420), new(0,129,85), new(-150,199,545), new(-555,333,840),
        new(-1070,514,861), new(-1480,158,567), new(-1520,31,118), new(-1270,39,-290),
        new(-1300,122,-704), new(-1660,203,-1010), new(-1810,453,-1460), new(-1640,291,-1900),
        new(-1150,94,-2100), new(-730,176,-1930), new(-355,529,-1945), new(20,472,-1700),
        new(63,159,-1270), new(-28,153,-842)
    };

    // 旋回軸は昇降塔。上段ほど内側に巻き、下の周と十分な高低差を取る。
    public const int HelixId=5, TidalId=6;
    public const float SpindleX=470;

    static Vector3[] MakeHelix()
    {
        var line=new List<Vector3>{new(0,92,-930),new(0,101,-485)};
        for(int i=0;i<=28;i++)
        {
            float t=i/28f, a=t*4*Mathf.PI;
            float r=Mathf.SmoothStep(SpindleX,305,t);
            line.Add(new Vector3(SpindleX-r*Mathf.Cos(a),166+1190*t,r*Mathf.Sin(a)));
        }
        line.AddRange(new Vector3[]{
            new(156,1435,443), new(196,1460,902), new(532,1360,1255),
            new(1027,1000,1224), new(1367,596,901), new(1517,236,392),
            new(1532,86,-180), new(1404,100,-749), new(1079,114,-1250),
            new(545,186,-1498), new(139,148,-1341)
        });
        return line.ToArray();
    }

    // 海面近くを横切り、二つの岬を連続で切り返す。沖の尾根だけを大きく越える。
    static readonly Vector3[] Tidal =
    {
        new(0,56,-568), new(0,44,-116), new(194,76,245), new(536,116,515),
        new(621,72,908), new(462,49,1312), new(109,74,1506), new(-234,167,1372),
        new(-436,348,1047), new(-826,389,932), new(-1231,212,1102),
        new(-1591,72,1018), new(-1786,41,673), new(-1668,64,287),
        new(-1256,108,56), new(-1193,57,-303), new(-1517,50,-621),
        new(-1460,105,-990), new(-1138,192,-1272), new(-692,168,-1191),
        new(-302,73,-1180), new(-55,63,-963)
    };

    public const int CaveId=7, AbyssId=8;

    // 石柱の間を右、左と抜けて地下湖へ降り、奥の縦穴から再上昇する。
    static readonly Vector3[] EchoCave =
    {
        new(0,182,-504), new(0,152,-112), new(192,114,267), new(136,165,666),
        new(-241,237,921), new(-318,168,1314), new(45,71,1595), new(527,40,1510),
        new(864,70,1174), new(1218,136,1247), new(1560,257,1105),
        new(1596,435,675), new(1276,536,389), new(1198,428,16),
        new(1509,213,-317), new(1466,111,-737), new(1046,92,-894),
        new(695,151,-1229), new(246,235,-1181)
    };

    // 海底のガラス回廊は自由飛行。磁気チューブの判定は他コースと同じく tunnels の範囲だけ。
    static readonly Vector3[] Abyss =
    {
        new(0,104,-520), new(0,95,-37), new(-201,118,392), new(-192,251,843),
        new(215,299,1093), new(489,195,1452), new(375,67,1860),
        new(-134,39,2081), new(-689,104,1951), new(-899,168,1530),
        new(-1338,237,1467), new(-1719,193,1180), new(-1657,72,752),
        new(-1346,59,431), new(-1318,118,1), new(-1638,249,-403),
        new(-1518,311,-902), new(-1100,162,-1154), new(-679,53,-967), new(-268,60,-939)
    };

    public const int HighriseId=9, FoundryId=10;

    // 大通りの路面が標高0。二度の上昇で筒へ入り、最後は屋外のまま高架を飛び越える。
    static readonly Vector3[] Highrise =
    {
        new(0,18,-510), new(0,20,50), new(107,27,468), new(508,96,625),
        new(690,190,1000), new(610,95,1420), new(835,28,1770), new(1300,23,1810),
        new(1620,18,1500), new(1660,30,1010), new(2002,114,720), new(2407,158,631),
        new(2598,39,215), new(2370,21,-200), new(1920,29,-290), new(1580,146,-536),
        new(1491,41,-976), new(1140,19,-1260), new(690,22,-1180), new(254,26,-1101)
    };

    // 溶鉱炉を大きく回り込み、二度の切り返しと最終の長い冷却通路を通る。
    static readonly Vector3[] Foundry =
    {
        new(0,196,-540), new(0,147,20), new(-298,160,370), new(-760,262,441),
        new(-1001,364,850), new(-801,305,1260), new(-343,156,1386),
        new(-40,132,1768), new(438,213,1850), new(786,304,1510),
        new(777,195,1075), new(515,141,719), new(611,172,285),
        new(1037,265,153), new(1454,313,295), new(1881,283,116),
        new(1990,155,-352), new(1630,134,-697), new(1144,204,-719),
        new(726,277,-995), new(260,247,-962)
    };

    public const int StardockId=11, MeteorId=12;

    // 隕石帯。長い助走から斜めに帯を横切り、大きな弧を描いて下の層へ潜る。
    static Vector3[] MakeMeteor()
    {
        var points=new Vector3[72];
        for(int i=0;i<points.Length;i++)
        {
            float a=2*Mathf.PI*i/points.Length;
            float low=Mathf.Sin(a), high=Mathf.Sin(3*a);
            points[i]=new Vector3(-1940*(1-Mathf.Cos(a))+240*(1-Mathf.Cos(3*a)),
                380+138*(1-Mathf.Cos(2*a))+150*low*low*low-100*high*high*high,
                2370*low+240*Mathf.Sin(2*a));
        }
        return points;
    }

    // 両端は緩く切り返し、長辺は半径の大きな弧にする。射線の先に次の組が入る低い起伏。
    static Vector3[] MakeStardock()
    {
        var points=new Vector3[48];
        for(int i=0;i<points.Length;i++)
        {
            float a=2*Mathf.PI*i/points.Length;
            points[i]=new Vector3(1600*(1-Mathf.Cos(a))-200*(1-Mathf.Cos(3*a)),
                365+68*Mathf.Sin(2*a-.3f)-34*Mathf.Cos(3*a),1740*Mathf.Sin(a));
        }
        return points;
    }

    public sealed class Course
    {
        public readonly string name, description, music;
        public readonly Vector3[] path;
        public readonly float[] stations;
        public readonly Vector2[] tunnels;
        public Course(string name, string description, string music, Vector3[] path, float[] targets, params Vector2[] tunnels)
        {
            this.name = name;
            this.description = description;
            this.music = music;
            this.path = path;
            stations = targets;
            this.tunnels = tunnels;
        }
    }
    public static readonly Course[] Courses =
    {
        new("SKYLINE", "Straight triple boost", "Updraft", ControlPoints,
            new[]{.033f,.263f,.331f,.369f,.58f,.637f,.672f,.708f,.919f,.956f}, new Vector2(450f,1050f) * HScale, new Vector2(.42f,.52f), new Vector2(.76f,.84f)),
        new("SUNSPIRE", "Twin peaks, uphill gates", "Daybreak", Sunspire,
            new[]{.045f,.079f,.244f,.452f,.529f,.558f,.618f,.678f,.922f,.975f}, new Vector2(.114f,.184f), new Vector2(.316f,.396f), new Vector2(.734f,.855f)),
        new("POLAR ARC", "S-turns and four rolls", "Iceblink", PolarArc,
            new[]{.042f,.066f,.206f,.239f,.473f,.51f,.698f,.731f,.936f,.969f}, new Vector2(.093f,.177f), new Vector2(.315f,.405f),
            new Vector2(.55f,.643f), new Vector2(.767f,.878f)),
        new("NEON BAY", "Tight turns, low bridges", "NightShift", NeonBay,
            new[]{.044f,.074f,.106f,.251f,.414f,.501f,.578f,.627f,.777f,.855f}, new Vector2(.159f,.217f), new Vector2(.659f,.724f)),
        new("JADE RIFT", "Dive through the falls", "Cascade", JadeRift,
            new[]{.041f,.235f,.293f,.432f,.515f,.570f,.625f,.695f,.918f,.967f}, new Vector2(.113f,.185f), new Vector2(.336f,.399f),
            new Vector2(.778f,.845f)),
        new("HELIX", "Spiral up twice, then dive", "Apogee", MakeHelix(),
            new[]{.036f,.077f,.119f,.307f,.39f,.510f,.553f,.652f,.716f,.901f}, new Vector2(.204f,.257f),
            new Vector2(.417f,.465f),new Vector2(.782f,.848f)),
        new("TIDAL RUN", "Slalom and twin boosts", "Surfline", Tidal,
            new[]{.032f,.073f,.226f,.352f,.413f,.467f,.515f,.663f,.864f,.922f},new Vector2(.109f,.192f),new Vector2(.715f,.809f)),
        new("ECHO CAVE", "Caverns and a hidden lake", "Geode", EchoCave,
            new[]{.095f,.249f,.300f,.329f,.41f,.459f,.641f,.711f,.884f,.96f},new Vector2(.146f,.214f),
            new Vector2(.486f,.562f),new Vector2(.756f,.827f)),
        new("ABYSS", "Glass and magnetic tubes", "Undertow", Abyss,
            new[]{.098f,.249f,.345f,.422f,.509f,.543f,.627f,.884f,.915f,.954f},new Vector2(.145f,.211f),new Vector2(.665f,.744f)),
        new("HIGHRISE", "Low passes, over & under", "Crosswind", Highrise,
            new[]{.031f,.111f,.246f,.337f,.456f,.67f,.735f,.824f,.861f,.921f},new Vector2(.147f,.222f),new Vector2(.488f,.553f)),
        new("FOUNDRY", "Dodge moving heat vents", "Redline", Foundry,
            new[]{.029f,.105f,.237f,.292f,.313f,.452f,.625f,.673f,.89f,.912f},new Vector2(.133f,.202f),
            new Vector2(.477f,.543f),new Vector2(.78f,.85f)),
        new("STARDOCK", "Wide arcs, 24 targets", "Parallax", MakeStardock(),
            new[]{.036f,.111f,.258f,.306f,.357f,.438f,.512f,.566f,.616f,.775f,.861f,.959f},
            new Vector2(.148f,.211f),new Vector2(.651f,.719f)),
        new("METEOR", "Dodge meteors, chain 34 boosts", "Slingshot", MakeMeteor(),
            new[]{.064f,.102f,.163f,.291f,.367f,.395f,.440f,.486f,.539f,.566f,.650f,.784f,.865f,.943f},
            new Vector2(.18f,.239f),new Vector2(.686f,.745f)),
        Expansion("MIRAGE","Salt flats / long sightlines","HeatHaze",.145f,.660f,Round(
            new(0,65,0,0),new(0,65,3110,635),new(1740,145,3490,650),new(2120,60,2340,465),
            new(960,88,1580,535),new(1080,72,-1200,486),new(0,62,-1200,486))),
        Expansion("CORAL REEF","Island figure eight","Lagoon",.124f,.636f,Eight()),
        Expansion("SKY GARDEN","Vertical slalom","PetalRush",.185f,.676f,Round(
            new(0,280,0,0),new(0,610,1330,310),new(-1070,260,2110,294),new(-330,630,2970,252),
            new(970,345,2420,300),new(375,130,1350,274),new(1540,540,355,344),
            new(1380,190,-980,363),new(0,250,-1180,334))),
        Expansion("CARGO PORT","Harbour zigzag","CraneDance",.134f,.676f,Round(
            new(0,58,0,0),new(0,84,1050,218),new(-960,132,1050,193),new(-960,88,2080,201),
            new(-2010,166,2080,238),new(-2010,140,3070,262),new(1050,187,3070,354),
            new(1050,76,1570,217),new(1860,96,1570,205),new(1860,115,-970,268),new(0,62,-970,296))),
        Expansion("FLOODGATE","Move with the sluice gates","Spillway",.147f,.674f,Round(
            new(0,96,0,0),new(0,82,1500,280),new(980,175,2290,238),new(2580,270,2290,249),
            new(2580,247,1490,159),new(1150,118,1490,152),new(1150,80,540,203),
            new(2870,112,-350,227),new(2150,86,-1240,386),new(0,84,-1240,355))),
        Expansion("GLACIER PASS","Snowfield switchbacks","Whiteout",.092f,.665f,Round(
            new(0,189,0,0),new(0,330,1720,134),new(310,330,1720,134),new(310,470,-540,130),
            new(650,470,-540,130),new(650,648,1760,139),new(1010,648,1760,139),new(1010,367,-950,255),
            new(0,98,-950,280))),
        Expansion("DRAGON LIGHTS","Neon harbour / three lobes","LanternRun",.175f,.594f,Round(
            new(0,99,0,0),new(0,166,1150,340),new(920,243,1470,280),new(1590,126,757,260),
            new(850,88,-30,180),new(2220,196,40,305),new(2540,159,-1030,298),new(1590,108,-1570,385),
            new(730,138,-845,170),new(557,199,-2040,346),new(-660,93,-1930,284),
            new(-895,76,-980,321),new(0,97,-650,222))),
        Expansion("RUNWAY","Twin 180s / full throttle","Cleared",.113f,.622f,Round(
            new(0,72,0,0),new(0,74,2280,217),new(-515,84,2280,146),new(-515,84,2640,146),
            new(1130,91,2640,145),new(1130,91,2280,145),new(634,105,2280,190),
            new(634,76,-1410,211),new(1170,86,-1410,145),new(1170,86,-1770,145),
            new(-502,65,-1770,147),new(-502,65,-1410,147),new(0,73,-1410,211))),
        Expansion("ORBITAL CORE","Rotating station irises","Gyroscope",.160f,.579f,Round(
            new(0,213,0,0),new(0,224,2150,318),new(2590,390,2150,311),new(2590,170,-860,289),
            new(720,320,-860,199),new(720,500,1430,180),new(1870,500,1430,192),
            new(1870,590,-1470,234),new(0,219,-1470,312))),
        Expansion("CALDERA","Cross the lava arcs","Magma",.195f,.676f,Round(
            new(0,150,0,0),new(0,241,1400,330),new(890,428,2200,193),new(2200,237,1180,304),
            new(1120,212,788,199),new(2790,463,110,244),new(1790,189,-1630,247),
            new(910,280,-540,201),new(0,146,-1130,290))),
        Expansion("STORM EYE","Star turns / lightning","Fulminate",.166f,.622f,Star()),
        new("SPLIT FALLS","Twin canyon forks","Whitewater",Round(
            new(0,190,0,0),new(0,220,2930,330),new(780,330,3460,325),new(1690,244,2770,340),
            new(1690,257,-210,304),new(2360,170,-755,212),new(1140,144,-1390,405),
            new(0,192,-825,314)),new[]{.036f,.113f,.16f,.205f,.296f,.454f,.489f,.574f,.62f,.66f,.77f,.883f,.944f},
            new Vector2(.33f,.409f)),
        new("MASS DRIVER","Launch / super boost","Railburst",Round(
            new(0,142,0,0),new(0,150,3740,395),new(1120,571,5300,365),new(2780,231,5040,245),
            new(2780,139,3300,220),new(1510,117,3300,208),new(1510,121,2830,208),
            new(3090,299,2150,300),new(3120,180,-980,345),new(1980,120,-1460,225),
            new(1160,270,-720,318),new(0,126,-1000,337)),System.Array.Empty<float>(),
            new Vector2(.125f,.201f),new Vector2(.657f,.718f)),
        new("PRISM SEA","Crystal score run","Refraction",Round(
            new(0,113,0,0),new(0,113,1860,646),new(-770,161,2980,596),new(690,105,4090,760),
            new(2470,142,2820,683),new(1700,100,1240,728),new(2470,202,130,600),
            new(1330,124,-1210,592),new(0,104,-910,500)),
            // 宝石は左右一対で36組。リング・回復ゲートの前後とチューブの出入口を空ける。
            new[]{.042f,.068f,.090f,.113f,.135f,.157f,.178f,.201f,
                  .223f,.244f,.267f,.291f,.313f,.336f,.359f,.387f,
                  .518f,.547f,.569f,.590f,.613f,.636f,.660f,.684f,.713f,.737f,
                  .762f,.785f,.807f,.830f,.853f,.877f,.900f,.924f,.949f,.974f},
            new Vector2(.414f,.481f)),
        new("INFINITY TUBE","360 degree wall ride","Axial",Round(
            new(0,302,0,0),new(0,301,1430,486),new(-840,490,2400,497),new(390,666,3340,484),
            new(1970,393,2810,453),new(1010,275,1500,517),new(2370,480,870,481),
            new(1680,693,-980,496),new(0,314,-1240,508)),System.Array.Empty<float>(),new Vector2(.053f,.952f)),
        DesertCourse(),
        NightCourse()
    };
    public int CourseId { get; private set; }
    public Course Route => Courses[CourseId];
    // JADE RIFTの最初の2つの坑口。描画と通過演出で同じ基準位置を使う。
    internal const int FallCount = 2;
    internal float FallStation(int index) => tubes[index].x-40f;
    internal int FallPass(float progress)
    {
        if (CourseId!=JadeRiftId || progress<0) return -1;
        float s=Wrap(progress);
        for (int i=0;i<FallCount;i++)
        {
            float past=s-FallStation(i);
            if (past>=0 && past<48) return Mathf.FloorToInt(progress/Length)*FallCount+i;
        }
        return -1;
    }

    public void Build(int course = 0)
    {
        CourseId = course;
        var path = Route.path;
        var cp = new Vector3[path.Length];
        for (int i = 0; i < cp.Length; i++)
            cp[i] = new Vector3(path[i].x * HScale, path[i].y * Pace, path[i].z * HScale);
        floors.Clear();
        BuildSamples(cp);
        tubes.Clear();
        foreach (var t in Route.tunnels)
            tubes.Add(MasterCourse ? t*Length : NewCircuit ? PlaceTube(t*Length) : t.y > 1 ? t : t * Length);
        BuildFeatures();
        BuildMeteors();
        BuildMeshes();
        BuildRepairs();
        BuildBoostGates();
        PlaceHazards();
        PlaceTargets();
    }

    // ---------------- コースの形の計算 ----------------

    internal static Vector3 Centripetal(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t0 = 0f;
        float t1 = t0 + Mathf.Sqrt((p1 - p0).magnitude);
        float t2 = t1 + Mathf.Sqrt((p2 - p1).magnitude);
        float t3 = t2 + Mathf.Sqrt((p3 - p2).magnitude);
        float tt = Mathf.Lerp(t1, t2, t);
        Vector3 a1 = (t1 - tt) / (t1 - t0) * p0 + (tt - t0) / (t1 - t0) * p1;
        Vector3 a2 = (t2 - tt) / (t2 - t1) * p1 + (tt - t1) / (t2 - t1) * p2;
        Vector3 a3 = (t3 - tt) / (t3 - t2) * p2 + (tt - t2) / (t3 - t2) * p3;
        Vector3 b1 = (t2 - tt) / (t2 - t0) * a1 + (tt - t0) / (t2 - t0) * a2;
        Vector3 b2 = (t3 - tt) / (t3 - t1) * a2 + (tt - t1) / (t3 - t1) * a3;
        return (t2 - tt) / (t2 - t1) * b1 + (tt - t1) / (t2 - t1) * b2;
    }

    void BuildSamples(Vector3[] cp)
    {
        var dense = new List<Vector3>();
        int n = cp.Length;
        int Sub = cp.Length>50 ? 30 : 400;
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = cp[(i - 1 + n) % n], p1 = cp[i], p2 = cp[(i + 1) % n], p3 = cp[(i + 2) % n];
            for (int k = 0; k < Sub; k++) dense.Add(Centripetal(p0, p1, p2, p3, k / (float)Sub));
        }
        dense.Add(dense[0]);
        if(CourseId==Dunes) ShapeRidge(dense);

        var cum = new float[dense.Count];
        for (int i = 1; i < dense.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(dense[i - 1], dense[i]);
        float total = cum[dense.Count - 1];
        count = Mathf.RoundToInt(total / Step);
        Length = count * Step;
        float scale = total / Length;

        pos = new Vector3[count];
        int j = 0;
        for (int i = 0; i < count; i++)
        {
            float d = i * Step * scale;
            while (j < dense.Count - 2 && cum[j + 1] < d) j++;
            float t = Mathf.InverseLerp(cum[j], cum[j + 1], d);
            pos[i] = Vector3.Lerp(dense[j], dense[j + 1], t);
            // 夜間基地の低空だけ中心を上げる。幅が変化する高度65mまでに戻す。
            if(CourseId==Night)
                pos[i].y+=NightLift*Mathf.SmoothStep(0,1,Mathf.InverseLerp(65,50,pos[i].y));
        }

        fwd = new Vector3[count];
        right = new Vector3[count];
        up = new Vector3[count];
        var heading = new float[count];
        var elev = new float[count];
        for (int i = 0; i < count; i++)
        {
            fwd[i] = (pos[(i + 1) % count] - pos[(i - 1 + count) % count]).normalized;
            heading[i] = Mathf.Atan2(fwd[i].x, fwd[i].z);
            elev[i] = Mathf.Asin(Mathf.Clamp(fwd[i].y, -1f, 1f));
            right[i] = Vector3.Cross(Vector3.up, fwd[i]).normalized;
            up[i] = Vector3.Cross(fwd[i], right[i]).normalized;
        }
        curvH = Smooth(i => Mathf.DeltaAngle(heading[(i - 2 + count) % count] * Mathf.Rad2Deg, heading[(i + 2) % count] * Mathf.Rad2Deg) * Mathf.Deg2Rad / (4f * Step));
        curvV = Smooth(i => (elev[(i + 2) % count] - elev[(i - 2 + count) % count]) / (4f * Step));

        float maxK = 0f;
        for (int i = 0; i < count; i++) maxK = Mathf.Max(maxK, Mathf.Abs(curvH[i]), Mathf.Abs(curvV[i]));
        Debug.Log($"[Track] length={Length:0}m  tightest radius={1f / Mathf.Max(maxK, 1e-5f):0}m");
    }

    float[] Smooth(System.Func<int, float> raw)
    {
        var r = new float[count];
        for (int i = 0; i < count; i++) r[i] = raw(i);
        var o = new float[count];
        const int Win = 25;
        for (int i = 0; i < count; i++)
        {
            float sum = 0f;
            for (int k = -Win; k <= Win; k++) sum += r[(i + k + count) % count];
            o[i] = sum / (2 * Win + 1);
        }
        return o;
    }

    public float Wrap(float s)
    {
        s %= Length;
        if (s < 0) s += Length;
        return s;
    }

    public void Frame(float s, out Vector3 p, out Vector3 f, out Vector3 r, out Vector3 u)
    {
        s = Wrap(s);
        float fi = s / Step;
        int i = Mathf.FloorToInt(fi) % count;
        int i2 = (i + 1) % count;
        float t = fi - Mathf.Floor(fi);
        p = Vector3.Lerp(pos[i], pos[i2], t);
        f = Vector3.Lerp(fwd[i], fwd[i2], t).normalized;
        r = Vector3.Lerp(right[i], right[i2], t).normalized;
        u = Vector3.Lerp(up[i], up[i2], t).normalized;
    }

    // コース上の点 (s, x, y) を世界の座標に
    public Vector3 Point(float s, float x, float y)
    {
        Frame(s, out var p, out _, out var r, out var u);
        return p + r * x + u * y;
    }

    // 左右の曲がり具合（正なら右カーブ）と、上下の曲がり具合（正なら上向きに曲がる）
    public float CurvatureH(float s) => curvH[Mathf.FloorToInt(Wrap(s) / Step) % count];
    public float CurvatureV(float s) => curvV[Mathf.FloorToInt(Wrap(s) / Step) % count];

    // チューブらしさ（1=チューブの中, 0=開けた区間）
    public float TubeAmount(float s)
    {
        s = Wrap(s);
        float best = 0f;
        foreach (var t in tubes)
        {
            float d;
            // チューブの入口の少し手前で、飛べる範囲が筒の大きさまで狭まり終わるようにする（漏斗）
            float a0 = t.x - Funnel, a1 = t.y + Funnel;
            if (s >= a0 && s <= a1) d = 0f;
            else d = Mathf.Min(Mathf.Min(Mathf.Abs(s-a0), Mathf.Abs(s-a1)), Mathf.Min(Mathf.Abs(s+Length-a0), Mathf.Abs(s-Length-a1)));
            best = Mathf.Max(best, 1f - Mathf.Clamp01(d / Blend));
        }
        return Mathf.SmoothStep(0f, 1f, best);
    }

    public bool InTube(float s, float margin = 0f)
    {
        s = Wrap(s);
        foreach (var t in tubes)
            if (s >= t.x - margin && s < t.y + margin) return true;
        return false;
    }

    // 進路の矢印が指す距離。入口手前では必ず開口部へ誘導する。
    public float GuideDistance(float s, float speed)
    {
        float look = Mathf.Clamp(speed * 1.55f, 165f * Pace, 315f * Pace);
        // 折り返しで次の直線の反対側へ矢印が飛ばないよう、方向の変化を約65度に抑える。
        float turn=0;
        for(float d=0;d<look;d+=28)
        {
            turn+=28*Mathf.Abs(CurvatureH(s+d));
            if(turn>1.13f) { look=Mathf.Max(98,d); break; }
        }
        foreach (var t in tubes) look = Mathf.Min(look, Wrap(t.x - s));
        return look;
    }

    // 飛べる範囲（楕円の半径）
    public Vector2 Bounds2D(float s)
    {
        float t = TubeAmount(s);
        float width=OpenHalfW, height=OpenHalfH;
        float a=Wrap(s)/Length;
        // 絞り込みは区間の前後で滑らかに戻す。誘導灯、機体とCPUは同じ断面を使う。
        switch(CourseId)
        {
            case Split:
                width=149; height=105;
                if(ForkAt(s,out var fork))
                {
                    if(fork.vertical) height+=fork.Span;
                    else width+=fork.Span;
                }
                break;
            case Driver: width=104; height=88; break;
            case Prism: width=133; height=87; break;
            case Infinity: width=124; height=82; break;
            case Night:
                float heightAGL=pos[Mathf.FloorToInt(Wrap(s)/Step)%count].y;
                width=86+28*Mathf.InverseLerp(65,270,heightAGL);
                height=Mathf.Min(104,heightAGL-8);
                break;
            case Dunes: width=95+36*Section(a,.57f,.804f); height=DuneHalfHeight(a); break;
            case Mirage: width=145; break;
            case Coral: width=125; break;
            case Garden: width=101; height=116; break;
            case Port: case Dragon: width=95; height=79; break;
            case Dam: case Core: width=94; height=77; break;
            case Glacier: case Runway: width=79; height=72; break;
            case Caldera: case Storm: width=113; height=93; break;
            case 1: width-=62*Section(a,.17f,.38f); height+=27*Section(a,.36f,.63f); break;
            case PolarId: width-=72*Mathf.Max(Section(a,.17f,.33f),Section(a,.4f,.56f)); break;
            case NeonBayId:
                width-=82*Mathf.Max(Section(a,.01f,.18f),Section(a,.36f,.68f));
                height-=24*Section(a,.36f,.68f); break;
            case JadeRiftId:
                width-=61*Section(a,.20f,.34f);
                height-=29*Section(a,.246f,.343f); break;
            case HelixId:
                width-=Mathf.Lerp(46,79,Mathf.SmoothStep(0,1,(a-.14f)/.34f))*Section(a,.07f,.53f); break;
            case TidalId:
                height-=34*Mathf.Max(Section(a,.01f,.27f),Section(a,.54f,.78f));
                width-=72*Section(a,.52f,.77f); break;
            case CaveId:
                width=118-38*Mathf.Max(Section(a,.062f,.208f),Section(a,.562f,.72f));
                height=85-25*Section(a,.234f,.376f)+28*Section(a,.378f,.49f); break;
            case AbyssId:
                width=131-28*Section(a,.425f,.584f);
                height=101+21*Section(a,.245f,.357f); break;
            case HighriseId:
                // 街路では下限を路面から7m上に保つ。高架上では縦に広げて自由飛行。
                float altitude=pos[Mathf.FloorToInt(Wrap(s)/Step)%count].y;
                width=81+18*Mathf.InverseLerp(34,102,altitude)
                    -9*Mathf.Max(Section(a,.285f,.373f),Mathf.Max(Section(a,.583f,.695f),Section(a,.842f,.965f)));
                height=Mathf.Min(64,altitude-7);
                break;
            case FoundryId:
                width=109; height=91; break;
            case MeteorId:
                width=133; height=97; break;
            case StardockId:
                width=145; height=88; break;
        }
        return new Vector2(Mathf.Lerp(width,TubeR,t),Mathf.Lerp(height,TubeR,t));
    }

    static float Section(float t,float start,float end)
        => Mathf.SmoothStep(0,1,Mathf.Min(t-start,end-t)/.042f);

    // 飛べる範囲の形。開けた区間はほぼ四角（角の丸い長方形）、チューブは円。
    // 返す値が大きいほど四角に近い（2なら楕円）
    public float BoundsPower(float s) => CourseId==AbyssId ? 2f :
        Mathf.Lerp(CourseId==CaveId?3.2f:8f,2f,TubeAmount(s));

    // 位置 (x, y) が範囲のどれくらい外か（1以下なら内側）
    public static float BoundsRatio(Vector2 p, Vector2 bd, float pw)
    {
        float qx = Mathf.Abs(p.x) / bd.x, qy = Mathf.Abs(p.y) / bd.y;
        return Mathf.Pow(Mathf.Pow(qx, pw) + Mathf.Pow(qy, pw), 1f / pw);
    }

    // 範囲の縁での外向きの向き
    public static Vector2 BoundsNormal(Vector2 p, Vector2 bd, float pw)
    {
        float qx = Mathf.Abs(p.x) / bd.x, qy = Mathf.Abs(p.y) / bd.y;
        return new Vector2(Mathf.Sign(p.x) * Mathf.Pow(qx, pw - 1f) / bd.x, Mathf.Sign(p.y) * Mathf.Pow(qy, pw - 1f) / bd.y).normalized;
    }

    public Bounds GetBounds()
    {
        var b = new Bounds(pos[0], Vector3.zero);
        foreach (var p in pos) b.Encapsulate(p);
        return b;
    }

    public float DistanceToTrackXZ(Vector3 q)
    {
        float best = float.MaxValue;
        for (int i = 0; i < count; i += 10)
        {
            float dx = pos[i].x - q.x, dz = pos[i].z - q.z;
            float d = dx * dx + dz * dz;
            if (d < best) best = d;
        }
        return Mathf.Sqrt(best);
    }

    // 筒に入る直前の短い範囲だけ、内壁へ滑らかに移る。出口に余分な吸着区間を作らない。
    public float RideWeight(float s)
    {
        s=Wrap(s);
        foreach(var t in tubes)
            if(s>=t.x-135f*Pace && s<t.y)
                return Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(t.x-135f*Pace,t.x,s));
        return 0;
    }

    void BuildMeshes()
    {
        foreach (var tube in tubes)
        {
            // 長い筒は視錐台の外を描画しないよう、短いメッシュに分ける。
            if(CourseId==Infinity)
                for(float s=tube.x;s<tube.y;s+=375) TubeShell(s,Mathf.Min(s+375,tube.y),tube.x);
            else TubeShell(tube.x,tube.y,tube.x);
            Portal(tube.x,1);
            Portal(tube.y,-1);
        }
        // コースの外縁だけをマークする。下に板を敷かない。
        for(float s=0;s<Length;s+=4*LightSpacing)
        {
            var lights = new AeroMesh();
            for(int i=0;i<4;i++)
            {
                float z=s+i*LightSpacing;
                if(z>=Length || InTube(z,65)) continue;
                if(CourseId==Dunes && (Approach(z-105,270,out _)!=null || (Overlook(z)>.45f && i%2==1))) continue;
                Frame(z,out var p,out var f,out var r,out var u);
                Vector2 bounds=Bounds2D(z);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    // 街路では歩道の照明が誘導灯を兼ねる。上空の灯具も翼の外に配置。
                    if(CourseId==HighriseId && bounds.y<34) continue;
                    float edge=CourseId is HighriseId or Dunes or Night ? bounds.x+9 : bounds.x*.9f;
                    lights.rotation=Quaternion.LookRotation(u,f);
                    lights.origin=p+r*(sign*edge);
                    lights.Loft(Navy,6,R(-21,.12f),R(-13,1.6f),R(12,1.6f),R(21,.12f));
                    lights.Loft(Ivory,6,R(-15,1.55f),R(-7,1.82f),R(6,1.82f),R(15,1.53f));
                    lights.Loft(Aqua,6,R(-6,1.96f),R(6,1.96f));
                    lights.Loft(Orange,6,R(8,1.9f),R(12,1.9f));
                }
            }
            if(!lights.Empty) lights.Attach("Lane lights",transform);
        }
        for(int i=0;i<GameBootstrap.CpPerLap;i++)
        {
            float s=i*Length/GameBootstrap.CpPerLap;
            Checkpoint(s,i==0);
            // 同じ計測面の上段にも枠だけを描く。チェックポイントの数は増やさない。
            if(CourseId==Night && RoofAt(s,out var roof) && roof.Split(s))
                Checkpoint(s,false,Hangar.Cruise);
        }
    }

    void Checkpoint(float s,bool finish,float height=0)
    {
        var gate=new AeroMesh();
        Frame(s,out gate.origin,out var f,out _,out var u);
        gate.origin+=height*u;
        gate.rotation=Quaternion.LookRotation(f,u);
        var bd=Bounds2D(s);
        if(height>0) bd.y=32;
        bool round=InTube(s);
        float w=bd.x*(round ? .997f : 1.04f), h=bd.y*(round ? .997f : 1.08f);
        for(int j=0;j<4;j++)
        {
            float mid=j*90;
            gate.Arc(Navy,18,mid-24,mid+24,S(-1,w,h),S(-1,w+3,h+3),S(1,w+3,h+3));
            gate.Arc(finish?White:Gold,18,mid-23,mid+23,S(-1.2f,w,h),S(-1.2f,w+1.4f,h+1.4f));
            if(finish)
                for(int k=-9;k<9;k++)
                    gate.Arc((k&1)==0?Ink:Ivory,2,mid+k*2.5f,mid+(k+1)*2.5f,S(-1.3f,w+1.5f,h+1.5f),S(-1.3f,w+4.3f,h+4.3f));
        }
        gate.Attach(finish ? "Finish" : "Scoring gate",transform);
    }

    static Shader warmedTube;

    void TubeShell(float begin,float end,float origin)
    {
        const int segments=48;
        int length=Mathf.CeilToInt((end-begin)/5f);
        var b=new MeshBuilder();
        for(int i=0;i<=length;i++)
        {
            float s=Mathf.Lerp(begin,end,i/(float)length);
            Frame(s,out var p,out _,out var right,out var up);
            for(int j=0;j<=segments;j++)
            {
                float a=j*Mathf.PI*2/segments;
                Vector3 dir=right*Mathf.Cos(a)+up*Mathf.Sin(a);
                b.verts.Add(p+dir*TubeVisualR);
                b.normals.Add(-dir);
                b.uvs.Add(new Vector2(j/(float)segments,s-origin));
                if(j==0 || i==0) continue;
                int v=b.verts.Count-1, prev=v-segments-1;
                b.tris.Add(prev-1); b.tris.Add(v-1); b.tris.Add(v);
                b.tris.Add(prev-1); b.tris.Add(v); b.tris.Add(prev);
            }
        }
        var mesh=RaceArt.Own(b.ToMesh("Magnetic tube"));
        // 早めにスキップすると「3」のフレームで初めて筒が視野に入る。
        // このシェーダーだけ、実際の頂点レイアウトでコースの準備中にコンパイルする。
        var shader=RaceArt.Tube.shader;
        if (warmedTube!=shader && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            UnityEngine.Experimental.Rendering.ShaderWarmup.WarmupShader(shader,
                new UnityEngine.Experimental.Rendering.ShaderWarmupSetup { vdecl=mesh.GetVertexAttributes() });
            warmedTube=shader;
        }
        AeroMesh.Put(transform,mesh,RaceArt.Tube);
    }

    void Portal(float s,int direction)
    {
        var lip=new AeroMesh();
        Frame(s,out lip.origin,out var f,out _,out var u);
        lip.rotation=Quaternion.LookRotation(f*direction,u);
        float radius=TubeVisualR;
        lip.Loft(Navy,96,R(-.3f,radius-.18f),R(-.3f,55.4f),R(3,55.9f),R(7,51),R(7,radius));
        for(int j=0;j<24;j++)
        {
            float a=j*15;
            lip.Arc(j%4==0?Orange:Ivory,5,a+.24f,a+14.76f,
                R(-.4f,51.2f),R(-1.36f,52.1f),R(-1.38f,54.9f),R(-.31f,56),R(2.31f,56));
            lip.Arc(Aqua,5,a+1.4f,a+13.6f,R(-.65f,49.72f),R(-.76f,50.74f));
            lip.Arc(Navy,3,a+3,a+11,R(-1.41f,54.52f),R(-1.41f,54.79f));
        }
        lip.Attach("Portal",transform);
    }
}
