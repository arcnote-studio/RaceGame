using System.Collections.Generic;
using UnityEngine;

// 全機の煙、光点、照射をカメラ更新後に1つのメッシュへ。レース中に粒ごとのGameObjectは作らない。
[DefaultExecutionOrder(130)]
public sealed class ShotTrails : MonoBehaviour
{
    GameBootstrap game;
    Transform view;
    Mesh mesh;
    MeshRenderer display;
    readonly List<Vector3> points=new(4608);
    readonly List<Color32> colors=new(4608);
    readonly List<Vector3> coords=new(4608);
    readonly List<int> indices=new(6912);

    public void Init(GameBootstrap owner,Camera cam)
    {
        game=owner;
        view=cam.transform;
        mesh=RaceArt.Own(new Mesh { name="Flight trails" });
        mesh.MarkDynamic();
        var mat=RaceArt.Own(new Material(Resources.Load<Shader>("FlightTrail")));
        display=AeroMesh.Put(transform,mesh,mat);
        display.enabled=false;
    }

    void LateUpdate()
    {
        if (game==null || game.Paused) return;
        if (game.phase==GameBootstrap.Phase.Race)
            foreach (var r in game.racers)
            {
                r.gun.DrawTrails(this);
                r.ship.DrawProtection(this,r.isPlayer);
                if(game.track.CourseId==Track.Night) r.ship.DrawBattery(this,r.isPlayer);
            }
        if(game.track!=null && game.track.CourseId==Track.Night && game.player?.ship!=null)
            SweepLights(game.track,game.player.ship);
        display.enabled=points.Count>0;
        if (!display.enabled) return;
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetColors(colors);
        mesh.SetUVs(0,coords);
        mesh.SetTriangles(indices,0);
        points.Clear(); coords.Clear(); colors.Clear(); indices.Clear();
    }

    float Depth(Vector3 p) => Vector3.Dot(p-view.position,view.forward);

    // 両端を共有して曲がり角に穴が開かない帯を作る。複数の帯を並べるときは同じ列につなぐ。
    void Pair(Vector3 p,Vector3 edge,Color color,float v,int mode,bool join,int strands=1)
    {
        int i=points.Count;
        points.Add(p-edge); points.Add(p+edge);
        colors.Add(color); colors.Add(color);
        coords.Add(new Vector3(-1,v,mode)); coords.Add(new Vector3(1,v,mode));
        if (!join) return;
        int prev=i-2*strands;
        indices.Add(prev); indices.Add(prev+1); indices.Add(i+1);
        indices.Add(prev); indices.Add(i+1); indices.Add(i);
    }

    void Glow(Vector3 p,float radius,Color color)
    {
        Vector3 x=view.right*radius,y=view.up*radius;
        Pair(p-y,x,color,-1,2,false);
        Pair(p+y,x,color,1,2,true);
    }

