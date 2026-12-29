using UnityEngine;

public class ChaseCamera : MonoBehaviour
{
    public HoverShip ship;
    public GameBootstrap game;
    Camera cam;
    float camYaw,camPitch,boostAmt,guardView,harbourBank;
    float courseFar;
    FlightGuide guide;
    Mesh previewHull;
    float previewAspect;
    Vector3 previewEye;
    Quaternion previewView;
    readonly System.Collections.Generic.List<Vector3> vertices = new System.Collections.Generic.List<Vector3>();

    void Awake() { cam=GetComponent<Camera>(); courseFar=cam.farClipPlane; }

    // 各頂点を左右・上下の表示範囲内に収める最短のカメラ距離と横ずれを求める。
    // 機種と画面比率が同じ間は固定し、展示中のゆっくりした旋回ではズームさせない。
    void Preview(Mesh hull, Vector3 center, Quaternion attitude, float angle)
    {
        cam.fieldOfView = 42;
        if (hull != previewHull || cam.aspect != previewAspect)
        {
            previewHull = hull;
            previewAspect = cam.aspect;
            float v = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), h = v * cam.aspect;
            previewView = Quaternion.Euler(27,38,0) *
                Quaternion.Euler(0, Mathf.Atan(.512f * h) * Mathf.Rad2Deg, 0);
            Quaternion local = Quaternion.Inverse(previewView);
            // 画面の横 5.5～45%、縦 23～68% を使用。翼端と説明文の間に余白を置く。
            float left = -.89f*h, right = -.10f*h, bottom = -.36f*v, top = .54f*v;
            float l = float.PositiveInfinity, r = float.NegativeInfinity, b = l, t = r;
            hull.GetVertices(vertices);
            foreach (Vector3 vertex in vertices)
            {
                Vector3 p = local * vertex;
                l = Mathf.Min(l,p.x-left*p.z);
                r = Mathf.Max(r,p.x-right*p.z);
                b = Mathf.Min(b,p.y-bottom*p.z);
                t = Mathf.Max(t,p.y-top*p.z);
            }
            float d = Mathf.Max((r-l)/(right-left),(t-b)/(top-bottom));
            previewEye = new Vector3((r+l-(right+left)*d)*.5f,(t+b-(top+bottom)*d)*.5f,-d);
        }
        var view = attitude * Quaternion.Euler(0,angle,0) * previewView;
        cam.farClipPlane = -previewEye.z + 4.5f;
        cam.transform.SetPositionAndRotation(center+view*previewEye,view);
    }

    // 斜め上から隊列を見渡し、自機の真後ろへ降りる。最後は通常の追走カメラと同じ姿勢。
    void GridView(Vector3 center,Vector3 forward,Vector3 right,Vector3 up,Vector3 chase,Quaternion pose,float fov)
    {
        const float wideFov=48f;
        var wide=Quaternion.LookRotation(forward+right*.12f-up*.68f,up);
        var local=Quaternion.Inverse(wide);
        // 画面比と各機の奥行きを考慮し、翼端と噴射口に余白を残す。
        float v=Mathf.Tan(wideFov*.5f*Mathf.Deg2Rad);
        float h=v*cam.aspect*.85f;
        v*=.74f;
        float left=float.PositiveInfinity, bottom=left, top=float.NegativeInfinity, rightEdge=top;
        foreach (var pilot in game.racers)
        {
            var p=local*(pilot.ship.transform.position-center);
            left=Mathf.Min(left,p.x+h*p.z);
            rightEdge=Mathf.Max(rightEdge,p.x-h*p.z);
            bottom=Mathf.Min(bottom,p.y+v*p.z);
            top=Mathf.Max(top,p.y-v*p.z);
        }
        float distance=Mathf.Max((rightEdge-left+10)/(2*h),(top-bottom+10)/(2*v));
        var start=new Vector3((rightEdge+left)*.5f,(top+bottom)*.5f,-Mathf.Max(28,distance));
        var end=Quaternion.Inverse(pose)*(chase-center);
        float t=Mathf.SmoothStep(0,1,game.GridElapsed/GameBootstrap.GridDuration);
        var rotation=Quaternion.Slerp(wide,pose,t);
        // 遠景で移動量を稼ぎ、近景では機体が急に大きくならないよう減速する。
        var offset=Vector3.Lerp(start,end,t*(2-t));
        transform.SetPositionAndRotation(center+rotation*offset,rotation);
        cam.fieldOfView=Mathf.Lerp(wideFov,fov,t);
    }

    // ゴールを切った瞬間の追走位置から始め、自機の横を抜けて前方から振り返る。
    // 加速やカーブでも焦点を自機に固定し、次の筒では内壁の内側に寄せる。
    void Flyby(Vector3 center, Vector3 up, Vector3 forward)
    {
        float t = Mathf.Clamp01(game.FinishElapsed/GameBootstrap.FlybyDuration);
        float blend = Mathf.SmoothStep(0,1, t*6f);
        float arc = Mathf.SmoothStep(0,1, t*1.09f);
        float angle = Mathf.Lerp(0,143,arc);
        Vector3 side = Quaternion.AngleAxis(angle,up) * -ship.MoveDir;
        float wide = Mathf.InverseLerp(16f/9,4f/3,cam.aspect);
        float radius = Mathf.Lerp(8.4f,9.7f,blend) + 1.3f*wide;
        Vector3 eye = center + side*radius + up*(3.25f+1.32f*Mathf.Sin(t*Mathf.PI));
        var track = ship.track;
        if (track.InTube(ship.Progress,14f))
        {
            track.Frame(ship.Progress+Vector3.Dot(eye-center,forward),out var p,out var dir,out _,out _);
            var delta = eye-p;
            var along = Vector3.Project(delta,dir);
            eye = p+along+Vector3.ClampMagnitude(delta-along,Track.TubeR-.65f);
        }
        var pose = Quaternion.LookRotation(center+up*.78f-eye, up);
        transform.SetPositionAndRotation(Vector3.Lerp(center+initialOffset,eye,blend), Quaternion.Slerp(initialPose,pose,blend));
        cam.fieldOfView = Mathf.Lerp(initialFov, 46f, blend);
    }

    // コースを見通せる側から、落ちる機体と上から補充される機体を追う。
    void RecoveryView(Vector3 center, Vector3 f, Vector3 r, Vector3 up)
    {
        camYaw=camPitch=boostAmt=0;
        guide?.Draw(ship.Progress,false);
        float age=ship.RecoveryElapsed;
        bool falling=age<HoverShip.FallSeconds;
        float blend=falling ? Mathf.SmoothStep(0,1,age/.6f) :
            1-Mathf.SmoothStep(0,1,(age-HoverShip.FallSeconds)/HoverShip.ArrivalSeconds);
        float wide=Mathf.InverseLerp(16f/9,4f/3,cam.aspect);
        float dist=8.34f+3.05f*wide;
        Vector3 chase=center-f*dist+up*(2.78f+.59f*wide);
        Vector3 side=center-f*17+r*8+up*(falling?13:-8);
        var pos=Vector3.Lerp(chase,side,blend);
        if (ship.Broken)
        {
            float t=ship.BreakAge;
            pos+=(up*Mathf.Sin(77*t)+r*Mathf.Sin(51*t))*(.27f*Mathf.Max(0,1-t/.22f));
        }
        if (ship.track.InTube(ship.Progress,22))
        {
            ship.track.Frame(ship.Progress-Vector3.Dot(center-pos,f),out var b,out var forward,out _,out _);
            var along=Vector3.Project(pos-b,forward);
            pos=b+along+Vector3.ClampMagnitude(pos-b-along,Track.TubeR-1);
        }
        var normal=Quaternion.LookRotation(center+f*32+up*.1f-pos,up);
        var close=Quaternion.LookRotation(center-pos,up);
        transform.SetPositionAndRotation(pos,Quaternion.Slerp(normal,close,blend));
        cam.fieldOfView=Mathf.Lerp(67,49,blend);
    }

    Vector3 initialOffset;
    Quaternion initialPose;
    float initialFov;
    bool followingFinish;

    void LateUpdate()
    {
        float dt=Time.deltaTime;
        var track=ship.track;
        track.Frame(ship.Progress,out _,out var f,out var r,out var u);
        var center=ship.transform.position;

        if(game.phase==GameBootstrap.Phase.Select)
        {
            Preview(RaceArt.Fleet[ship.spec.hull].body,center,Quaternion.LookRotation(f,u),5.5f*Mathf.Sin(Time.time*.42f));
            return;
        }

        if (game.phase == GameBootstrap.Phase.Finish || game.phase == GameBootstrap.Phase.Results)
        {
            if (!followingFinish)
            {
                initialOffset = transform.position - center;
                initialPose = transform.rotation;
                initialFov = cam.fieldOfView;
                followingFinish = true;
                guide?.Draw(ship.Progress,false);
            }
            Flyby(center,ship.ShipUp,f);
            return;
        }

        if (ship.Recovering)
        {
            RecoveryView(center,f,r,u);
            return;
        }

        // 出口では機体と同じロールをたどり、壁を離れた瞬間も視線の横振りを連続させる。
        if(cam.farClipPlane!=courseFar) cam.farClipPlane=courseFar;
        float follow=1-Mathf.Exp(-7*dt);
        camYaw=Mathf.Lerp(camYaw,ship.Yaw*(ship.OnWall?.28f:.66f),follow);
        camPitch=Mathf.Lerp(camPitch,ship.Pitch,follow);
        boostAmt=Mathf.Lerp(boostAmt,ship.Boosting?1:0,1-Mathf.Exp(-(ship.Boosting?7:4)*dt));
        // 点火の一拍だけカメラが機体に置いていかれ、その後通常の加速視点へ追いつく。
        float surge=ship.ThrustPulse;
        float sn=Mathf.Clamp01(ship.Speed/ship.maxSpeed);
        Vector3 up=ship.ShipUp;
        Vector3 dir=ship.DirFromAngles(ship.Progress,camYaw,camPitch*.64f);
        // 4:3 に近いほど機体と左右の操作ボタンの間が狭くなる。照準を保ちつつ後ろへ引く。
        float narrow=Mathf.InverseLerp(16f/9,4f/3,cam.aspect);
        float distance=8.24f+.1f*sn+boostAmt*.78f+3.05f*narrow+surge*1.74f;
        // 減速時にも球の下端まで収める。狭い画面ですでに引いた距離は重ねない。
        guardView=Mathf.Lerp(guardView,ship.BarrierActive?1:0,1-Mathf.Exp(-(ship.BarrierActive?12:6)*dt));
        float frameGuard=guardView*(1-narrow)*(1-boostAmt);
        distance+=frameGuard*(2.06f+.86f*(1-sn));
        // 台地を出たら機体を軸に少し上から追い、射線を画面内に保ったまま砂丘を見渡す。
        if(track.CourseId==Track.Dunes)
        {
            float view=track.Overlook(ship.Progress);
            dir=Quaternion.AngleAxis(12*view,Vector3.Cross(up,dir))*dir;
            distance+=view;
        }
        if(track.CourseId==Track.Night)
        {
            float a=track.Wrap(ship.Progress)/track.Length;
            float view=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.355f,.419f,a))*
                       Mathf.SmoothStep(0,1,Mathf.InverseLerp(.608f,.548f,a));
            dir=Quaternion.AngleAxis(13*view,Vector3.Cross(up,dir))*dir;
        }
        Vector3 pos=center-dir*distance+up*(2.78f+.34f*boostAmt+.59f*narrow+.48f*surge-.26f*frameGuard);
        Vector3 look=center+dir*32+up*.10f;

        float shake=boostAmt*.04f+ship.Impact*.36f;
        pos+=r*(Mathf.PerlinNoise(Time.time*30,.3f)-.5f)*shake+up*(Mathf.PerlinNoise(.7f,Time.time*30)-.5f)*shake;

        // 筒の出口で機体が天井にいても、カメラの位置は最後の断面に収める。
        if(track.InTube(ship.Progress,distance+2f))
        {
            track.Frame(ship.Progress-Vector3.Dot(center-pos,f),out var b,out var forward,out _,out _);
            var span=pos-b;
            var along=Vector3.Project(span,forward);
            pos=b+along+Vector3.ClampMagnitude(span-along,Track.TubeR-.56f);
        }
        if(track.CourseId==Track.Dragon)
        {
            // A small, damped bank hints at the next bend. Keep the sight line
            // steady and release the bank before the wall-riding camera takes over.
            float turn=track.CurvatureH(ship.Progress+ship.Speed*.24f)*ship.Speed;
            float bank=ship.OnWall || track.InTube(ship.Progress,48) ? 0 : Mathf.Clamp(turn*3.5f,-3.1f,3.1f);
            harbourBank=Mathf.Lerp(harbourBank,bank,1-Mathf.Exp(-4.4f*dt));
            up=Quaternion.AngleAxis(-harbourBank,dir)*up;
        }
        var pose=Quaternion.LookRotation(look-pos,up);
        float fov=60+sn*7+boostAmt*10+surge*9.5f;
        if (game.phase==GameBootstrap.Phase.Grid)
            GridView(center,f,r,up,pos,pose,fov);
        else
        {
            transform.SetPositionAndRotation(pos,pose);
            cam.fieldOfView=fov;
        }
        guide ??= new FlightGuide(track);
        guide.Draw(ship.Progress,true);
    }
}
