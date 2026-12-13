using System.Collections.Generic;
using UnityEngine;
using static LandscapeBatch;

// 運河の両側にビルを並べる。航路の上を横切る連絡橋から先に用地を確保する。
static class NeonCity
{
    static readonly Color32 Steel=new(68,80,122,Metal), Base=new(30,41,73,Metal);
    static readonly Color32[] Accent = {
        new(255,70,142,Sign), new(255,149,66,Sign), new(65,216,255,Sign), new(168,123,255,Sign)
    };

    public static void Build(Track track,Transform parent)
    {
        var mesh=new LandscapeBatch(track,parent);
        var rng=new System.Random(455);
        float Range(float min,float max) => Mathf.Lerp(min,max,(float)rng.NextDouble());
        foreach(var span in track.Route.tunnels)
        {
            float start=span.x*track.Length, end=span.y*track.Length;
            Station(mesh,track,start+12);
            Station(mesh,track,end-12);
            // 運河を渡る筒の中央にも水底から支柱を立てる。
            track.Frame((start+end)*.5f,out var p,out var f,out var r,out var u);
            var rot=Quaternion.LookRotation(Vector3.Cross(r,Vector3.up));
            Vector3 top=p-u*64;
            float high=top.y-Sea;
            mesh.Box(top-Vector3.up*(high*.5f),rot,new Vector3(40,high,35),Steel);
            var cradle=Quaternion.LookRotation(f,u);
            mesh.Box(p-u*60,cradle,new Vector3(77,14,44),Base);
            mesh.Box(p-u*64,cradle,new Vector3(78,2,45),Accent[0]);
            mesh.Flush("Tube pier");
            var cuff=new AeroMesh { origin=p, rotation=cradle };
            cuff.Loft(AeroMesh.Navy,64,AeroMesh.R(-11,49.55f),AeroMesh.R(-11,55),AeroMesh.R(11,55),AeroMesh.R(11,49.55f));
            cuff.Loft(new Color32(255,70,142,255),64,AeroMesh.R(-6,55.3f),AeroMesh.R(-4,55.3f));
            cuff.Attach("Tube collar",parent);
        }
        var plots=new List<Vector3>();
        int k=0;
        foreach(float fraction in new[]{.028f,.104f,.293f,.458f,.575f,.929f})
        {
            track.Frame(track.Length*fraction,out var p,out _,out var r,out _);
            Vector3 anchor=p;
            anchor.y=Sea;
            if(track.DistanceToTrackXZ(anchor+r*247)<233 || track.DistanceToTrackXZ(anchor-r*247)<233) continue;
            plots.Add(anchor+r*247);
            plots.Add(anchor-r*247);
            var rot=Quaternion.LookRotation(Vector3.Cross(r,Vector3.up));
            var light=Accent[k++%4];
            Vector3 deck=p+Vector3.up*151;
            mesh.Box(deck,rot,new Vector3(494,25,37),Base);
            mesh.Box(deck+Vector3.up*13,rot,new Vector3(498,4,44),Steel);
            mesh.Box(deck-Vector3.up*12,rot,new Vector3(498,3,40),light);
            mesh.Box(deck+Vector3.up*6,rot,new Vector3(498,2,38),light);
            for(int i=-8;i<=8;i++)
                mesh.Box(deck+r*(i*24),rot*Quaternion.Euler(0,0,i%2==0 ? 33 : -33),new Vector3(3,27,39),Steel);
            for (int side=-1;side<=1;side+=2)
            {
                var q=anchor+r*(side*247);
                Tower(mesh,q,rot,43,60,p.y-Sea+Range(238,379),light,2);
            }
            mesh.Flush("Skybridge");
        }

        var bounds=track.GetBounds();
        const int Block=144;
        for(float x=bounds.min.x-1440;x<bounds.max.x+1440;x+=Block*5)
        for(float z=bounds.min.z-1440;z<bounds.max.z+1440;z+=Block*5)
        {
            for(int i=0;i<25;i++)
            {
                var q=new Vector3(x+Block*(i%5)+Range(-8,8),Sea,z+Block*(i/5)+Range(-8,8));
                float distance=track.DistanceToTrackXZ(q);
                if(distance>1460 || distance<234 || plots.Exists(a=>(a-q).sqrMagnitude<140*140)) continue;
                float w=Range(32,56), d=Range(28,53);
                if(distance<188+Mathf.Sqrt(w*w+d*d)) continue;
                // 南側は低い埠頭から湾が見渡せるように、中心部は高層棟が集中するように。
                bool harbor=q.z < -1280 && q.x>580 && q.x<2550;
                if(harbor && distance>315 && distance<760) continue;
                float density=Mathf.PerlinNoise(q.x*.00115f+11,q.z*.00115f+23);
                float h=64+Range(185,835)*density;
                if(!harbor && distance<385) h=Mathf.Max(h,Range(300,565));
                if(harbor && distance<850) h=Range(30,113);
                int type=distance>940 ? 0 : rng.Next(4);
                Tower(mesh,q,Quaternion.identity,w,d,h,Accent[rng.Next(4)],type);
            }
            mesh.Flush("Bay district");
        }
    }

