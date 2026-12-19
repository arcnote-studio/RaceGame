using System.Collections.Generic;
using UnityEngine;

// 既存のチューブを抜けて海に出た後の晶洞。飛行断面、吸着、カメラのロールは変えない。
[DefaultExecutionOrder(150)]
public sealed class PrismCavern : MonoBehaviour
{
    internal const float StartAt=.582f, EndAt=.759f;
    const float HalfWidth=51, HalfHeight=89;
    const float Magnification=4.6f;
    const int Sides=32;
    GameBootstrap game;
    Transform eye;
    MeshRenderer image;
    float imageRadius;
    Material mirror;
    readonly List<(Vector3 center,Vector3 normal,Vector3 up)> facets=new();
    readonly System.Random random=new(91731);
    float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
    static readonly int Plane=Shader.PropertyToID("_MirrorPlane");
    static readonly int Strength=Shader.PropertyToID("_Strength");

    internal static float Depth(HoverShip ship)
    {
        if (ship.track.CourseId!=Track.Prism) return 0;
        float lap=ship.track.Length,s=ship.track.Wrap(ship.Progress);
        return Mathf.SmoothStep(0,1,Mathf.Min(s-StartAt*lap,EndAt*lap-s)/100);
    }

    public void Init(GameBootstrap owner,Camera cam)
    {
        game=owner;
        eye=cam.transform;
        var track=game.track;
        var surface=RaceArt.Own(new Material(Resources.Load<Shader>("CrystalGrotto")));
        surface.SetTexture("_Stone",Resources.Load<Texture2D>("JadeGneiss"));
        var mesh=new AeroMesh();
        Vector3[] last=new Vector3[Sides], ring=new Vector3[Sides];
        int steps=Mathf.CeilToInt(track.Length*(EndAt-StartAt)/26);
        for(int i=0;i<=steps;i++)
        {
            float s=track.Length*Mathf.Lerp(StartAt,EndAt,(float)i/steps);
            track.Frame(s,out var p,out var f,out var r,out var up);
            float height=218+26*Mathf.Sin(i*.18f)+13*Mathf.Cos(i*.52f);
            float floor=Mathf.Min(height,p.y-LandscapeBatch.Sea-24);
            float width=285+23*Mathf.Sin(i*.32f);
            for(int j=0;j<Sides;j++)
            {
                float a=j*Mathf.PI*2/Sides;
                var d=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                d*=Range(.95f,1.08f)/Track.BoundsRatio(d,Vector2.one,5);
                ring[j]=p+r*(width*d.x)+up*((d.y<0?floor:height)*d.y)+f*Range(-6,6);
            }
            for(int j=0;j<Sides;j++)
            {
                int k=(j+1)%Sides;
                var rock=new Color32(31,32,(byte)Range(64,106),0);
                if(i>0)
                {
                    mesh.Face(rock,last[j],ring[j],ring[k],last[k]);
                    if(j>=Sides/2) track.CrashQuad(last[j],ring[j],ring[k],last[k]);
                }
                if(i==0 || i==steps)
                {
                    // 海上に突き出す岩棚。洞口の縁から外へ何層かに張り出させる。
                    float sign=i==0 ? -1:1;
                    Vector3 Lip(Vector3 x,float spread,float dist)=>p+(x-p)*spread+f*sign*dist;
                    var a=Lip(ring[j],1.35f,58+13*Mathf.Sin(j*18));
                    var b=Lip(ring[k],1.35f,58+13*Mathf.Sin(k*18));
                    mesh.Face(rock,ring[j],ring[k],b,a);
                    mesh.Face(rock,a,b,Lip(ring[k],2.2f,-85),Lip(ring[j],2.2f,-85));
                }
            }
            (last,ring)=(ring,last);
            // 天井と地面の晶柱は飛べる高さの外に限定。束ごとに結晶の向きと色を変える。
            for(int side=-1;side<=1;side+=2)
            {
                float x=Range(-195,195);
                float length=side>0 ? height:floor;
                float tip=Range(103,Mathf.Min(149,length-9));
                var basePoint=p+r*x+up*(side*(length+19));
                float size=Range(10,26);
                Cluster(mesh,basePoint,-up*side,r,f,length+19-tip,size);
                if(i%2==0 && side!=(i%10<5 ? 1:-1))
                    Cluster(mesh,p+r*(side*(width+16))+up*Range(-121,124),-r*side,up,f,width+16-Range(166,211),Range(13,28));
            }
            if(i%5==2)
            {
                int side=i%10==2 ? 1:-1;
                // やや高い面を下に向け、機首とキャノピーを見下ろす角度で映す。
                var normal=(-r*side*.67f-f*.742f-up*.22f).normalized;
                var vertical=Vector3.ProjectOnPlane(up,normal).normalized;
                Glass(mesh,p+r*(side*202)+up*Range(40,64),normal,Quaternion.AngleAxis(Range(-9,9),normal)*vertical);
            }
            if(i%14!=13 && i!=steps) continue;
            AeroMesh.Put(track.transform,mesh.Bake("Prism gallery"),surface);
            mesh=new AeroMesh();
        }
        var spec=game.ship.spec;
        var paint=Airframe.Colors(spec,FlightRewards.Paint(spec.hull));
        mirror=RaceArt.Own(new Material(Resources.Load<Shader>("CrystalImage")));
        mirror.SetColor("_Paint",paint.stripe);
        mirror.SetColor("_Panel",paint.panel);
        var body=RaceArt.Fleet[spec.hull].body;
        imageRadius=(body.bounds.extents.magnitude+body.bounds.center.magnitude)*Magnification;
        image=AeroMesh.Put(track.transform,body,mirror);
        image.enabled=false;
    }

