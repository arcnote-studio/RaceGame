using UnityEngine;

public class ChaseCamera : MonoBehaviour
{
    public HoverShip ship;
    public GameBootstrap game;
    Camera cam;
    float camYaw,camPitch,boostAmt;
    bool riding;
    float courseFar;
    FlightGuide guide;

    void Awake() { cam=GetComponent<Camera>(); courseFar=cam.farClipPlane; }

    void LateUpdate()
    {
        float dt=Time.deltaTime;
        var track=ship.track;
        track.Frame(ship.Progress,out var p,out var f,out var r,out var u);
        var center=ship.transform.position;

        if(game.phase==GameBootstrap.Phase.Select)
        {
            // 機体選択時にも実際の機体を表示する。右側に操作領域を確保。
            float arc=.67f+.11f*Mathf.Sin(Time.time*.42f);
            Vector3 ahead=(f*Mathf.Cos(arc)+r*Mathf.Sin(arc)).normalized;
            float scale=Mathf.Clamp(1.78f/cam.aspect,1,1.8f);
            Vector3 eye=center+(-ahead*9.94f+u*4.15f)*scale;
            // 機体選択中は他機とスタートゲートを映さない。
            cam.farClipPlane=11f*scale+4;
            var rotation=Quaternion.LookRotation(center-eye,u);
            cam.fieldOfView=42;
            cam.transform.SetPositionAndRotation(eye,rotation*Quaternion.Euler(1,Mathf.Atan(cam.aspect*.184f)*Mathf.Rad2Deg,0));
            return;
        }

        // 壁面走行ではカメラの上も必ず筒の中心を向く。出口でロールを持ち越さない。
        if(riding && !ship.OnWall) camYaw=camPitch=0;
        if(cam.farClipPlane!=courseFar) cam.farClipPlane=courseFar;
        riding=ship.OnWall;
        float follow=1-Mathf.Exp(-7*dt);
        camYaw=Mathf.Lerp(camYaw,ship.Yaw,follow);
        camPitch=Mathf.Lerp(camPitch,ship.Pitch,follow);
        boostAmt=Mathf.Lerp(boostAmt,ship.Boosting?1:0,1-Mathf.Exp(-4*dt));
        float sn=Mathf.Clamp01(ship.Speed/ship.maxSpeed);
        Vector3 up=ship.ShipUp;
        Vector3 dir=ship.DirFromAngles(ship.Progress,camYaw*(riding?.28f:.66f),camPitch*.64f);
        Vector3 pos=center-dir*(7.45f+.1f*sn+boostAmt*.78f)+up*(2.78f+.34f*boostAmt);
        Vector3 look=center+dir*32+up*.10f;

        float shake=boostAmt*.04f+ship.Impact*.36f;
        pos+=r*(Mathf.PerlinNoise(Time.time*30,.3f)-.5f)*shake+up*(Mathf.PerlinNoise(.7f,Time.time*30)-.5f)*shake;

        // 筒の出口で機体が天井にいても、カメラの位置は最後の断面に収める。
        if(track.InTube(ship.Progress,11))
        {
            track.Frame(ship.Progress-7f,out var b,out var forward,out _,out _);
            var span=pos-b;
            var along=Vector3.Project(span,forward);
            pos=b+along+Vector3.ClampMagnitude(span-along,Track.TubeR-.56f);
        }
        transform.SetPositionAndRotation(pos,Quaternion.LookRotation(look-pos,up));
        cam.fieldOfView=60+sn*7+boostAmt*10;
        guide ??= new FlightGuide(track);
        guide.Draw(ship.Progress,game.phase!=GameBootstrap.Phase.Results);
    }
}