    static void Station(LandscapeBatch mesh,Track track,float distance)
    {
        track.Frame(distance,out var p,out _,out var r,out _);
        var rot=Quaternion.LookRotation(Vector3.Cross(r,Vector3.up));
        float height=p.y-Sea;
        Vector3 up=Vector3.up;
        for(int side=-1;side<=1;side+=2)
            Tower(mesh,p+r*(side*94)-up*height,rot,29,39,height+(side==1?119:182),Accent[0],2);
        mesh.Box(p+up*76,rot,new Vector3(194,29,61),Base);
        mesh.Box(p+up*66,rot,new Vector3(194,3,64),Accent[2]);
        mesh.Box(p-up*65,rot,new Vector3(194,15,53),Steel);
        mesh.Box(p-up*69,rot,new Vector3(194,3,56),Accent[0]);
        mesh.Flush("Canal station");
    }

    static void Tower(LandscapeBatch mesh,Vector3 q,Quaternion rot,float w,float d,float h,Color32 light,int type)
    {
        Vector3 right=rot*Vector3.right, front=rot*Vector3.forward, up=Vector3.up;
        var tint=new Color32((byte)(34+h%38),(byte)(51+d%33),(byte)(91+w%51),Windows);
        // 切り欠きのある角棟・段状の尖塔・双子塔。遠景では一棟を5面まで減らす。
        void Floor(float y,float height,float width,float depth,float taper,Color32 color)
        {
            Vector3 p=q+up*y, top=p+up*height;
            var a=right*width+front*depth;
            var b=right*width-front*depth;
            mesh.Face(p-a,top-a*taper,top+b*taper,p+b,color);
            mesh.Face(p+b,top+b*taper,top+a*taper,p+a,color);
            mesh.Face(p+a,top+a*taper,top-b*taper,p-b,color);
            mesh.Face(p-b,top-b*taper,top-a*taper,p-a,color);
            mesh.Face(top-a*taper,top-b*taper,top+a*taper,top+b*taper,Steel);
        }

        if(type==0) { Floor(-3,h+3,w,d,1,tint); return; }
        Floor(-4,19,w+6,d+6,1,Base);
        Floor(14,2,w+6,d+6,1,light);
        if(type==1)
        {
            Floor(15,h*.69f-15,w,d,.93f,tint);
            Floor(h*.69f-1,4,w*.94f,d*.94f,1,light);
            Floor(h*.69f,h*.31f,w*.73f,d*.73f,.61f,tint);
            Floor(h,h*.09f,w*.4f,d*.4f,.2f,Steel);
        }
        else
        {
            Floor(15,h-15,w,d,1,tint);
            Floor(h-3,5,w+1,d+1,1,light);
            float crown=type==2 ? h*.12f : 6;
            Floor(h+2,crown,w*.74f,d*.74f,.83f,Steel);
            for(int s=-1;s<=1;s+=2)
            {
                var edge=q+right*((w-3)*s)+front*((d-3)*s);
                mesh.Box(edge+up*(h*.54f),rot,new Vector3(10,h*.92f,10),Base);
                mesh.Box(edge+up*(h*.67f)+front*(5*s),rot,new Vector3(5,h*.66f,2),light);
            }
            if(type==2 && h>250)
            {
                Floor(h+crown,71,3,3,.4f,Steel);
                Floor(h+crown+71,6,2,2,1,light);
            }
        }
    }
}
