using System.Collections.Generic;
using UnityEngine;

// 既存のチューブを抜けて海に出た後の晶洞。飛行断面、吸着、カメラのロールは変えない。
[DefaultExecutionOrder(150)]
public sealed class PrismCavern : MonoBehaviour
{
    internal const float StartAt=.582f, EndAt=.759f;
    const float HalfWidth=84, HalfHeight=93;
    const int Sides=32;
    GameBootstrap game;
    Transform eye;
    Camera chase;
    MeshRenderer image;
    float imageRadius;
    Material mirror;
    readonly List<(float at,Vector3 center,Vector3 across,Vector3 up,Vector3 focus)> facets=new();
    readonly System.Random random=new(91731);
    float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
    static readonly int Plane=Shader.PropertyToID("_MirrorPlane");
    static readonly int Strength=Shader.PropertyToID("_Strength");
    static readonly int Shade=Shader.PropertyToID("_CavernShade");
    float shade, activeFacet, appearedAt;

    internal static float Depth(HoverShip ship)
    {
        if (ship.track.CourseId!=Track.Prism) return 0;
        float lap=ship.track.Length,s=ship.track.Wrap(ship.Progress);
        return Mathf.SmoothStep(0,1,Mathf.Min(s-StartAt*lap,EndAt*lap-s)/100);
    }

    public void Init(GameBootstrap owner,Camera cam)
    {
        game=owner;
        chase=cam;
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
            // 入口は低い岩の庇、奥には時折高い天井。飛行範囲は左右133m、上下87m。
            float mouth=Mathf.SmoothStep(0,1,Mathf.Min(i,steps-i)/5f);
            float height=116+mouth*(24+11*Mathf.Sin(i*.18f)+8*Mathf.Cos(i*.52f));
            float floor=Mathf.Min(height,p.y-LandscapeBatch.Sea-24);
            float width=168+mouth*(52+10*Mathf.Sin(i*.32f));
            for(int j=0;j<Sides;j++)
            {
                float a=j*Mathf.PI*2/Sides;
                var d=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                d*=Range(.96f,1.06f)/Track.BoundsRatio(d,Vector2.one,7);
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
                    var a=Lip(ring[j],1.19f,34+15*Mathf.Sin(j*18));
                    var b=Lip(ring[k],1.19f,34+15*Mathf.Sin(k*18));
                    var outer=new Color32(128,101,199,19);
                    mesh.Face(new Color32(43,51,107,19),ring[j],ring[k],b,a);
                    Vector3 Shoulder(Vector3 v,float h)=>Lip(v,1.94f+.16f*Mathf.Sin(h*17),22+57*Mathf.Sin(h*7));
                    var c=Shoulder(ring[j],j);
                    var d=Shoulder(ring[k],k);
                    mesh.Face(outer,a,b,d,c);
                    mesh.Face(outer,c,d,Lip(ring[k],3.18f,-110),Lip(ring[j],3.18f,-110));
                }
            }
            if(i==0 || i==steps) Entrance(mesh,p,i==0 ? -f:f,r,up);
            (last,ring)=(ring,last);
            // 天井と地面の晶柱は飛べる高さの外に限定。束ごとに結晶の向きと色を変える。
            for(int side=-1;side<=1;side+=2)
            {
                float x=Range(-152,152);
                float length=side>0 ? height:floor;
                float tip=Range(97,Mathf.Min(109,length-9));
                var basePoint=p+r*x+up*(side*(length+10));
                Cluster(mesh,basePoint,-up*side,r,f,length+10-tip,Range(7,15));
                if(i%2==0 && (i<6 || i>steps-5 || side!=(i%10<5 ? 1:-1)))
                    Cluster(mesh,p+r*(side*(width+9))+up*Range(-101,101),-r*side,up,f,width+9-Range(153,163),Range(13,25));
            }
            if(i%5==2 && i>5 && i<steps-2)
            {
                int side=i%10==2 ? 1:-1;
                var normal=(-r*side*.89f-f*.456f-up*.08f).normalized;
                var vertical=Vector3.ProjectOnPlane(up,normal).normalized;
                Glass(mesh,s,p+r*(side*198)+up*Range(14,29),normal,Quaternion.AngleAxis(Range(-4,4),normal)*vertical);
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
        imageRadius=body.bounds.extents.magnitude+body.bounds.center.magnitude;
        image=AeroMesh.Put(track.transform,body,mirror);
        image.enabled=false;
    }

