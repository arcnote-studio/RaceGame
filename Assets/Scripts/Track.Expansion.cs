using System.Collections.Generic;
using UnityEngine;

// コースIDは記録保存用。階級内の並び替えで過去のベストを別コースに移さない。
public partial class Track
{
    public const int Mirage=13, Coral=14, Garden=15, Port=16, Dam=17, Glacier=18,
                     Dragon=19, Runway=20, Core=21, Caldera=22, Storm=23;
    public bool NewCircuit => CourseId>=Mirage;

    // 実寸の (左右, 標高, 前後, 角の半径)。隣接する直線を接線とする円弧で折り返す。
    // 直線の途中と円弧の両端で高度を滑らかにつなぐ。
    static Vector3[] Round(params Vector4[] knots)
    {
        var line=new List<Vector3>();
        Vector3 Pos(Vector4 k)=>new(k.x,k.y,k.z);
        void Add(Vector3 v)=>line.Add(new(v.x/HScale,v.y/Pace,v.z/HScale));
        int n=knots.Length;
        var start=new Vector3[n];
        var end=new Vector3[n];
        var axis=new Vector3[n];
        var angle=new float[n];
        for(int i=0;i<n;i++)
        {
            Vector3 p=Pos(knots[i]),a=p-Pos(knots[(i+n-1)%n]),b=Pos(knots[(i+1)%n])-p;
            a.y=b.y=0;
            angle[i]=Vector3.SignedAngle(a,b,Vector3.up);
            float tan=Mathf.Tan(Mathf.Abs(angle[i])*.5f*Mathf.Deg2Rad);
            float offset=Mathf.Min(knots[i].w*tan,.47f*Mathf.Min(a.magnitude,b.magnitude));
            start[i]=p-a.normalized*offset;
            end[i]=p+b.normalized*offset;
            axis[i]=start[i]+Vector3.Cross(Vector3.up,a.normalized)*(Mathf.Sign(angle[i])*offset/Mathf.Max(.0001f,tan));
        }
        for(int i=0;i<n;i++)
        {
            int count=Mathf.CeilToInt(Mathf.Abs(angle[i])/12);
            for(int k=0;k<count;k++)
                Add(axis[i]+Quaternion.AngleAxis(angle[i]*k/count,Vector3.up)*(start[i]-axis[i]));
            Vector3 a=end[i],b=start[(i+1)%n];
            int steps=Mathf.Max(1,Mathf.CeilToInt((b-a).magnitude/85));
            for(int j=0;j<steps;j++)
            {
                float t=(float)j/steps;
                Vector3 q=Vector3.Lerp(a,b,t);
                q.y=Mathf.SmoothStep(a.y,b.y,t);
                Add(q);
            }
        }
        return line.ToArray();
    }

    // 交差地点は上下に十分離す。直線を重ねた平面交差にしない。
    static Vector3[] Eight()
    {
        var line=new Vector3[96];
        for(int i=0;i<line.Length;i++)
        {
            float a=i*Mathf.PI*2/line.Length-.83f;
            line[i]=new(880*Mathf.Sin(2*a)/HScale,(213-154*Mathf.Cos(a))/Pace,1870*Mathf.Sin(a)/HScale);
        }
        return line;
    }

    static Vector3[] Star()
    {
        var points=new Vector4[10];
        for(int i=0;i<10;i++)
        {
            float a=i*Mathf.PI*.2f;
            float r=i%2==0?1920:865;
            points[i]=new(Mathf.Cos(a)*r,280+125*Mathf.Sin(2*a),Mathf.Sin(a)*r,i%2==0?166:278);
        }
        var route=Round(points);
        // 発進直後は直線を確保。
        var result=new Vector3[route.Length];
        for(int i=0;i<route.Length;i++) result[i]=route[(i+15)%route.Length];
        return result;
    }

    // できるだけ直線に筒を置き、カーブは手動で攻める区間として残す。
    Vector2 PlaceTube(Vector2 desired)
    {
        float cost=float.MaxValue;
        var chosen=desired;
        float length=Mathf.Clamp(desired.y-desired.x,794,1100);
        for(float a=desired.x-1060;a<=desired.x+1060;a+=40)
        {
            if(a<765 || a+length>Length-960) continue;
            float score=Mathf.Abs(desired.x-a)*.00036f;
            for(float s=a-155;s<a+length+65;s+=35)
                score+=Mathf.Max(0,Mathf.Abs(CurvatureH(s))-.0021f)*35;
            if(score<cost) { cost=score; chosen=new Vector2(a,a+length); }
        }
        return chosen;
    }

