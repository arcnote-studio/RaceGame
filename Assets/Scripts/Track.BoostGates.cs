using UnityEngine;
using static AeroMesh;

public partial class Track
{
    public const float BoostRadius = 22f;
    // 機体中心で判定するため、翼が縁にかかる分だけ通過判定を広げる。描画は従来の半径のまま。
    const float BoostPassRadius = BoostRadius + 1.5f;
    public Gate[] BoostGates { get; private set; }

    public int CrossedBoostIndex(float from,float to,Vector2 previous,Vector2 current)
        => Crossed(BoostGates, BoostPassRadius, from, to, previous, current);

    // 先頭は各磁気チューブの内壁。その後に、自由飛行のリングを進行順で格納する。
    void BuildBoostGates()
    {
        if(MasterCourse) { BuildMasterBoosts(); return; }
        int[] angles=CourseId switch
        {
            0 => new[]{0, 90, -90}, 1 => new[]{-90, 180, 90},
            NeonBayId => new[]{90,-90}, JadeRiftId => new[]{90,180,-90},
            HelixId => new[]{-90,180,90}, TidalId => new[]{90,180},
            CaveId => new[]{90,-90,180}, AbyssId => new[]{180,90},
            HighriseId => new[]{-90,90}, FoundryId => new[]{180,-90,90},
            StardockId => new[]{90,180}, MeteorId => new[]{-90,90},
            _ => new[]{180,-90,0,90}
        };
        var gates=new System.Collections.Generic.List<Gate>(tubes.Count+6);
        for(int i=0;i<tubes.Count;i++)
        {
            var tube=tubes[i];
            float a=angles[i]*Mathf.Deg2Rad;
            var offset=new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*(TubeR-.54f);
            float s=Mathf.Lerp(tube.x,tube.y,angles[i]==180?.78f:.69f);
            s=Mathf.Min(tube.y-122f,Mathf.Max(tube.x+525f,s));
            gates.Add(new Gate(this,s,offset));
        }

        // 連続通過で速度が上がっても追えるよう、間隔はコース長に依存しない固定距離。
        void Single(float at,float x,float y) => gates.Add(new Gate(this,at,x,y));
        void Series(float at,float spacing,params Vector2[] line)
        {
            for(int i=0;i<line.Length;i++)
                gates.Add(new Gate(this,at*Length+i*spacing,line[i],i+1,line.Length));
        }
        switch(CourseId)
        {
            case 0:
                Series(.197f,216,new(0,-8),new(0,-6),new(0,-4));
                Single(.561f,-18,-6); Single(.882f,4,-24); break;
            case 1:
                Single(.511f,12,19);
                Series(.646f,227,new(-12,26),new(-8,41),new(-2,52));
                Single(.89f,4,-24); break;
            case 2:
                Series(.262f,218,new(18,8),new(2,6),new(-13,4));
                Single(.442f,52,-15); Single(.901f,4,-24); break;
            case NeonBayId:
                Series(.305f,228,new(38,8),new(20,6));
                Single(.531f,-50,-8); Single(.901f,4,-24); break;
            case JadeRiftId:
                Single(.218f,30,-37); Series(.455f,215,new(-25,-11),new(-15,-29));
                Single(.886f,4,-24); break;
            case HelixId:
                Single(.156f,58,28); Single(.522f,-58,-28);
                Series(.673f,236,new(26,-2),new(24,-16),new(19,-28)); break;
            case TidalId:
                Series(.239f,213,new(-41,-24),new(-21,-26));
                Single(.432f,43,26); Single(.901f,4,-24); break;
            case CaveId:
                Series(.039f,214,new(14,-4),new(21,0));
                Series(.355f,224,new(-31,0),new(-22,9),new(-9,18));
                Single(.878f,31,-18); break;
            case AbyssId:
                Series(.035f,219,new(0,-5),new(0,-6),new(-6,-5));
                Single(.454f,-32,22); Series(.82f,230,new(27,8),new(11,-5)); break;
            case HighriseId:
                Single(.112f,-24,12); Series(.31f,219,new(-22,6),new(-6,7));
                Single(.707f,18,-18); Single(.892f,-18,6); break;
            case FoundryId:
                Series(.232f,218,new(18,4),new(14,0),new(10,-4));
                Single(.645f,-38,0); Single(.9f,15,-7); break;
            case MeteorId:
                // 長い直線・緩い弧ごとにラインを変える。入口の前と出口のロール中は空けておく。
                Series(.022f,233,new(0,-33),new(0,-32),new(0,-28),new(0,-20));
                Series(.112f,222,new(32,11),new(29,10),new(23,6));
                Series(.303f,229,new(-29,11),new(-25,12),new(-22,12),new(-17,12));
                Series(.405f,225,new(9,-26),new(8,-23),new(5,-16));
                Series(.496f,232,new(27,10),new(24,8),new(20,4),new(18,1));
                Series(.617f,221,new(-23,-14),new(-19,-14),new(-16,-13));
                Series(.795f,234,new(0,30),new(0,29),new(-4,24),new(-8,20));
                Series(.878f,229,new(-29,-3),new(-27,-5),new(-24,-8));
                Series(.951f,235,new(8,-9),new(5,-8),new(2,-5),new(0,-4)); break;
            case StardockId:
                Series(.069f,224,new(-26,-14),new(-22,-12));
                Single(.321f,24,7); Single(.548f,-21,10);
                Series(.802f,225,new(28,14),new(24,10),new(20,6)); break;
        }
        if(NewCircuit)
        {
            // 新コースもチューブ外に連続ゲートを持つ。急旋回直前には連鎖を置かない。
            float line=OpenStation(Length*.407f,225);
            Series(line/Length,225,new(0,6),new(10,2));
            foreach(float f in new[]{.057f,.555f,.839f})
            {
                float at=OpenStation(f*Length);
                if(gates.Exists(g=>Mathf.Abs(g.s-at)<140)) continue;
                gates.Add(new Gate(this,at,new Vector2(f<.6f?-29:29,-4)));
            }
        }
        AddApexGates(gates);
        BoostGates=gates.ToArray();
        foreach (var gate in BoostGates) BuildBoostGate(gate);
    }

