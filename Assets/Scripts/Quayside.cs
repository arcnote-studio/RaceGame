using UnityEngine;

// 水辺に沿って駅舎と遊歩道を組む。水上都市には上層の軌道と桜のテラス、
// 香港の埠頭は看板よりも下に朱色の灯り。判定を持つオブジェクトは増やさない。
static class Quayside
{
    static readonly Vector3 Up=Vector3.up;
    static readonly Color32 Navy=new(46,63,94,0), Silver=new(113,143,172,0),
        Lamp=new(255,187,119,100), Blue=new(51,217,255,50), Coral=new(255,75,82,50);

    public static void Build(Track track,Transform parent)
    {
        bool bay=track.CourseId==Track.NeonBayId;
        var material=RaceArt.CourseMaterial("Quay");
        material.SetFloat("_Route",track.CourseId);
        var lights=new ScenicLights(parent);
        var b=new LandscapeBatch(material,parent);
        var trees=bay?new Grove(parent,track.CourseId):null;
        float water=bay?LandscapeBatch.Sea:-64;
        int count=Mathf.CeilToInt(track.Length/32);
        float step=track.Length/count;
        for(int side=-1;side<=1;side+=2)
        {
            // 各断面を一度だけ求め、隣の区画と頂点を共有する。
            Vector3 prev=default,prevRight=default;
            bool visible=false;
            for(int i=0;i<=count;i++)
            {
                float s=i*step;
                track.Frame(s,out var p,out _,out var r,out _);
                var right=r*side;
                float shift=Mathf.Max(bay?92:95,track.Bounds2D(s).x);
                float clearance=shift+(bay?36:26);
                Vector3 now=p+right*clearance;
                now.y=bay?Mathf.Max(water+38,p.y-51+24*Mathf.Sin(6*Mathf.PI*i/count+side*1.68f)):water+27;
                bool open=!track.InTube(s,54) && track.DistanceToTrackXZ(now)>clearance-4;
                if(open && visible)
                {
                    bool upper=bay && (side==1?i%50<21:i%50>=26);
                    var rot=Quaternion.LookRotation(Vector3.Cross(r,Up));
                    var a=prev-prevRight*11;
                    var z=now-right*11;
                    var span=bay?33:22;
                    Deck(b,a,z,prevRight*span,right*span,bay?Blue:Coral);
                    if(upper)
                        Deck(b,a+Up*86+prevRight*12,z+Up*86+right*12,prevRight*17,right*17,
                            new Color32(255,146,67,50));
                    if(i%3==1)
                    {
                        float h=now.y-water;
                        b.Box(now-Up*(h*.5f),rot,new(8,h+1,12),Navy);
                        b.Box(now-Up*(h-2),rot,new(17,5,21),Silver);
                        b.Box(now-Up*13,rot,new(18,5,16),Silver);
                        if(upper)
                        {
                            var foot=now+right*10;
                            b.Box(foot+Up*38,rot,new(4,76,5),Silver);
                            b.Box(foot+Up*72,rot,new(11,7,12),Navy);
                            b.Box(foot+Up*68,rot,new(12,1,13),Lamp);
                        }
                    }
                    if(bay && i%19==5)
                    {
                        Tower(b,now+right*18,water,side>0?137:179);
                    }
                    else if(bay && (i+side*4+13)%11<6)
                    {
                        trees.Plant(now+right*6-Up,28+(i*7)%13);
                    }
                    if(i%2==0)
                    {
                        var pole=z+right*1.6f;
                        b.Box(pole+Up*9,rot,new(1.1f,18,1.1f),Navy);
                        b.Box(pole+Up*18,rot,new(1.75f,5,1.75f),Lamp);
                        lights.Light(pole+Up*18,Lamp,14);
                        lights.Light(z-Up*1.6f,bay?Blue:Coral,23);
                        b.Box(pole+Up*21,rot,new(2.3f,1,2.3f),Silver);
                    }
                }
                if(i%24==23) b.Flush("Waterfront walk");
                prev=now;
                prevRight=right;
                visible=open;
            }
            b.Flush("Harbour piers");
        }
        trees?.Flush();
        lights.Flush();
    }

    static void Deck(LandscapeBatch b,Vector3 a,Vector3 z,Vector3 x,Vector3 y,Color32 trim)
    {
        var drop=Up*12;
        b.Face(a-drop,a,z,z-drop,trim);
        b.Face(a,a+x,z+y,z,Silver);
        b.Face(a-drop,a+x-drop,z+y-drop,z-drop,Navy);
        b.Face(a+x-drop,a+x,z+y,z+y-drop,Navy);
        // ガラス柵の上端。薄い部材の輪郭も低い視点から残す。
        b.Face(a+Up*2,a+Up*2.55f,z+Up*2.55f,z+Up*2,Lamp);
        b.Face(a,a+Up*2,z+Up*2,z,Navy);
    }

    static void Tower(LandscapeBatch b,Vector3 p,float water,float height)
    {
        const int sides=16;
        Vector3 crown=p+Up*height;
        Vector3 Rim(int i)
        {
            float t=2*Mathf.PI*i/sides;
            return new Vector3(Mathf.Cos(t),0,Mathf.Sin(t));
        }
        var basePt=new Vector3(p.x,water,p.z);
        for(int i=0;i<sides;i++)
        {
            var x=Rim(i);
            var y=Rim(i+1);
            b.Face(basePt+x*16,crown+x*11,crown+y*11,basePt+y*16,i%4==0?Silver:Navy);
            b.Face(crown+x*11-Up*24,crown+x*32,crown+y*32,crown+y*11-Up*24,Silver);
            b.Face(crown+x*32,crown+x*32+Up*12,crown+y*32+Up*12,crown+y*32,Blue);
            b.Face(crown+x*32+Up*12,crown+x*14+Up*21,crown+y*14+Up*21,crown+y*32+Up*12,Silver);
            b.Triangle(crown+x*14+Up*21,crown+Up*25,crown+y*14+Up*21,Navy);
        }
        b.Box(crown+Up*43,Quaternion.identity,new(3,49,3),Silver);
        b.Box(crown+Up*68,Quaternion.identity,new(3,5,3),Lamp);
    }
}
