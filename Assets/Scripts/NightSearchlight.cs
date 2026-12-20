using System.Collections.Generic;
using UnityEngine;

public partial class Track
{
    // 投光器は時刻で旋回する。機体の座標を照準に使わず、全機と描画が同じ円錐を参照。
    internal sealed class Searchlight
    {
        internal readonly Vector3 pos;
        internal readonly float focus;
        readonly Vector3 center,right,forward;
        readonly bool upward;
        internal Vector3 axis;
        internal float length;
        int frame=-1;
        internal float Spread=>upward?.05f:.135f;

        internal Searchlight(Track course,float station,Vector3 lamp,bool fromGround,float lead=205)
        {
            focus=station-lead; pos=lamp; upward=fromGround;
            course.Frame(focus,out center,out forward,out right,out _);
            if(!upward) center.y=Mathf.Min(center.y-6,pos.y*.53f);
        }

        internal void Sweep()
        {
            if(frame==Time.frameCount) return;
            frame=Time.frameCount;
            float phase=Time.time*1.63f+focus*.07f;
            var aim=center+right*(Mathf.Cos(phase)*77)+forward*(Mathf.Sin(phase*.67f)*61);
            axis=(aim-pos).normalized;
            length=upward?Vector3.Distance(aim,pos)+180:Mathf.Min(950,(pos.y-.45f)/Mathf.Max(.001f,-axis.y));
        }

        internal float Exposure(Vector3 p)
        {
            Sweep();
            var ray=p-pos;
            float t=Vector3.Dot(ray,axis);
            if(t<=0 || t>length) return 0;
            float r=2+t*Spread;
            return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,1,(ray-axis*t).sqrMagnitude/(r*r)));
        }
    }
    internal readonly List<Searchlight> Patrol=new();
}

public partial class HoverShip
{
    Track.Searchlight crossing;
    float exposureTime,reportUntil=-1;
    bool touched;
    internal bool SpotlightOn { get; private set; }
    internal bool Spotted=>SpotlightOn && exposureTime>=.16f;
    internal bool LightClear=>!SpotlightOn && Time.time<reportUntil;
    internal bool BrokeLight=>touched;
    internal int LightEntries { get; private set; }

    void ScanPatrol()
    {
        SpotlightOn=false;
        if(!controlEnabled || Recovering || Progress<0 || Progress>=FinishDistance) return;
        float here=track.Wrap(Progress);
        if(crossing==null)
        {
            foreach(var lamp in track.Patrol)
            {
                float gap=lamp.focus-here;
                if(gap< -145 || gap>167) continue;
                crossing=lamp;
                touched=false;
                exposureTime=0;
                break;
            }
        }
        if(crossing==null) return;
        float ahead=crossing.focus-here;
        float light=crossing.Exposure(track.Point(Progress,X,Y));
        SpotlightOn=light>.18f;
        if(SpotlightOn)
        {
            if(!touched) LightEntries++;
            touched=true;
            exposureTime+=Mathf.Min(Time.deltaTime,.05f);
        }
        else
        {
            if(exposureTime>0) reportUntil=Time.time+.68f;
            exposureTime=0;
        }
        if(ahead< -145 && (!SpotlightOn || ahead< -250))
        {
            if(!touched || SpotlightOn) reportUntil=Time.time+.68f;
            SpotlightOn=false;
            crossing=null;
        }
    }

    void EndPatrol()
    {
        SpotlightOn=false;
        crossing=null;
        reportUntil=-1;
    }
}
