using UnityEngine;
using static AeroMesh;

public partial class Track
{
    public const float RepairRadius = 20;
    public readonly struct Gate
    {
        public readonly float s;
        public readonly Vector2 offset;
        public readonly Vector3 world;
        public readonly int step, total;
        public readonly bool apex,super,arch;
        public readonly int chain;
        public float RollDegrees => Mathf.Atan2(offset.x,-offset.y)*Mathf.Rad2Deg;
        public Gate(Track track,float fraction,float x,float y)
            : this(track, track.Length * fraction, new Vector2(x,y)) { }

        public Gate(Track track,float distance,Vector2 location,int step=1,int total=1,bool apex=false,bool super=false,int chain=0,bool arch=false)
        {
            this.apex=apex; this.super=super; this.chain=chain; this.arch=arch;
            this.step=step; this.total=total;
            s = distance;
            offset = location;
            world = track.Point(s,offset.x,offset.y);
        }
    }
    public Gate[] Repairs { get; private set; }

    void BuildRepairs()
    {
        // 筒を出てからコース取りを変えられる区間に置く。最終ゲートはフィニッシュの約500～700m手前。
        Repairs = new[] {
            new Gate(this,CourseId==2?.234f:.28f,-25,11),
            new Gate(this,CourseId==2?.478f:.60f,31,CourseId==HighriseId?1:-14),
            new Gate(this,.934f,-8,CourseId==HighriseId?2:-5)
        };
        if(CourseId==Split)
            Repairs=new[]{new Gate(this,.279f,20,-16),new Gate(this,.514f,-22,5),new Gate(this,.934f,12,-8)};
        else if(CourseId==Night)
            Repairs=new[]{new Gate(this,.108f,20,1),new Gate(this,.237f,-18,-6),
                new Gate(this,.341f,-30,6),new Gate(this,.486f,24,2),
                new Gate(this,.653f,-8,6),new Gate(this,.799f,25,0),new Gate(this,.94f,2,-12)};
        else if(CourseId==Dunes)
            Repairs=new[]{new Gate(this,.205f,15,2),new Gate(this,.661f,-30,-29),new Gate(this,OasisAt,-15,-14)};
        else if(CourseId==Infinity)
            Repairs=new[]{WallGate(.266f,-92),WallGate(.516f,150),WallGate(.827f,-70)};
        else if(NewCircuit)
            for(int i=0;i<Repairs.Length;i++)
                Repairs[i]=new Gate(this,OpenStation(Repairs[i].s,avoidRepairs:false),Repairs[i].offset);
        foreach (var gate in Repairs)
        {
            Frame(gate.s,out _,out var f,out _,out var u);
            if(InTube(gate.s))
            {
                WallRepair(gate,f,u);
                continue;
            }
            var hoop = new AeroMesh { origin=gate.world, rotation=Quaternion.LookRotation(f,u) };
            var mint=new Color32(48,255,135,255);
            var dark=new Color32(7,62,65,180);
            float r = RepairRadius;
            hoop.Loft(dark,56,R(1,r),R(-1,r),R(-1,r+2.25f),R(1,r+2.25f),R(1,r));
            hoop.Loft(mint,56,R(.85f,r-.1f),R(-1.22f,r-.1f),R(-1.22f,r+1.22f));
            for(int k=0;k<8;k++)
            {
                float a=k*45;
                hoop.Arc(Ivory,7,a-18,a+18,R(-1.12f,r+1.32f),R(-1.12f,r+2.2f),R(-.5f,r+2.8f),R(1,r+2.6f));
                hoop.Arc(mint,3,a-3,a+3,R(-1.23f,r+1),R(-1.23f,r+3.7f),R(1,r+3.7f));
            }
            // 立体の発光十字をゲート上部に載せ、中央の通過空間を空ける。
            hoop.origin+=u*(r+9);
            hoop.Loft(dark,12,R(-.8f,0),R(-.8f,8.25f),R(.9f,8.25f),R(.9f,0));
            hoop.Loft(mint,24,R(-1,7.45f),R(-1,7.96f));
            for(int i=0;i<2;i++)
            {
                hoop.rotation=Quaternion.LookRotation(f,u)*Quaternion.Euler(0,0,90*i);
                float z=-1.63f-.02f*i;
                var a=new Vector3(-5.58f,-1.7f,z); var b=new Vector3(5.58f,-1.7f,z);
                var c=new Vector3(5.58f,1.7f,z); var d=new Vector3(-5.58f,1.7f,z);
                hoop.Face(mint,a,b,c,d);
                hoop.Face(mint,a,d,d+Vector3.forward,a+Vector3.forward);
                hoop.Face(mint,b,c,c+Vector3.forward,b+Vector3.forward);
            }
            hoop.Attach("Repair gate",transform);
        }
    }

    // 開口面をまたいだフレームだけ、前後の位置を補間する。通過権は機体同士で取り合わない。
    public bool CrossedRepair(float from,float to,Vector2 previous,Vector2 current)
        => Crossed(Repairs, RepairRadius, from, to, previous, current)>=0;

    // 加速・回復とも機体中心で判定するので、翼が縁にかかる分だけ描画半径に余裕を足す。
    const float GatePassMargin = 1.5f;

    int Crossed(Gate[] gates,float openingRadius,float from,float to,Vector2 previous,Vector2 current)
    {
        if (to<=from || gates==null || from<0) return -1;
        float radius = openingRadius + GatePassMargin;
        float lapStart = Mathf.Floor(from/Length)*Length;
        for(int i=0;i<gates.Length;i++)
        {
            var gate=gates[i];
            float plane = lapStart + gate.s;
            if (plane<=from || plane>to) continue;
            Vector2 delta = Vector2.Lerp(previous,current,(plane-from)/(to-from))-gate.offset;
            if (delta.sqrMagnitude <= radius*radius) return i;
        }
        return -1;
    }
}
