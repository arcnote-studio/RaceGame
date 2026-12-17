using System.Collections.Generic;
using UnityEngine;

// 低空で押しのけた砂や水を地表に残す。全機で粒子枠と描画を共有し、乱数はレースと分離する。
[DefaultExecutionOrder(126)]
public sealed class SurfaceWake : MonoBehaviour
{
    enum Surface { Sand, Water, Dust, Salt }
    struct Puff
    {
        public Vector3 origin,velocity;
        public Color color;
        public float size,age,life;
        public bool spray;
    }
    const int Capacity=224;
    readonly Puff[] particles=new Puff[Capacity];
    readonly float[] pending=new float[GameBootstrap.ShipCount];
    readonly List<Vector3> verts=new(4*Capacity);
    readonly List<Vector4> uv=new(4*Capacity);
    readonly List<Color32> colors=new(4*Capacity);
    readonly List<int> indices=new(6*Capacity);
    readonly System.Random rng=new(701);
    Mesh mesh;
    MeshRenderer display;
    GameBootstrap race;
    Transform view;
    int next;
    float Random01()=>(float)rng.NextDouble();

    public static void Install(GameBootstrap game,Camera camera)
    {
        int id=game.track.CourseId;
        if(id is Track.Dunes or Track.HighriseId or Track.Runway or Track.Mirage
            or Track.TidalId or Track.CaveId or Track.Coral or Track.Port)
        {
            var fx=game.gameObject.AddComponent<SurfaceWake>();
            fx.race=game;
            fx.view=camera.transform;
            fx.mesh=RaceArt.Own(new Mesh { name="Surface wake" });
            fx.mesh.MarkDynamic();
            var mat=RaceArt.Own(new Material(Resources.Load<Shader>("SurfaceMist")));
            mat.mainTexture=Resources.Load<Texture2D>("CloudSea");
            fx.display=AeroMesh.Put(game.transform,fx.mesh,mat);
            fx.display.enabled=false;
        }
    }

    static float SurfaceAt(Track track,Vector3 point,float x,out Surface surface)
    {
        surface=Surface.Water;
        switch(track.CourseId)
        {
            case Track.Dunes:
                float y=track.Sand.Level(point,out bool wet);
                surface=wet ? Surface.Water : Surface.Sand;
                return y;
            case Track.HighriseId:
                surface=Surface.Dust;
                return Mathf.Abs(x)<72 ? 0 : .45f;
            case Track.Runway:
                surface=Surface.Dust;
                bool strip=Mathf.Abs(point.z-480)<1715 &&
                    Mathf.Min(Mathf.Abs(point.x),Mathf.Abs(point.x-634))<87;
                return strip ? -24 : -26;
            case Track.Mirage: surface=Surface.Salt; return -64;
            case Track.CaveId: return -38;
            case Track.TidalId: return LandscapeBatch.Sea;
            default: return -64; // CORAL REEF / CARGO PORT
        }
    }