    // 海上側にだけ、空の色を拾う晶柱を立てる。入口の上は岩棚から生やす。
    static void Entrance(AeroMesh m,Vector3 p,Vector3 outwards,Vector3 r,Vector3 up)
    {
        var rng=new System.Random(501);
        float Next(float min,float max)=>Mathf.Lerp(min,max,(float)rng.NextDouble());
        for(int i=-9;i<=9;i++)
        {
            bool high=Mathf.Abs(i)<=3;
            float x=high ? i*52:Mathf.Sign(i)*(226+(Mathf.Abs(i)-4)*54);
            float baseY=high ? 153:LandscapeBatch.Sea-p.y-55;
            float radius=high ? Next(21,38):Next(36,60);
            var root=p+x*r+baseY*up+outwards*(high ? Next(4,51):Next(23,66));
            var tip=p+(x+Mathf.Sign(i)*Next(10,92))*r+Next(214,442)*up+outwards*Next(-48,86);
            var upper=Vector3.Lerp(root,tip,high ? .62f:.78f);
            float angle=Next(0,3);
            Vector3 Rim(int j)=>radius*(r*Mathf.Cos(angle+j*1.0472f)+outwards*Mathf.Sin(angle+j*1.0472f));
            for(int j=0;j<6;j++)
            {
                var a=Rim(j);var b=Rim(j+1);
                var c=upper+a*.74f;var d=upper+b*.74f;
                byte hue=(byte)Next(100,211);
                m.Face(new Color32(hue,127,246,24),root+a,root+b,d,c);
                m.Face(new Color32((byte)(hue+40),193,255,24),c,d,tip,tip);
            }
        }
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
            var crown=top-axis*Mathf.Min(2f*rad,len*.51f);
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
                if(j%2==0)
                    m.Face(new Color32(146,216,255,255),c,Vector3.Lerp(c,d,.053f),top,top);
                else
                    m.Face(new Color32(146,216,255,255),c,d,Vector3.Lerp(d,top,.034f),Vector3.Lerp(c,top,.034f));
            }
        }
    }

    void Glass(AeroMesh m,float at,Vector3 center,Vector3 normal,Vector3 up)
    {
        var r=Vector3.Cross(up,normal);
        facets.Add((at,center,r,up,game.track.Point(at-238,0,0)));
        // 岩肌に埋まった大結晶の、広い面だけが鏡になる。
        var cut=new Vector2[]{new(-1,-.98f),new(-.13f,-1.62f),new(1,-1.06f),
            new(.96f,1.01f),new(Range(-.5f,.5f),1.53f),new(-1,1.12f)};
        Vector3 Corner(Vector2 v)=>center+r*(HalfWidth*v.x)+up*(HalfHeight*v.y);
        for(int i=0;i<cut.Length;i++)
        {
            var a=Corner(cut[i]);var b=Corner(cut[(i+1)%cut.Length]);
            var c=1.27f*(a-center)+center-normal*39;
            var d=1.27f*(b-center)+center-normal*39;
            var edgeA=Vector3.Lerp(a,center,.065f);
            var edgeB=Vector3.Lerp(b,center,.065f);
            m.Face(new Color32(46,128,196,36),a,b,center,center);
            m.Face(new Color32(72,103,201,90),a,b,d,c);
            // 受光するカット面を細く残し、暗い壁との境を浮かび上がらせる。
            m.Face(new Color32(95,161,255,170),a,b,edgeB+normal*1.6f,edgeA+normal*1.6f);
            m.Face(new Color32(144,217,255,255),a,b,Vector3.Lerp(b,d,.041f),Vector3.Lerp(a,c,.041f));
        }
    }

    // 浅い凹面を想定し、像を面内でゆっくり動かす。視野に入る1面だけに自機を描く。
    void LateUpdate()
    {
        var ship=game.ship;
        float darkness=Depth(ship);
        if(shade!=darkness)
        {
            shade=darkness;
            RaceArt.Shell.SetFloat(Shade,shade);
        }
        if(ship.Recovering || darkness<=0)
        {
            activeFacet=0;
            image.enabled=false;
            return;
        }
        var hull=ship.transform;
        var origin=hull.position;
        var nose=hull.forward;
        var cameraPos=eye.position;
        var look=eye.forward;
        var right=eye.right;
        var top=eye.up;
        float halfView=Mathf.Tan(chase.fieldOfView*Mathf.Deg2Rad*.5f);
        float halfWidth=halfView*chase.aspect;
        float at=ship.track.Wrap(ship.Progress);
        float light=0, selected=0;
        Vector3 center=default;
        foreach(var face in facets)
        {
            float ahead=face.at-at;
            if(ahead<98 || ahead>416) continue;
            var offset=origin-face.focus;
            float x=Mathf.Clamp(Vector3.Dot(offset,face.across)*.19f,-26,26);
            float y=Mathf.Clamp(Vector3.Dot(offset,face.up)*.76f+25,-54,61);
            var hit=face.center+x*face.across+y*face.up;
            var ray=hit-cameraPos;
            float z=Vector3.Dot(look,ray);
            if(z<92) continue;
            // 画面端やHUDの下ではなく、照準脇に見える面を選ぶ。
            float sx=Mathf.Abs(Vector3.Dot(right,ray))/(z*halfWidth);
            float sy=Vector3.Dot(top,ray)/(z*halfView);
            float margin=Mathf.Min(.84f-sx,.68f-Mathf.Abs(sy-.04f));
            margin=Mathf.Min(margin,Mathf.Max(sx-.12f,sy-.22f));
            float fade=Mathf.SmoothStep(0,1,margin/.16f);
            fade*=Mathf.SmoothStep(0,1,Mathf.Min(ahead-98,416-ahead)/87);
            fade*=Mathf.SmoothStep(0,1,Vector3.Dot(nose,hit-origin)/(.39f*z));
            // 先の結晶が見えても今の面の縁まで映し切る。
            bool held=face.at==activeFacet && fade>.09f;
            if(!held && fade<=light) continue;
            light=fade; center=hit; selected=face.at;
            if(held) break;
        }
        if(selected!=activeFacet)
        {
            activeFacet=selected;
            appearedAt=at;
        }
        light*=Mathf.SmoothStep(0,1,(at-appearedAt)/25);
        image.enabled=light>.035f;
        if(!image.enabled) return;
        // 目と機体へ向かう2本の光線の二等分線が、映った点での法線。
        var toEye=cameraPos-center;
        var planeNormal=((origin-center).normalized+toEye.normalized).normalized;
        float distanceToPlane=Vector3.Dot(planeNormal,toEye);
        float magnification=Mathf.Clamp(-Vector3.Dot(look,toEye)*.045f,6.6f,14f);
        // 像全体を結晶の手前に収める。視点からの距離と寸法を同じ比率で
        // 縮めると画面の位置と大きさは変わらず、奥の噴射口は機体に隠れる。
        float scale=distanceToPlane/(distanceToPlane+imageRadius*magnification);
        image.transform.SetPositionAndRotation(Vector3.LerpUnclamped(cameraPos,center,scale),hull.rotation);
        image.transform.localScale=Vector3.one*(magnification*scale);
        mirror.SetVector(Plane,planeNormal);
        mirror.SetFloat(Strength,light);
    }
}