    // 機体と一緒に動く球面上の放電。裏側で受けた砲火は、飛来した側の縁から手前に回り込む。
    internal void Discharge(Transform bubble,Vector3 source,float age,bool player)
    {
        float z=Depth(bubble.position);
        if(z<4 || z>220) return;
        var frame=bubble.localToWorldMatrix;
        var eye=bubble.InverseTransformPoint(view.position).normalized;
        float front=Vector3.Dot(source,eye);
        if(front<.68f)
        {
            var side=source-eye*front;
            if(side.sqrMagnitude<.001f) side=Vector3.Cross(eye,Vector3.right);
            source=eye*.68f+side.normalized*.7332f;
        }
        var across=Vector3.Cross(source,Mathf.Abs(source.y)<.9f?Vector3.up:Vector3.right).normalized;
        var along=Vector3.Cross(source,across);
        float power=(1-age)*(1-.42f*Mathf.Sin(age*14));
        float reach=.22f+.98f*Mathf.SmoothStep(0,1,age*2.5f);
        float width=Mathf.Clamp(z*.005f,.035f,.16f);
        Glow(frame.MultiplyPoint3x4(source),width*11,new Color(.14f,.68f,1,power*.87f));

        Vector3 Arc(Vector3 start,Vector3 dir,float length,float seed,int steps,bool fork)
        {
            var joint=start;
            var bend=Vector3.Cross(start,dir).normalized;
            var axis=frame.MultiplyVector(bend).normalized;
            for(int k=0;k<=steps;k++)
            {
                float t=k/(float)steps;
                float jitter=Mathf.Sin(k*8.71f+seed+Mathf.Floor(age*7)*1.21f)*.047f
                             +Mathf.Sin(k*4.05f+seed*3.7f)*.041f;
                jitter*=Mathf.Min(1,length*1.37f);
                float a=length*t;
                var n=(start*Mathf.Cos(a)+dir*Mathf.Sin(a)+bend*(k==0?0:jitter)).normalized;
                if(k==4) joint=n;
                var pos=frame.MultiplyPoint3x4(n);
                float opacity=power*(1-t*t)*Mathf.InverseLerp(.38f,.56f,Vector3.Dot(n,eye));
                float radius=width*(fork?.68f:1.12f)*(1-.49f*t);
                Pair(pos,axis*(radius*3.8f),new Color(.024f,.29f,1,opacity*.53f),0,0,k>0,2);
                Pair(pos,axis*radius,new Color(.34f,.96f,1,opacity*1.35f),0,0,k>0,2);
            }
            return joint;
        }
        int count=player?5:3;
        for(int j=0;j<count;j++)
        {
            float angle=j*(2*Mathf.PI/count)+source.y*2+.31f;
            var dir=across*Mathf.Cos(angle)+along*Mathf.Sin(angle);
            float length=reach*(1-.23f*(j%3));
            var start=Arc(source,dir,length,1.7f*j,13,false);
            if(!player || j%2==1) continue;
            var fork=Vector3.ProjectOnPlane(dir+Vector3.Cross(source,dir)*1.26f,start).normalized;
            Arc(start,fork,length*.44f,j+2,7,true);
        }
    }

    // 自機の噴射口に光を集め、解除できる瞬間だけ短い十字の光を開く。
    // 点火後の放射・噴流とは分け、保持中は機体色の光芯だけを残す。
    internal void DriftCharge(Airframe model,float charge,float age)
    {
        var tr=model.Body.transform;
        var tint=model.ExhaustColor.linear;
        float flash=age<0 ? 0 : 1-Mathf.SmoothStep(0,1,age/.19f);
        Vector3 right=view.right,up=view.up;
        foreach(var nozzle in model.Nozzles)
        {
            var p=tr.TransformPoint(nozzle)-tr.forward*.32f;
            tint.a=.86f*charge;
            Glow(p,.46f+.77f*charge+.55f*flash,tint);
            if(flash<=0) continue;
            tint.a=flash;
            float reach=.64f+1.55f*flash;
            Glint(right*reach,up*.145f);
            Glint(up*(reach*.64f),right*.115f);

            void Glint(Vector3 span,Vector3 width)
            {
                Color end=tint;
                end.a=0;
                Pair(p-span,width*.08f,end,0,0,false);
                Pair(p,width,tint,0,0,true);
                Pair(p+span,width*.08f,end,0,0,true);
            }
        }
    }

    // 各ノズルから短い光の筋を放射し、収束時は先端を機体後方へ引き込む。
    internal void IgnitionBurst(Airframe model,bool turbo,bool player)
    {
        var tr=model.Body.transform;
        float depth=Depth(tr.position);
        if (depth<4 || depth>140 || (!player && depth<10)) return;
        float pulse=model.Ignition;
        float fade=pulse*(player?1:.58f*Mathf.InverseLerp(140,60,depth));
        float reach=pulse*(turbo?5.1f:3.65f)*(player?1:.75f);
        Color tint=model.ExhaustColor.linear;
        int rays=player?(turbo?20:15):8;
        foreach(var nozzle in model.Nozzles)
        {
            var root=tr.TransformPoint(nozzle);
            tint.a=.83f*fade;
            Glow(root-tr.forward*.2f,.88f*pulse,tint);
            for(int i=0;i<rays;i++)
            {
                float angle=2.39996f*i+nozzle.x*.37f+nozzle.y;
                float x=Mathf.Cos(angle), y=Mathf.Sin(angle);
                // 内側の筋を短くし、多発機の中央や前方の視界を白く埋めない。
                float outward=1+.36f*Mathf.Min(0,x*Mathf.Clamp(nozzle.x,-1,1));
                var radial=tr.right*x + tr.up*(y*.59f);
                float size=reach*outward*(1-.095f*(i%5));
                var tail=tr.forward*(1.15f+2.1f*(1-pulse)+.22f*(i%4));
                var edge=Vector3.Cross(view.forward,radial*size-tail).normalized;
                float width=(i%3==0?.18f:.087f)*pulse;
                tint.a=.5f*fade;
                Pair(root,edge*width,tint,0,0,false);
                tint.a=fade;
                Pair(root+radial*(size*.37f)-tail*.29f,edge*width,tint,.37f,0,true);
                tint.a=0;
                Pair(root+radial*size-tail,edge*.006f,tint,1,0,true);
            }
        }
    }