    void BuildBoostGate(Gate gate)
    {
        bool wall = InTube(gate.s);
        Frame(gate.s,out _,out var f,out _,out var up);
        float roll = wall ? gate.RollDegrees*Mathf.Deg2Rad : 0;
        var mesh = new AeroMesh {
            origin=gate.world,
            rotation=Quaternion.LookRotation(f,up)*Quaternion.AngleAxis(roll*Mathf.Rad2Deg,Vector3.forward)
        };
        var glow = gate.super ? new Color32(255,56,67,255) : new Color32(255,216,68,255);
        var trimColor=gate.super ? White : Gold;
        var shell = new Color32(49,33,53,180);
        // 筒では走行面と交わる位置までのアーチ。空中では中央を開けた二重の加速リング。
        const float r = BoostRadius;
        float trim = wall ? Mathf.Asin(r/(2*gate.offset.magnitude))*Mathf.Rad2Deg : 0;
        float end = wall ? 180-trim : 360;
        int steps = wall ? 24 : 48;
        mesh.Arc(shell,steps,trim,end,R(-2,r),R(-2,r+3.4f),R(1,r+4),R(3,r+2.6f),R(3,r),R(-2,r));
        mesh.Arc(glow,steps,trim,end,R(-2.15f,r+1.65f),R(-2.15f,r-.1f),R(3,r-.1f));
        mesh.Arc(trimColor,steps,trim,end,R(5,r+1),R(6,r+2.5f),R(7,r+1));
        int parts=wall?4:10;
        for (int j=0; j<parts; j++)
        {
            float mid=Mathf.Lerp(trim,end,(j+.5f)/parts);
            mesh.Arc(gate.super?White:Orange,5,mid-13,mid+13,R(-2.22f,r+2),R(-2.22f,r+3.4f),R(1,r+4.1f));
            mesh.Arc(Ivory,2,mid-2,mid+2,R(-2.35f,r+2),R(-2.35f,r+3.8f),R(2,r+4.3f));
        }

        if (wall)
        {
            // 壁に沿う三連の山形。カーブの内側でも筒の外へ埋まらないように各点を投影。
            mesh.origin=Vector3.zero;
            mesh.rotation=Quaternion.identity;
            Vector3 Mark(float x,float z)
            {
                float rad=roll+x/TubeR;
                return Point(gate.s+z, Mathf.Sin(rad)*(TubeR-.34f), -Mathf.Cos(rad)*(TubeR-.34f));
            }
            for (int k=0;k<3;k++)
            for (int j=-5;j<5;j++)
            {
                float a=j*3.5f,b=a+3.5f,z=-53+k*17;
                float l=z-Mathf.Abs(a)*.48f, h=z-Mathf.Abs(b)*.48f;
                mesh.Face(k==2?glow:trimColor,Mark(a,l),Mark(b,h),Mark(b,h+7),Mark(a,l+7));
                mesh.Face(Ivory,Mark(a,l+7),Mark(b,h+7),Mark(b,h+8),Mark(a,l+8));
            }
        }
        else
        {
            // 両側の翼を内向きに揃え、加速ゲートの通過位置を示す。
            foreach (int side in new[]{-1,1})
            for (int k=0;k<2;k++)
            {
                float x=side*(r+5+k*7);
                foreach (int half in new[]{-1,1})
                    mesh.Face(k==0?glow:trimColor,new Vector3(x,0,-2),new Vector3(x+side*6,half*11,0),
                        new Vector3(x+side*11,half*11,0),new Vector3(x+side*5,0,-2));
            }
        }
        // 内側のゲートは金の輪と二重の白い縁。ブレーキを離すまで加速を予約できる。
        if(gate.super)
        {
            mesh.origin=gate.world;
            mesh.rotation=Quaternion.LookRotation(f,up)*Quaternion.AngleAxis(gate.RollDegrees,Vector3.forward);
            if (!wall) mesh.rotation=Quaternion.LookRotation(f,up);
            for(int j=0;j<3;j++)
            {
                float z=-7-j*6, ring=r+4+j*2;
                mesh.Arc(j==1?White:glow,steps,wall?21:0,wall?159:360,R(z,ring),R(z,ring+1.6f),R(z+2,ring));
            }
        }
        if(gate.apex)
        {
            mesh.Arc(Ivory,48,0,360,R(-2.6f,r+5.5f),R(-2.6f,r+7),R(1,r+6));
            mesh.Arc(glow,48,0,360,R(-2.7f,r+7),R(-2.7f,r+8),R(1,r+7));
        }
        mesh.Attach("Boost gate",transform);
    }
}
