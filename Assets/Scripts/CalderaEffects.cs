using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// 煙、熱光、溶岩のしぶきは1枚の動的メッシュ。粒ごとのオブジェクトやライトは作らない。
[DefaultExecutionOrder(90)]
sealed class CalderaEffects : MonoBehaviour
{
    const float Smoke=0, Halo=.5f, Spark=1;
    const int Capacity=1280;
    readonly List<(Vector3 center,float size)> vents=new();
    readonly List<Vector3> points=new(4*Capacity);
    readonly List<Vector2> uv=new(4*Capacity);
    readonly List<Color> parameters=new(4*Capacity);
    readonly List<int> indices=new(6*Capacity);
    readonly Vector3[] scatter=new Vector3[128];
    Mesh mesh;
    Track track;
    Transform eye;
    Vector3 right,up,forward,origin;
    float time;

    public void Init(Track course)
    {
        track=course;
        mesh=RaceArt.Own(new Mesh { name="Caldera ash and sparks" });
        mesh.MarkDynamic();
        var mat=RaceArt.Own(new Material(Resources.Load<Shader>("CalderaPlume")));
        mat.SetTexture("_Ash",Resources.Load<Texture2D>("CalderaAsh"));
        AeroMesh.Put(transform,mesh,mat);
        for(int k=0;k<Capacity;k++)
        {
            int v=4*k;
            indices.Add(v); indices.Add(v+1); indices.Add(v+2);
            indices.Add(v); indices.Add(v+2); indices.Add(v+3);
            uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.one); uv.Add(Vector2.right);
        }
        var rng=new System.Random(712614);
        for(int k=0;k<scatter.Length;k++)
        {
            float angle=k*2.39996f;
            float radius=.21f+.79f*(float)rng.NextDouble();
            scatter[k]=new Vector3(Cos(angle)*radius,(float)rng.NextDouble(),Sin(angle)*radius);
        }
    }

    public void Vent(Vector3 p,float size) => vents.Add((p,size));

    // 奥の煙を先に描き、手前にある発光粒子の明るさを残す。
    void Quad(Vector3 p,Vector3 x,Vector3 y,float kind,float heat,float intensity)
    {
        if(intensity<.006f || points.Count>=Capacity*4) return;
        points.Add(p-x-y); points.Add(p-x+y); points.Add(p+x+y); points.Add(p+x-y);
        Color settings=new(kind,heat,intensity,1);
        for(int i=0;i<4;i++) parameters.Add(settings);
    }

    void Puff(Vector3 p,float r,float angle,float heat,float opacity)
    {
        float x=Cos(angle)*r,y=Sin(angle)*r;
        Quad(p,right*x+up*y,up*x-right*y,Smoke,heat,opacity);
    }

    void Glow(Vector3 p,float r,float heat,float gain)
        => Quad(p,right*r,up*r,Halo,heat,gain);

    void Streak(Vector3 p,Vector3 motion,float radius,float heat,float gain)
    {
        Vector3 axis=motion-forward*Vector3.Dot(motion,forward);
        Vector3 along=axis.sqrMagnitude>.001f?axis.normalized:up;
        Quad(p,Vector3.Cross(along,forward)*radius,axis+along*radius,Spark,heat,gain);
    }

    void LateUpdate()
    {
        if(eye==null) eye=Camera.main.transform;
        if(Time.timeScale==0 && mesh.vertexCount!=0) return;
        right=eye.right; up=eye.up; forward=eye.forward; origin=eye.position;
        time=Time.time;
        points.Clear();
        parameters.Clear();
        for(int i=0;i<vents.Count;i++)
        {
            var (p,r)=vents[i];
            float dist=(p-origin).magnitude;
            if(dist>1800 || Vector3.Dot(p-origin,forward)<.31f*dist-110) continue;
            float fade=1-SmoothStep(0,1,InverseLerp(920,1800,dist));
            Plume(p,r,fade,i);
        }
        foreach(var h in track.Hazards)
        {
            var delta=h.moving.parent.position-origin;
            if(delta.sqrMagnitude<1360*1360 && Vector3.Dot(delta,forward)>-128) ActiveVent(h);
        }
        mesh.Clear(false);
        if(points.Count==0) return;
        mesh.SetVertices(points);
        mesh.SetColors(parameters);
        mesh.SetUVs(0,uv,0,points.Count);
        mesh.SetTriangles(indices,0,points.Count/4*6,0);
    }

    // 吹き上がるたびに噴出量が変わる。噴煙は風下へふくらみ、火口から離れるほど暗くなる。
    void Plume(Vector3 p,float size,float opacity,int seed)
    {
        float phase=time*(size<20?.55f:.162f)+seed*.673f;
        float pulse=.5f+.5f*Sin(phase*8.9f);
        int count=opacity>.6f?8:5;
        for(int k=count-1;k>=0;k--)
        {
            float age=(k+Repeat(phase*count,1))/count;
            var noise=scatter[(seed*11+(k-FloorToInt(phase*count)))&127];
            float drift=age*(2.7f+noise.x);
            var center=p+size*new Vector3(drift+noise.z*.41f,age*(4.6f+noise.y),age*noise.z);
            float glow=Clamp01(1.12f-2.25f*age)*(.76f+.24f*pulse);
            Puff(center,size*(.67f+1.36f*age),noise.y*6+age*1.25f,glow,
                opacity*.89f*Clamp01((1-age)*3.6f)*Clamp01(age*13));
        }
        Glow(p+Vector3.up*size*.21f,2.75f*size,.38f,opacity*(.69f+.45f*pulse));
        if(opacity<.59f) return;
        // 放物線を描く噴泉。速度ベクトルに沿ってしぶきを引き伸ばす。
        for(int k=0;k<28;k++)
        {
            var noise=scatter[(k+seed*7)&127];
            float age=Repeat(time*(.62f+.29f*noise.y)+k*.317f,1);
            float height=(.61f+noise.y*1.92f)*(.75f+.33f*pulse);
            Vector3 reach=new(noise.x*1.84f,0,noise.z*1.84f);
            Vector3 point=p+size*(reach*age+Vector3.up*(4*height*age*(1-age)));
            Vector3 velocity=size*(reach+Vector3.up*(4*height*(1-2*age)));
            float radius=size*(.015f+.028f*noise.y);
            Streak(point,velocity*.029f,radius,.92f-.61f*age,opacity*2.32f);
            if(k%3==0) Glow(point,radius*7,.33f,opacity*.69f);
        }
    }

    // 危険な噴石はコースの4か所だけ。直前の噴き上がりと対岸の着弾を同じ周期で同期。
    void ActiveVent(Track.Hazard h)
    {
        var basis=h.moving.parent;
        float age=h.Age(time);
        const float launch=Track.Hazard.Launch, landing=launch+Track.Hazard.Flight;
        Vector3 source=basis.TransformPoint(h.LavaAtAge(0));
        Vector3 target=basis.TransformPoint(h.LavaAtAge(landing));
        float since=age-launch;
        float impact=Repeat(age-landing,Track.Hazard.Period);
        float charge=Clamp01(1-Abs(since)*1.56f);
        Puff(source+Vector3.up*22,37,1+.2f*time,.45f+charge*.53f,.55f);
        Glow(source+Vector3.up*14,48+charge*49,.35f+charge*.48f,.83f+2*charge);
        if(since>-.27f && since<1.19f) Burst(source,since+.27f,1.46f,1.2f);
        if(impact<.73f) Burst(target,impact,.73f,.63f);
        if(since<0) return;
        for(int i=17;i>0;i--)
        {
            float lag=i*.061f;
            if(lag>since || age-lag>landing) continue;
            float t=lag/1.05f;
            var noise=scatter[i*7];
            var p=basis.TransformPoint(h.LavaAtAge(age-lag));
            var drift=new Vector3(noise.z,noise.y,noise.x);
            p+=drift*t*15+Vector3.up*(t*t*17);
            Puff(p,12+14*t,noise.y*6+t,1-Clamp01(t*1.35f),(.99f-.48f*t)*(1-t*t));
            Glow(p,23-9*t,.56f-.43f*t,.59f*(1-t));
            if(t<.56f)
            {
                var flame=p+drift*11*Sin(13*time+i*2.27f);
                Puff(flame,13*(1-t),noise.z*5-t*3,1,1-t*1.73f);
                Glow(flame,17*(1-t),.95f-t,1.13f*(1-t));
            }
        }
        for(int i=0;i<26;i++)
        {
            var noise=scatter[i+46];
            float lag=Repeat(time*1.41f+noise.y,1)*.79f;
            if(lag>since || age-lag>landing) continue;
            var speed=new Vector3(noise.x*31,(noise.y-.5f)*57,noise.z*34);
            var point=basis.TransformPoint(h.LavaAtAge(age-lag))+speed*lag-Vector3.up*(33*lag*lag);
            Streak(point,(speed-Vector3.up*66*lag)*.066f,1.16f-lag,.96f-lag,2.7f*(1-lag));
        }
        if(age<landing) Glow(h.moving.position,46,.55f,1.36f);
    }

    void Burst(Vector3 origin,float elapsed,float length,float size)
    {
        float age=elapsed/length;
        float fade=1-age;
        Glow(origin+Vector3.up*13,size*(44+age*82),fade,fade*2);
        for(int k=0;k<39;k++)
        {
            var n=scatter[k+78];
            float high=27+n.y*83;
            Vector3 spread=new(n.x*87,0,n.z*87);
            var p=origin+size*(spread*age+Vector3.up*(4*high*age*fade));
            Streak(p,(spread+Vector3.up*(4*high*(1-2*age)))*(.035f*size),size*(1.05f+1.45f*n.y),fade,2.73f*fade);
            if(k%4==0) Glow(p,14*size,.48f,fade);
        }
    }
}