    // 翼端から噴射口と同色の細い光跡を伸ばす。遠い相手は噴射口の色だけで示す。
    internal void DriftWake(HoverShip ship,Vector3 tip,bool player)
    {
        var tr=ship.transform;
        float depth=Depth(tr.position);
        if (depth<4 || depth>220 || (!player && depth<=10)) return;
        float weight=ship.DriftTurboLight*(player ? 1 : .66f*Mathf.InverseLerp(220,100,depth));
        float length=Mathf.Min(9,depth*.69f)*Mathf.Clamp01(ship.LaunchAge*12);
        // 頂点色は噴射材質の _Tint と同じリニア色で渡す。
        Color color=ship.ExhaustColor.linear;
        int steps=player?8:4;
        for(int side=-1;side<=1;side+=2)
        {
            Vector3 root=tr.TransformPoint(new Vector3(side*tip.x,tip.y,tip.z));
            Vector3 axis=tr.right*side;
            color.a=weight;
            Glow(root,.36f,color);
            for(int i=0;i<=steps;i++)
            {
                float u=i/(float)steps;
                Vector3 p=root-ship.MoveDir*(u*length)+axis*(.35f*u*u);
                color.a=weight*(1-u);
                Pair(p,axis*(.21f-.12f*u),color,u,0,i>0);
            }
        }
    }

    // 実際の飛行距離を使うと一瞬でカメラを追い越すため、機体を基準に二筋の螺旋を引く。
    internal void RollWake(Transform ship, Airframe model, bool player)
    {
        float z = Depth(ship.position);
        if (z < 5 || z > 260 || (!player && z <= 10)) return;
        float age = model.RollAge;
        float start = Mathf.Max(0, age-Airframe.WakeDuration);
        float end = Mathf.Min(age, Airframe.RollDuration);
        if (end <= start) return;
        float fade = Mathf.SmoothStep(0,1,age/.042f) * (1-Mathf.SmoothStep(0,1,(age-end)/Airframe.WakeDuration));
        float strength = player ? 1 : .62f * Mathf.InverseLerp(10,24,z) * Mathf.InverseLerp(260,140,z);
        var frame = ship.localToWorldMatrix;
        int steps = player ? 18 : 10;
        int strands = player ? 4 : 2;
        var tip = model.WingTip;
        var rise = Vector3.zero;
        for (int i=0; i<=steps; i++)
        {
            float u = i/(float)steps;
            float at = Mathf.Lerp(end,start,u);
            float tail = (age-at)/Airframe.WakeDuration;
            model.RollPose(at, out var offset, out var rotation);
            // 筒で浮き上がる分に残光も追従させ、旋回の輪郭を保つ。
            if (i==0) rise = offset;
            offset = Vector3.Lerp(offset,rise,.72f);
            var axis = frame.MultiplyVector(rotation*Vector3.right);
            float behind = 2.35f*(end-at)/Airframe.WakeDuration;
            var center = frame.MultiplyPoint3x4(offset + rotation*Vector3.up*tip.y + Vector3.forward*(tip.z-behind));
            if (i==0)
            {
                var spark = new Color(1,.19f,.025f,fade*strength);
                Glow(center-axis*tip.x,.47f*fade,spark);
                Glow(center+axis*tip.x,.47f*fade,spark);
            }
            float width = (1-u)*(1-tail*.3f);
            float light = strength*fade*width;
            for (int side=-1; side<=1; side+=2)
            {
                var radial = axis*side;
                var pos = center+radial*tip.x;
                Pair(pos,radial*(.38f*width),new Color(1,.024f,.05f,light),tail,0,i!=0,strands);
                if (player)
                    Pair(pos+radial*(.17f+.66f*u),radial*(.085f*width),
                        new Color(1,.32f,.032f,light*.79f),tail,0,i!=0,strands);
            }
        }
    }

