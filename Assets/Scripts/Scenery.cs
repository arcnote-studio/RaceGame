using UnityEngine;
using static AeroMesh;

// 雲を突き抜けた観測塔。低高度の部分はシェーダーで雲海の色に溶け込ませる。
public static class Scenery
{
    public static void Build(Track track, Transform parent)
    {
        if (track.MasterCourse) { MasterScenery.Build(track,parent); return; }
        if (track.CourseId == Track.Caldera) { CalderaScenery.Build(track,parent); return; }
        if (track.NewCircuit) { ExpansionScenery.Build(track,parent); return; }
        if (track.CourseId == Track.MeteorId) { MeteorBelt.Build(track,parent); return; }
        if (track.CourseId == Track.StardockId) { Stardock.Build(track,parent); return; }
        if (track.CourseId == Track.HighriseId || track.CourseId == Track.FoundryId)
        {
            WorksScenery.Build(track,parent);
            return;
        }
        if (track.CourseId == Track.NeonBayId) { NeonCity.Build(track,parent); return; }
        if (track.CourseId == Track.JadeRiftId) { MountainValley.Build(track,parent); return; }
        if (track.CourseId == Track.HelixId) { OrbitalLift.Build(track,parent); return; }
        if (track.CourseId == Track.TidalId) { WindFarm.Build(track,parent); return; }
        if (track.CourseId == Track.CaveId) { EchoCave.Build(track,parent); return; }
        if (track.CourseId == Track.AbyssId) { AbyssGallery.Build(track,parent); return; }
        var rnd=new System.Random(72 + 31 * track.CourseId);
        float Range(float a,float b) => Mathf.Lerp(a,b,(float)rnd.NextDouble());
        for(int j=0;j<24;j++)
        {
            float s=(j+.5f)*track.Length/24;
            var cluster=new AeroMesh();
            for (int sign=-1;sign<=1;sign+=2)
            {
                float offset=Range(238,405);
                var point=track.Point(s,sign*offset,0);
                if(track.DistanceToTrackXZ(point)<207) continue;
                float y=point.y+Range(-96,52);
                point.y=y;
                cluster.rotation=Quaternion.Euler(-90,0,0);
                cluster.origin=point;
                if (track.CourseId != 0 && j % 2 == 0 && track.DistanceToTrackXZ(point)>265)
                    Observatory(cluster, track.CourseId, j);
                else Tower(cluster,Range(.67f,1.22f));
                for(int k=0;k<2;k++)
                {
                    var q=point+new Vector3(Range(-120,120),0,Range(-100,100));
                    if(track.DistanceToTrackXZ(q)<198 || (q-point).sqrMagnitude<2100) continue;
                    q.y=y-Range(40,175);
                    cluster.origin=q;
                    float w=Range(7,20);
                    cluster.Loft(Ivory,8,R(-435,w),R(-45,w),R(-9,w*.83f),R(0,w*.54f),R(0,0));
                    cluster.Loft(Navy,8,R(-52,w*1.02f),R(-18,w*.99f));
                    cluster.Loft(Aqua,8,R(-21,w),R(-19,w));
                }
            }
            if(!cluster.Empty) cluster.Attach("Aerostat station",parent);
        }
    }

    static void Observatory(AeroMesh m,int route,int j)
    {
        m.Loft(Ivory,10,R(-640,10),R(-37,19),R(0,11),R(85,3),R(108,0));
        m.Loft(Navy,10,R(-45,20),R(-38,23),R(-28,23),R(-16,16));
        m.Loft(route==1 ? Gold : Aqua,10,R(-36,24),R(-33,24));
        for(int i=0;i<3;i++)
        {
            float radius = 69-i*12;
            var q=route==1 ? Quaternion.Euler(-82+i*5,j*40,0) : Quaternion.Euler(-24+i*26,20*j+i*25,0);
            m.rotation=q;
            m.Loft(Navy,40,R(-3,radius-4),R(-3,radius),R(3,radius),R(3,radius-4),R(-3,radius-4));
            m.Loft(route==1 ? Gold : Aqua,40,R(-1,radius+.3f),R(1,radius+.3f));
            if(route==1) m.origin+=Vector3.up*24;
        }
        m.rotation=Quaternion.Euler(-90,0,0);
    }

    static void Tower(AeroMesh m,float s)
    {
        float w=32*s;
        m.Loft(Ivory,18,R(-560,3),R(-72,6),R(-28,9),R(-9,.57f*w),R(1,.9f*w),R(4,0));
        m.Loft(Navy,20,R(-12,.68f*w),R(-7,w),R(-3,w),R(2,.76f*w));
        m.Loft(Aqua,20,R(-9,.941f*w),R(-8,.984f*w));
        m.Loft(Ivory,24,R(-6,1.06f*w),R(-3,1.11f*w),R(-1,w),R(1,.75f*w),R(2,0));
        m.Loft(Navy,20,R(.4f,.66f*w),R(4,.63f*w),R(4,0));
        m.Loft(Ivory,20,R(3.6f,.68f*w),R(6,.56f*w),R(9,.17f*w),R(24,1.46f),R(34,.49f));
        m.Loft(Red,10,R(32,.68f),R(48,.25f));
        m.Loft(White,8,R(48,1.1f),R(50,.12f));
        for(int i=0;i<4;i++)
        {
            float x=(i-1.5f)*4;
            m.Face(i%2==0?Red:Ivory,new Vector3(x+6,0,41+i*.25f),new Vector3(x+6,0,47+i*.25f),
                new Vector3(x+10,0,47+(i+1)*.25f),new Vector3(x+10,0,41+(i+1)*.25f));
        }
    }
}
