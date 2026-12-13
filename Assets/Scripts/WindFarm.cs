using System.Collections.Generic;
using UnityEngine;
using static AeroMesh;
using static LandscapeBatch;

// TIDAL RUN の洋上風力発電所。動くのはローターだけ。風車の羽根を含めて飛行空間を確保する。
public sealed class WindFarm : MonoBehaviour
{
    readonly List<Transform> rotors=new List<Transform>();

    public static void Build(Track track,Transform parent)
    {
        var farm=parent.gameObject.AddComponent<WindFarm>();
        var land=new LandscapeBatch(track,parent);
        var random=new System.Random(892);
        float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());
        var used=new List<(Vector3 p,float size)>();
        bool Clear(Vector3 p,float size)
        {
            if(track.DistanceToTrackXZ(p)<size+205) return false;
            foreach(var q in used) if((p-q.p).sqrMagnitude<(size+q.size)*(size+q.size)) return false;
            used.Add((p,size));
            return true;
        }
        for(int k=0;k<28;k++)
        {
            float s=track.Length*(k+.7f)/28;
            for(int side=-1;side<=1;side+=2)
            {
                bool blades=(k+(side>0 ? 0:1))%4<2;
                var p=track.Point(s,side*(blades?341:Range(415,535)),0);
                p.y=Sea;
                if(blades && Clear(p,118)) farm.Turbine(p,Range(167,275),k);
                if(!blades)
                {
                    float r=Range(98,166);
                    if(Clear(p,r*1.22f)) Island(land,p,r,Range(124,343),k+side);
                }
                // 遠景と海面すれすれの岩礁。島の周囲に白波の帯を残す。
                var outer=track.Point(s,side*Range(781,1114),0);
                outer.y=Sea;
                float radius=Range(165,267);
                if(Clear(outer,1.22f*radius)) Island(land,outer,radius,Range(180,539),k+11*side);
                var reef=track.Point(s+155,side*Range(259,326),0);
                reef.y=Sea;
                if(Clear(reef,49)) Island(land,reef,39,Range(9,54),k+9);
            }
            if(k%3==2 || k==27) land.Flush("Sea stacks");
        }
    }

    static void Island(LandscapeBatch land,Vector3 p,float radius,float height,int seed)
    {
        const int n=17;
        var ring=new Vector3[n];
        var next=new Vector3[n];
        void Band(float width,float level,Color32 paint)
        {
            for(int j=0;j<n;j++)
            {
                float a=j*2*Mathf.PI/n, v=a+seed;
                float r=width*radius*(.88f+.09f*Mathf.Sin(3*v)+.073f*Mathf.Sin(7*v+seed));
                float y=level<6 ? level:level*(1+.093f*Mathf.Cos(4*v)+.06f*Mathf.Sin(7*v));
                next[j]=p+new Vector3(Mathf.Cos(a)*r+.11f*y,y,Mathf.Sin(a)*r*.86f+.16f*y);
            }
            if(ring[0]!=Vector3.zero)
                for(int j=0;j<n;j++)
                {
                    int b=(j+1)%n;
                    land.Triangle(ring[j],next[j],ring[b],paint);
                    land.Triangle(ring[b],next[j],next[b],paint);
                }
            (ring,next)=(next,ring);
        }
        Color32 stone=new(255,255,255,Rock);
        Band(1.15f,.23f,stone);
        Band(.99f,.53f,new Color32(74,211,198,Foliage));
        Band(.934f,.96f,new Color32(220,255,244,Foliage));
        Band(.847f,2.8f,new Color32(249,225,175,Foliage));
        Band(.78f,height*.13f,stone);
        Band(.63f,height*.44f,stone);
        Band(.46f,height*.83f,stone);
        Band(.26f,height*.96f,stone);
        for(int j=0;j<n;j++)
            land.Triangle(ring[j],p+height*new Vector3(.11f,1,.16f),ring[(j+1)%n],stone);
    }

    void Turbine(Vector3 basePoint,float height,int index)
    {
        var m=new AeroMesh { origin=basePoint,rotation=Quaternion.Euler(-90,0,0) };
        m.Loft(Ivory,12,R(-4,11),R(20,10),R(height,4));
        m.Loft(Navy,12,R(0,17),R(12,17),R(18,10));
        m.Loft(Orange,12,R(17,10.5f),R(26,10.5f));
        m.Loft(Red,12,R(height-31,5.3f),R(height-25,5.3f));
        var hub=basePoint+height*Vector3.up;
        var facing=Quaternion.Euler(0,156+17*(index%3),0);
        m.origin=hub;
        m.rotation=facing;
        m.Loft(Ivory,12,R(-26,0),R(-22,7),R(6,8),R(14,5));
        m.Loft(Red,12,R(-23,6),R(-19,7.5f));
        m.Attach("Wind tower",transform);

        var rotor=new AeroMesh();
        rotor.Loft(Ivory,14,R(-4,7),R(3,9),R(11,5),R(16,0));
        for(int i=0;i<3;i++)
        {
            rotor.rotation=Quaternion.Euler(0,0,i*120);
            rotor.Face(Ivory,new(-3,5,0),new(3,5,0),new(9,26,0),new(-6,26,1));
            rotor.Face(Ivory,new(-6,26,1),new(9,26,0),new(0,88,2),new(-6,88,1));
            rotor.Face(Red,new(-6,88,1),new(0,88,2),new(-4,104,2),new(-6,104,1));
        }
        var blades=rotor.Attach("Offshore rotor",transform).transform;
        blades.SetPositionAndRotation(hub+facing*Vector3.forward*16,facing*Quaternion.Euler(0,0,47*index));
        rotors.Add(blades);
    }

    void Update()
    {
        float step=Time.deltaTime*37;
        for(int i=0;i<rotors.Count;i++)
            rotors[i].Rotate(0,0,step*(1+i%4*.07f),Space.Self);
    }
}