    // 弾かれた瞬間の翼の角度から両側へ短い光跡を伸ばす。反撃用の弾は生成しない。
    internal void Ricochet(Transform ship,Airframe model,float age)
    {
        float z=Depth(ship.position);
        if (z<4 || z>820) return;
        model.RollPose(model.RollAge-age,out var lift,out var pose);
        var axis=ship.rotation*pose;
        var center=ship.TransformPoint(lift)-ship.forward;
        float t=Mathf.Clamp01(age/.14f), scale=Mathf.Clamp(z*.013f,1,7);
        var spark=new Color(.22f,.85f,1,1-t*t);
        for (int sign=-1;sign<=1;sign+=2)
        {
            var outwards=axis*(Vector3.right*sign);
            var origin=center+outwards*(model.WingTip.x*.76f);
            Glow(origin,.82f*scale*(1-t),spark);
            for (int i=-1;i<=1;i++)
            {
                var dir=(outwards+axis*Vector3.up*(i*.37f)-ship.forward*.19f)*scale;
                var tip=origin+dir*((i==0 ? 3.8f : 1.7f)+t*6);
                Line(tip-dir*(i==0 ? 4 : 2),tip,.034f*scale,.15f*scale*(1-t),spark,.14f);
            }
        }
    }

    // 煙・曳光と同じメッシュに追加。遠方の着弾も見える大きさを確保し、至近では制限する。
    internal void MissileBurst(Vector3 origin,Vector3 drift,float age,float spin)
    {
        float t=age/.34f;
        if (t>=1) return;
        var center=origin+drift*age;
        float z=Depth(center);
        if (z<3 || z>960) return;
        float radius=Mathf.Min(z*.14f,Mathf.Clamp(4.5f+z*.027f,0,23))*(1-.58f*Mathf.Exp(-t*11));
        var x=view.right*(spin*radius);
        var y=view.up*radius;
        var hot=new Color(1,1,1,1-t*t);
        Pair(center-y,x,hot,-1,4,false);
        Pair(center+y,x,hot,1,4,true);
    }

    void Line(Vector3 a,Vector3 b,float width,float widthEnd,Color c,float tail)
    {
        Vector3 edge=Vector3.Cross(a-view.position,b-a).normalized;
        var start=c;
        start.a*=tail;
        Pair(a,edge*width,start,0,0,false);
        Pair(b,edge*widthEnd,c,1,0,true);
    }

    internal void InterceptorFlash(Vector3 origin,float age,bool player)
    {
        if(age<.2f && Depth(origin)>2)
            Glow(origin,15*(1-age/.2f),new Color(1,.18f,.025f,player?1:.58f));
    }

    // 弾ごとの発光と破裂も機体の軌跡と一緒に描画する。
    internal void Flak(Vector3 origin,Vector3 end,float age,float duration,int index,bool player,bool high)
    {
        float f=age/duration;
        float strength=player?1:.43f;
        if(f<1)
        {
            var path=end-origin;
            // 固定した銃口と着弾点を結ぶ直線上に、弾頭と直近の曳光だけを置く。
            var tip=Vector3.LerpUnclamped(origin,end,f);
            float z=Depth(tip);
            if(z<3 || z>1350) return;
            float scale=Mathf.Clamp(.0054f*z,.26f,4.9f);
            float trace=Mathf.Min(age,.084f);
            var tail=tip-path*(trace/duration);
            var hot=new Color(1,.137f,.012f,strength);
            var glow=new Color(1,.213f,.025f,.43f*strength);
            Line(tail,tip,scale*.25f,scale*1.64f,glow,.07f);
            Line(tail,tip,scale*.42f,scale*.69f,hot,.27f);
            Glow(tip,scale*2.25f,new Color(1,.58f,.075f,strength));
            if(age<.09f && Depth(origin)>2 && index%2==0)
                Glow(origin,(high?58:29)*(1-age/.09f),hot);
            return;
        }
        float t=age-duration;
        float depth=Depth(end);
        if(depth<7 || depth>930 || t>.55f) return;
        if(!player && t>.19f) return;
        float r=Mathf.Min(depth*.094f,high?24:13);
        float opacity=player?.88f:.3f;
        var center=end+Vector3.up*(11*t);
        var puff=new Color(.098f,.084f,.14f,opacity*.73f*(1-t/.55f));
        var x=view.right*r*(.53f+t*1.47f);
        var y=view.up*r*(.79f+t*.73f);
        Pair(center-y,x,puff,-1,3,false);
        Pair(center+y,x,puff,1,3,true);
        if(t>.29f) return;
        float a=1-t/.29f;
        Glow(center,r*(1+t*2),new Color(1,.24f,.035f,opacity*a));
        if(!player) return;
        var color=new Color(1,.32f,.03f,a*.95f);
        for(int j=0;j<5;j++)
        {
            float angle=j*2.4f+index*1.93f;
            var axis=view.right*Mathf.Cos(angle)+view.up*Mathf.Sin(angle);
            var p=center+axis*r*(.12f+t*(2.8f+j*.45f));
            Line(p-axis*(r*.28f),p,r*.016f,r*.042f,color,.1f);
        }
    }