    void Cluster(AeroMesh m,Vector3 root,Vector3 inward,Vector3 across,Vector3 forward,float length,float radius)
    {
        Color tint=Color.Lerp(new Color(.12f,.82f,1),new Color(.75f,.26f,1),Range(0,1));
        if(random.Next(8)==0) tint=new Color(1,.39f,.79f);
        for(int n=0;n<3;n++)
        {
            float side=n==0?0:n==1?-1:1;
            float rad=n==0 ? radius : radius*Range(.33f,.71f);
            float len=n==0 ? length : length*Range(.44f,.86f);
            var axis=(inward+across*(side*.35f+Range(-.22f,.22f))+forward*Range(-.33f,.33f)).normalized;
            var r=Vector3.Cross(axis,forward).normalized;
            var u=Vector3.Cross(r,axis);
            var start=root+across*(side*radius);
            var top=start+axis*len;
            var crown=top-axis*Mathf.Min(1.72f*rad,len*.4f);
            float phase=Range(0,6);
            Vector3 Side(int j) => r*Mathf.Cos(phase+j*Mathf.PI/3)+u*Mathf.Sin(phase+j*Mathf.PI/3);
            for(int j=0;j<6;j++)
            {
                var a=Side(j); var b=Side(j+1);
                var c=crown+a*rad; var d=crown+b*rad;
                Color32 body=tint*Range(.56f,.96f); body.a=90;
                Color32 cap=tint; cap.a=170;
                m.Face(body,start+a*rad*.83f,start+b*rad*.83f,d,c);
                m.Face(cap,c,d,top,top);
                m.Face(new Color32(146,216,255,255),c,d,Vector3.Lerp(d,top,.023f),Vector3.Lerp(c,top,.023f));
            }
        }
    }

    void Glass(AeroMesh m,Vector3 center,Vector3 normal,Vector3 up)
    {
        facets.Add((center,normal,up));
        var r=Vector3.Cross(up,normal);
        // 不揃いな長い六角柱の一面を研磨する。前方のゲートと混同させない。
        var cut=new Vector2[]{new(-1,-.85f),new(-.13f,-1.68f),new(1,-1.13f),
            new(.94f,.84f),new(Range(-.4f,.45f),1.76f),new(-1,1.12f)};
        Vector3 Corner(Vector2 v)=>center+r*(HalfWidth*v.x)+up*(HalfHeight*v.y);
        for(int i=0;i<cut.Length;i++)
        {
            var a=Corner(cut[i]);var b=Corner(cut[(i+1)%cut.Length]);
            var c=1.45f*(a-center)+center-normal*53;
            var d=1.45f*(b-center)+center-normal*53;
            m.Face(new Color32(46,128,196,36),a,b,center,center);
            m.Face(new Color32(72,103,201,90),a,b,d,c);
            m.Face(new Color32(144,217,255,255),a,b,Vector3.Lerp(b,d,.018f),Vector3.Lerp(a,c,.018f));
        }
    }

    // 結晶面での反射線が面の内側を通る場合だけ、自機のメッシュを1回だけ再利用。
    // 面を浅い凹面鏡に見立て、遠くからも機影の輪郭が読めるように拡大する。
    void LateUpdate()
    {
        var ship=game.ship;
        if(ship.Recovering || Depth(ship)<=0)
        {
            image.enabled=false;
            return;
        }
        var hull=ship.transform;
        var origin=hull.position;
        var nose=hull.forward;
        var cameraPos=eye.position;
        var look=eye.forward;
        float light=0, distanceToPlane=0;
        Vector3 planeNormal=default,center=default;
        foreach(var face in facets)
        {
            var n=face.normal;
            float dist=Vector3.Dot(n,origin-face.center);
            if(dist<40 || dist>460) continue;
            var reflected=origin-2*dist*n;
            float eyeDist=Vector3.Dot(n,cameraPos-face.center);
            if(eyeDist<1 || Vector3.Dot(look,reflected-cameraPos)<40) continue;
            var hit=Vector3.Lerp(cameraPos,reflected,eyeDist/(eyeDist+dist));
            var delta=hit-face.center;
            float x=Vector3.Dot(delta,Vector3.Cross(face.up,n))/HalfWidth;
            float y=Vector3.Dot(delta,face.up)/HalfHeight;
            float fade=Mathf.SmoothStep(0,1,(.47f-x*x-y*y)*4);
            if(fade<=light) continue;
            // 急旋回で面が機体の真横に来るまでに映り込みを消す。
            fade*=Mathf.SmoothStep(0,1,Vector3.Dot(nose,hit-origin)/(.32f*dist));
            if(fade<=light) continue;
            light=fade; center=hit; planeNormal=n; distanceToPlane=eyeDist;
            if(light>=1) break;
        }
        image.enabled=light>0;
        if(!image.enabled) return;
        // 像全体を結晶の手前に収める。視点からの距離と寸法を同じ比率で
        // 縮めると画面の位置と大きさは変わらず、奥の噴射口は機体に隠れる。
        float scale=distanceToPlane/(distanceToPlane+imageRadius);
        image.transform.SetPositionAndRotation(Vector3.LerpUnclamped(cameraPos,center,scale),hull.rotation);
        image.transform.localScale=Vector3.one*(Magnification*scale);
        mirror.SetVector(Plane,planeNormal);
        mirror.SetFloat(Strength,light);
    }
}