    // ギミックとゲートの設置場所を決める。減速してから次の目標に向き直れる余白を取る。
    float OpenStation(float initial,float span=0,bool avoidRepairs=true)
    {
        float chosen=initial,best=float.MaxValue;
        for(float a=initial-1350;a<initial+1351;a+=30)
        {
            if(a<370 || a+span>Length-285 || InTube(a,265) || InTube(a+span,265)) continue;
                if(avoidRepairs && System.Array.Exists(Repairs,g=>g.s>a-165 && g.s<a+span+165)) continue;
            float cost=Mathf.Abs(a-initial);
            for(float s=a-125;s<=a+span+140;s+=42)
                cost+=Mathf.Max(0,Mathf.Abs(CurvatureH(s))-.002f)*43000;
            if(cost<best) { best=cost; chosen=a; }
        }
        return chosen;
    }

    void AddApexGates(List<Gate> gates)
    {
        if(!NewCircuit && CourseId!=NeonBayId && CourseId!=2 && CourseId!=JadeRiftId) return;
        for(int ring=0;ring<(CourseId==Glacier?3:2);ring++)
        {
            float best=.0032f, at=0, side=0;
            for(float s=530;s<Length-380;s+=14)
            {
                float k=CurvatureH(s);
                if(Mathf.Abs(k)<.0027f || TubeAmount(s)>.12f) continue;
                float score=Mathf.Abs(k+.5f*(CurvatureH(s-55)+CurvatureH(s-105)))*.5f;
                if(score<=best || gates.Exists(g=>Mathf.Abs(g.s-s)<(g.apex?775:250)) ||
                    System.Array.Exists(Repairs,g=>Mathf.Abs(g.s-s)<155) ||
                    System.Array.Exists(Features,g=>Mathf.Abs(g.s-s)<340)) continue;
                best=score;
                side=Mathf.Sign(k);
                at=s;
            }
            if(at==0) break;
            float x=side*Mathf.Min(Bounds2D(at).x-29,Mathf.Clamp(.364f/best,42,73));
            gates.Add(new Gate(this,at,new Vector2(x,0),apex:true));
        }
    }

    static Course Expansion(string title,string description,string music,float tube1,float tube2,Vector3[] path)
    {
        return new Course(title,description,music,path,System.Array.Empty<float>(),new Vector2(tube1,tube1+.087f),new Vector2(tube2,tube2+.087f));
    }

    public float[] TargetStations { get; private set; }

    // チューブ位置確定後に決める。射線を確保し、水門などの回避中は射撃を要求しない。
    void PlaceTargets()
    {
        TargetStations=Route.stations;
        if(CourseId==Split || CourseId==Prism || CourseId==Night) return;
        if(CourseId==Infinity)
        {
            TargetStations=new float[]{.091f,.184f,.229f,.313f,.352f,.425f,.484f,.574f,.629f,.696f,.782f,.892f};
            return;
        }
        if(!NewCircuit) return;
        var slots=new List<float>();
        for(int i=0;i<12;i++)
        {
            float best=float.MaxValue, at=0;
            for(float s=405;s<Length-280;s+=27)
            {
                if(InTube(s,224) || slots.Exists(p=>Mathf.Abs(p-s)<392) ||
                   System.Array.Exists(Hazards,h=>Mathf.Abs(h.s-s)<355) ||
                   System.Array.Exists(Repairs,g=>Mathf.Abs(g.s-s)<102) ||
                   System.Array.Exists(BoostGates,g=>Mathf.Abs(g.s-s)<118)) continue;
                float cost=Mathf.Abs(s-(i+.5f)*Length/12)+Mathf.Abs(CurvatureH(s-120))*46000;
                if(cost<best) { best=cost; at=s; }
            }
            if(at!=0) slots.Add(at);
        }
        slots.Sort();
        TargetStations=slots.ConvertAll(p=>p/Length).ToArray();
    }
}