    // 追尾表示を使わず、レースの判定に使う光円錐と同じ角度で描画する。
    void SweepLights(Track track,HoverShip player)
    {
        var eye=player.transform.position;
        float best=0;
        Vector4 tower=Vector4.zero,axis=Vector4.zero;
        foreach(var lamp in track.Patrol)
        {
            var p=lamp.pos;
            float distance=Vector3.Distance(eye,p);
            if(distance>1640) continue;
            float light=lamp.Exposure(eye);
            var dir=lamp.axis;
            float len=lamp.length;
            var end=p+dir*len;
            if(light>best)
            {
                best=light;
                tower=new Vector4(p.x,p.y,p.z,1);
                axis=new Vector4(dir.x,dir.y,dir.z,lamp.Spread);
            }
            if(Depth(p)<-30 && Depth(end)<-30) continue;
            var edge=Vector3.Cross(dir,p-view.position).normalized;
            float alpha=.32f*Mathf.InverseLerp(1640,670,distance);
            Color c=Color.Lerp(new Color(.43f,.69f,1),new Color(1,.56f,.21f),light);
            if(Depth(p)>3)
            {
                Glow(p,27,new Color(.64f,.83f,1,alpha*2.6f));
                Line(p-view.right*27,p+view.right*27,.35f,1.05f,new Color(.75f,.93f,1,.64f),.1f);
            }
            for(int j=0;j<=12;j++)
            {
                float t=j/12f;
                Vector3 center=Vector3.Lerp(p,end,t);
                c.a=alpha*(1-.54f*t)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,102,Depth(center)));
                if(dir.y>0) c.a*=Mathf.InverseLerp(1,.6f,t);
                Pair(center,edge*(2+len*t*lamp.Spread),c,t,5,j!=0);
            }
            if(end.y<1)
            {
                var dx=Vector3.Cross(dir,Vector3.up).normalized*(2+len*lamp.Spread);
                var dz=Vector3.Cross(dx,Vector3.up)/Mathf.Max(.22f,-dir.y);
                c.a=alpha*1.7f;
                Pair(end-dz,dx,c,-1,6,false);
                Pair(end+dz,dx,c,1,6,true);
            }
        }
        RaceArt.Shell.SetVector("_Tower",tower);
        RaceArt.Shell.SetVector("_Cone",axis);
    }

    public void Pulse(Vector3 point,Vector3 velocity,bool heavy,bool player)
    {
        float z=Depth(point);
        if (z<2 || z>1000) return;
        var ink=heavy?new Color(1,.195f,.02f):new Color(.04f,1,.53f);
        ink.a=player?1:.57f;
        float radius=Mathf.Clamp(.072f+z*.0075f,.15f,2.7f)*(heavy?1.7f:.82f);
        var tail=point-velocity.normalized*Mathf.Min(z*.31f,heavy?27:18);
        Line(tail,point,radius*.26f,radius*.83f,ink,.10f);
        Glow(point,radius*1.48f,ink);
    }

    public void Charge(Vector3 start,float fraction)
    {
        if (Depth(start)>1) Glow(start,.38f+fraction*1.06f,new Color(1,.27f,.045f,.92f));
    }

    public void Light(Vector3 start,Vector3 end,bool beam,float fade,bool player)
    {
        float distance=Depth(end);
        if (distance<.4f && Depth(start)<.4f) return;
        Color ink=beam?new Color(.025f,1,.68f):new Color(.64f,.14f,1);
        ink.a=(player?.96f:.68f)*fade;
        float width=(beam?MainCannon.BeamRadius:.38f)*(player?1:.7f);
        float far=width+Mathf.Clamp(distance*.006f,0,2.8f)*(beam?1.2f:1f);
        Line(start,end,width,far,ink,1);
        if (!beam)
        {
            var side=Vector3.Cross(view.up,end-start).normalized*.53f;
            var fringe=new Color(.19f,.86f,1,.67f*fade);
            Line(start+side,end+side*3,width*.35f,far*.32f,fringe,.28f);
            Line(start-side,end-side*3,width*.35f,far*.32f,fringe,.28f);
        }
        if (Depth(start)>.75f) Glow(start,width*3,ink);
        if (beam && distance>1) Glow(end,Mathf.Min(7,.65f+distance*.023f),ink);
    }

    public void Trail(Vector3[] path,int offset,int count,Vector3 tip,float age,float step,
        float life,bool flying,bool player,bool longRange,int strand)
    {
        bool join=false;
        Vector3 priorEdge=Vector3.zero;
        int first=Mathf.Max(0,Mathf.FloorToInt((age-life)/step));
        int n=flying?count+1:count;
        float strength=player?1:.57f;
        for (int i=first;i<n;i++)
        {
            var p=i==count?tip:path[offset+i];
            float d=Depth(p);
            if (d<1.6f || d>1100) { join=false; continue; }
            float f=i==count?0:Mathf.Clamp01((age-step*i)/life);
            var prev=i>0?path[offset+i-1]:p;
            var after=i+1<count?path[offset+i+1]:tip;
            Vector3 edge=Vector3.Cross(p-view.position,after-prev).normalized;
            if (edge.sqrMagnitude<.5f) edge=join?priorEdge:view.right;
            if (join && Vector3.Dot(edge,priorEdge)<0) edge=-edge;
            priorEdge=edge;
            float size=Mathf.Clamp(d*.0135f+.016f,.085f,3.05f);
            float along=(i==count?age/step:i)+strand*11;
            float width=size*(.57f+f*1.62f)*(.98f+.17f*Mathf.Sin(along*1.05f));
            float alpha=(1-f*f)*strength*Mathf.Clamp01((d-1.6f)*.33f);
            var smoke=new Color(.97f,.99f,1,alpha*.82f);
            Pair(p,edge*width,smoke,along,1,join);
            join=true;
        }
        // 薄くなる煙の輪郭を小さな渦で崩す。古い節ほど膨張しながら流れる。
        Vector3 right=view.right, up=view.up;
        for (int i=first+(first%2);i<count;i+=2)
        {
            var p=path[offset+i];
            float z0=Depth(p);
            if (z0<3 || z0>700) continue;
            float f=Mathf.Clamp01((age-i*step)/life);
            float seed=i*2.39f+strand*4.86f;
            float size=Mathf.Clamp(z0*.016f+.015f,.09f,3.5f);
            float puff=size*(.43f+f*1.75f)*(.92f+.29f*Mathf.Sin(seed));
            float a=strength*Mathf.Clamp01(f*7)*(1-f*f)*.59f;
            if (a<.015f) continue;
            p+=(right*Mathf.Sin(seed+f*3)+up*Mathf.Cos(seed*.8f+f))*size*f*1.2f;
            Vector3 e=right*puff;
            var fog=new Color(.98f,.985f,1,a);
            Pair(p-up*puff,e,fog,-1,3,false);
            Pair(p+up*puff,e,fog,1,3,true);
        }
        float z=Depth(tip);
        if (!flying || count==0 || z<2 || z>1100) return;
        float radius=Mathf.Clamp(z*.018f,.21f,5.2f);
        var color=longRange?new Color(1,.18f,.016f,strength):new Color(.01f,.65f,1,strength);
        var tail=path[offset+Mathf.Max(0,count-5)];
        Line(tail,tip,radius*.28f,radius*.82f,color,.08f);
        Glow(tip,radius*1.95f,color);
        Line(tip-view.right*radius*1.45f,tip+view.right*radius*1.45f,radius*.10f,radius*.10f,color,.55f);
    }
}
