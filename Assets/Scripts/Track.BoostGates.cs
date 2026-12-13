using UnityEngine;
using static AeroMesh;

public partial class Track
{
    public const float BoostRadius = 22f;
    public Gate[] BoostGates { get; private set; }

    public bool CrossedBoost(float from,float to,Vector2 previous,Vector2 current)
        => Crossed(BoostGates, BoostRadius, from, to, previous, current);

    // 空中の3か所に加え、全ての筒に1か所。入口から天井まで回る時間を取る。
    void BuildBoostGates()
    {
        var (firstOpen, secondOpen, lastOpen, angles) = CourseId switch
        {
            0 => (.313f, .561f, .882f, new[]{0, 90, -90}),
            1 => (.511f, .646f, .89f, new[]{-90, 180, 90}),
            NeonBayId => (.323f, .531f, .901f, new[]{90, -90}),
            JadeRiftId => (.218f, .463f, .886f, new[]{90, 180, -90}),
            HelixId => (.156f, .522f, .878f, new[]{-90, 180, 90}),
            TidalId => (.247f, .432f, .901f, new[]{90, 180}),
            _ => (.275f, .442f, .901f, new[]{180, -90, 0, 90})
        };
        BoostGates = new Gate[tubes.Count+3];
        for(int i=0;i<tubes.Count;i++)
        {
            var tube=tubes[i];
            float a=angles[i]*Mathf.Deg2Rad;
            var offset=new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*(TubeR-.54f);
            float s=Mathf.Lerp(tube.x,tube.y,angles[i]==180?.78f:.69f);
            // 短い筒でも入口直後のロールに余裕を残す。
            s=Mathf.Min(tube.y-122f,Mathf.Max(tube.x+525f,s));
            BoostGates[i]=new Gate(this,s,offset);
        }
        // 高度を取りに行くコースと、切り返しの内側を狙うコースの違いを作る。
        var (x,y) = CourseId switch {
            1 => (12,52), 2 => (-64,15), NeonBayId => (55,8),
            JadeRiftId => (30,-37), HelixId => (58,28), TidalId => (-43,-26),
            _ => (18,6)
        };
        BoostGates[tubes.Count]=new Gate(this,firstOpen,x,y);
        BoostGates[tubes.Count+1]=new Gate(this,secondOpen,-x,-y);
        BoostGates[tubes.Count+2]=new Gate(this,lastOpen,4,-24);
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
        var glow = new Color32(255,216,68,255);
        var shell = new Color32(49,33,53,180);
        // 筒では走行面と交わる位置までのアーチ。空中では中央を開けた二重の加速リング。
        const float r = BoostRadius;
        float trim = wall ? Mathf.Asin(r/(2*gate.offset.magnitude))*Mathf.Rad2Deg : 0;
        float end = wall ? 180-trim : 360;
        int steps = wall ? 24 : 48;
        mesh.Arc(shell,steps,trim,end,R(-2,r),R(-2,r+3.4f),R(1,r+4),R(3,r+2.6f),R(3,r),R(-2,r));
        mesh.Arc(glow,steps,trim,end,R(-2.15f,r+1.65f),R(-2.15f,r-.1f),R(3,r-.1f));
        mesh.Arc(Gold,steps,trim,end,R(5,r+1),R(6,r+2.5f),R(7,r+1));
        int parts=wall?4:10;
        for (int j=0; j<parts; j++)
        {
            float mid=Mathf.Lerp(trim,end,(j+.5f)/parts);
            mesh.Arc(Orange,5,mid-13,mid+13,R(-2.22f,r+2),R(-2.22f,r+3.4f),R(1,r+4.1f));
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
                mesh.Face(k==2?glow:Gold,Mark(a,l),Mark(b,h),Mark(b,h+7),Mark(a,l+7));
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
                    mesh.Face(k==0?glow:Gold,new Vector3(x,0,-2),new Vector3(x+side*6,half*11,0),
                        new Vector3(x+side*11,half*11,0),new Vector3(x+side*5,0,-2));
            }
        }
        mesh.Attach("Boost gate",transform);
    }
}