    void Emit(HoverShip ship,int slot,float dt)
    {
        Vector3 p=ship.transform.position;
        var track=race.track;
        if(!ship.controlEnabled || ship.Recovering || ship.Speed<48 || ship.OnWall ||
           ship.TubeAmount>.08f || track.InTube(ship.Progress,110) ||
           (p-view.position).sqrMagnitude>425*425) return;
        float ground=SurfaceAt(track,p,ship.X,out Surface surface);
        float h=p.y-ground;
        if(h<0) return;
        bool water=surface==Surface.Water;
        float limit=surface==Surface.Dust?35:water?56:49;
        float intensity=Mathf.SmoothStep(1,0,(h-8)/(limit-8))*Mathf.InverseLerp(48,156,ship.Speed);
        if(intensity<.025f) return;
        var dir=Vector3.ProjectOnPlane(ship.MoveDir,Vector3.up).normalized;
        var right=Vector3.Cross(Vector3.up,dir);
        bool player=ship==race.ship;
        Color tint=surface switch {
            Surface.Water=>new(.62f,.92f,1),
            Surface.Sand=>new(1,.58f,.22f),
            Surface.Salt=>new(.99f,.89f,.72f),
            _=>new(.58f,.56f,.51f)
        };
        pending[slot]+=dt*(player?35:17)*(.45f+.55f*intensity);
        int count=Mathf.Min(4,(int)pending[slot]);
        pending[slot]-=Mathf.Floor(pending[slot]);
        for(int j=0;j<count;j++)
        for(int side=-1;side<=1;side+=2)
        {
            float k=Random01();
            float width=2.7f+3.4f*k+.11f*h;
            // 衝撃波の前縁で左右へ弾け、後方ほど広がって減速する。
            var q=p+right*(width*side)+dir*(3.4f+h*.59f+Random01()*4-j*ship.Speed*dt/count);
            q.y=ground+.48f;
            float lift=(water?29:21)+k*17;
            var v=right*(side*(11+k*14))+dir*(ship.Speed*(player?.79f:.23f))+Vector3.up*lift;
            tint.a=intensity*(water?.55f:surface==Surface.Dust?.31f:.53f);
            particles[next]=new Puff {
                origin=q,velocity=v,life=.46f+k*.36f,
                color=tint,size=1.8f+2.1f*k+.066f*h
            };
            next=(next+1)%Capacity;

            // 雲状の巻き上げとは別に、翼端の外へ飛び散る水滴・砂粒を短い弧で描く。
            if(!player || h>32) continue;
            int drops=water?4:2;
            for(int n=0;n<drops;n++)
            {
                float t=Random01();
                Color glint=water ? new Color(.88f,.99f,1) :
                    surface==Surface.Sand ? Color.Lerp(new(.34f,.105f,.02f),new(1,.86f,.44f),t) : new(.9f,.86f,.81f);
                glint.a=intensity*(surface==Surface.Dust?.5f:.91f);
                float rise=Mathf.Min((water?43:34)+t*32,4*h+20);
                particles[next]=new Puff {
                    origin=q+dir*(Random01()*4)+right*(side*Random01()*3),
                    velocity=dir*(ship.Speed*(.74f+.22f*t))+right*(side*(14+21*Random01()))+Vector3.up*rise,
                    life=.19f+.13f*t,color=glint,size=(water?.073f:.039f)+Random01()*.062f,spray=true
                };
                next=(next+1)%Capacity;
            }
        }
    }

    void LateUpdate()
    {
        if(race.Paused) return;
        if(race.phase!=GameBootstrap.Phase.Race || race.ship.OnWall || race.track.InTube(race.ship.Progress,58))
        {
            // 進入前に残った煙も筒や壁越しに出さない。
            if(display.enabled || next!=0)
            {
                System.Array.Clear(particles,0,Capacity);
                System.Array.Clear(pending,0,pending.Length);
                next=0; display.enabled=false;
            }
            return;
        }
        float dt=Mathf.Min(.09f,Time.deltaTime);
        for(int i=0;i<race.racers.Count;i++)
            if(!race.racers[i].finished) Emit(race.racers[i].ship,i,dt);
        verts.Clear(); colors.Clear(); uv.Clear(); indices.Clear();
        Vector3 forward=view.forward,eye=view.position;
        for(int i=0;i<particles.Length;i++)
        {
            ref var puff=ref particles[i];
            if(puff.life<=puff.age) continue;
            float t=puff.age+=dt;
            if(t>=puff.life) continue;
            float k=t/puff.life;
            var center=puff.origin+puff.velocity*(t*(1-.46f*k));
            center.y-=t*t*(puff.spray?61:14);
            float size=puff.size*(1+1.25f*k);
            float z=Vector3.Dot(forward,center-eye);
            if(z<1 || z>470) continue;
            Vector3 x=view.right*size,y=view.up*(size*.73f);
            if(puff.spray)
            {
                var tangent=puff.velocity*(1-.92f*k)-Vector3.up*(122*t);
                y=Vector3.ProjectOnPlane(tangent,forward)*.017f;
                x=Vector3.Cross(y,forward).normalized*size;
            }
            Color tint=puff.color;
            tint.a*=Mathf.Min(1,z/8)*(1-k)*(1-k);
            int a=verts.Count;
            verts.Add(center-x-y); verts.Add(center-x+y); verts.Add(center+x+y); verts.Add(center+x-y);
            float grain=puff.spray?1:0,seed=(i%23)*.043f;
            uv.Add(new(-1,-1,grain,seed)); uv.Add(new(-1,1,grain,seed));
            uv.Add(new(1,1,grain,seed)); uv.Add(new(1,-1,grain,seed));
            for(int j=0;j<4;j++) colors.Add(tint);
            indices.Add(a); indices.Add(a+1); indices.Add(a+2);
            indices.Add(a); indices.Add(a+2); indices.Add(a+3);
        }
        display.enabled=verts.Count>0;
        if(!display.enabled) return;
        mesh.Clear();
        mesh.SetVertices(verts); mesh.SetUVs(0,uv); mesh.SetColors(colors);
        mesh.SetTriangles(indices,0);
    }
}
