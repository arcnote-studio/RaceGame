using System.Collections.Generic;
using UnityEngine;

// カメラ移動後に着弾、ゲートの光、ゴールの花火を一枚の動的なメッシュにまとめる。
[DefaultExecutionOrder(120)]
public sealed class RaceBursts : MonoBehaviour
{
    GameBootstrap game;
    Transform view;
    Camera lens;
    Mesh frame;
    MeshRenderer display;
    MeshRenderer curtain;
    Material curtainLight;
    static readonly int Approach = Shader.PropertyToID("_Approach");
    readonly List<Vector3> points=new(1536);
    readonly List<Vector2> coords=new(1536);
    readonly List<Color32> colors=new(1536);
    readonly List<int> triangles=new(2304);
    static readonly Color Gold=new(1,.42f,.035f), Ice=new(.04f,.72f,1), Mint=new(.065f,1,.46f);
    struct Strike { public HitCue hit; public float end; }
    readonly Strike[] strikes=new Strike[6];
    struct SparkBurst
    {
        public Vector3 point,velocity;
        public float born,angle,scale;
        public bool beam,pellet,local;
    }
    readonly SparkBurst[] sprays=new SparkBurst[32];
    int nextSpray;
    float sprayAngle;
    int next, gates, repairs;
    float pickupEnd=-1;
    bool repair;

    public void Init(GameBootstrap owner,Camera cam)
    {
        game=owner;
        lens=cam;
        view=cam.transform;
        frame=RaceArt.Own(new Mesh { name="Race sparks" });
        frame.MarkDynamic();
        var material=RaceArt.Own(new Material(Resources.Load<Shader>("Spark")));
        display=AeroMesh.Put(transform,frame,material);
        display.enabled=false;
        BuildFinishCurtain(owner.track);
        game.cannon.Confirmed+=OnStrike;
        foreach(var racer in game.racers) racer.gun.Sparked+=OnSpray;
    }

    // チェッカーのある周回面にだけ置く。断面は飛行範囲と同じ形で、衝突判定は持たない。
    void BuildFinishCurtain(Track track)
    {
        track.Frame(0,out var center,out var forward,out _,out var up);
        var half=track.Bounds2D(0);
        float power=track.BoundsPower(0);
        var quad=new MeshBuilder();
        quad.AddQuad(new Vector3(-half.x,-half.y,0),new Vector3(-half.x,half.y,0),
                     new Vector3(half.x,half.y,0),new Vector3(half.x,-half.y,0),Vector3.back);
        curtainLight=RaceArt.Own(new Material(Resources.Load<Shader>("FinishCurtain")));
        curtainLight.SetVector("_Opening",new Vector4(half.x,half.y,power,1f/power));
        curtain=AeroMesh.Put(track.transform,RaceArt.Own(quad.ToMesh("Lap curtain")),curtainLight);
        curtain.transform.SetPositionAndRotation(center,Quaternion.LookRotation(forward,up));
        curtain.enabled=false;
    }

    void LapPassage()
    {
        bool finish=game.phase==GameBootstrap.Phase.Finish;
        bool racing=game.phase==GameBootstrap.Phase.Race;
        // 次に計時する面までの距離を使い、スタート直後の同じ場所では表示しない。
        float remaining=game.lap*game.track.Length-game.ship.Progress;
        bool visible=racing && remaining>0 && remaining<900;
        if (curtain.enabled!=visible) curtain.enabled=visible;
        if (visible)
        {
            float fade=Mathf.SmoothStep(0,1,(900-remaining)/270)*Mathf.SmoothStep(0,1,remaining/24);
            curtainLight.SetVector(Approach,new Vector4(fade,game.lap==game.LapCount?1:0,
                Mathf.SmoothStep(0,1,remaining/150),0));
        }

        // 通過後は幕がカメラの背後になるので、同じ色の光を既存の火花と一緒に描く。
        if (!finish && (!racing || game.lap<2)) return;
        float t=(finish?game.FinishElapsed:game.CurrentLapTime)/.42f;
        if (t>=1) return;
        Color tint=finish?Gold:Ice;
        for(int i=0;i<42;i++)
        {
            float angle=i*2.39996f;
            Vector3 dir=view.right*(1.6f*Mathf.Cos(angle))+view.up*Mathf.Sin(angle);
            float spread=Mathf.Repeat(i*.618f,1);
            float radius=1.4f+t*(3.6f+spread*2);
            var p=view.position+view.forward*5+dir*radius;
            Ray(p-dir*(.24f+spread*.65f),p,.036f+spread*.045f,i%4==0?Color.white:tint,.84f*(1-t));
        }
    }

    void OnStrike(HitCue hit)
    {
        if (!hit.destroyed && game.cannon.weapon.ImpactSpray) return;
        strikes[next]=new Strike { hit=hit,end=Time.time+(hit.destroyed?.45f:.21f) };
        next=(next+1)%strikes.Length;
    }

    void OnSpray(Racer source,Vector3 point,Vector3 velocity,bool local)
    {
        // 遠くのCPU同士の撃ち合いは省略。演出のためにゲームの乱数列を進めない。
        float z=Vector3.Dot(point-view.position,view.forward);
        if (z<2 || z>(source.isPlayer ? 920 : 330)) return;
        var w=source.gun.weapon;
        // 着弾は照準の外まで。自機の被弾では後方へ流れる大きめの火花を追加する。
        float scale=source.isPlayer ? Mathf.Min(z*.026f,Mathf.Min(.3f+z*.017f,10.6f))
                                    : Mathf.Min(z*.021f,.22f+z*.012f);
        if (local) scale*=1.46f;
        else scale*=source.isPlayer ? 1.10f : .64f;
        if (w==WeaponSpec.Surge) scale*=1.23f;
        sprayAngle=Mathf.Repeat(sprayAngle+1.831f,Mathf.PI*2);
        sprays[nextSpray]=new SparkBurst {
            point=point,velocity=velocity,born=Time.time,angle=sprayAngle,scale=scale,
            beam=w==WeaponSpec.Beam,pellet=w==WeaponSpec.Spread,local=local
        };
        nextSpray=(nextSpray+1)%sprays.Length;
    }

    // 速度方向に細くなる残光と白い芯。通過後は頂点数ごとゼロに戻す。
    void Ray(Vector3 a,Vector3 b,float width,Color color,float energy,float tail=.05f,bool paper=false)
    {
        if (energy<=0) return;
        var edge=Vector3.Cross(view.forward,b-a).normalized*width;
        int start=points.Count;
        points.Add(a-edge); points.Add(a+edge); points.Add(b+edge); points.Add(b-edge);
        Vector2 left=paper?Vector2.up:Vector2.left, right=paper?Vector2.up:Vector2.right;
        coords.Add(left); coords.Add(right);
        coords.Add(right); coords.Add(left);
        color.a=energy*tail;
        colors.Add(color); colors.Add(color);
        color.a=energy;
        colors.Add(color); colors.Add(color);
        triangles.Add(start); triangles.Add(start+1); triangles.Add(start+2);
        triangles.Add(start); triangles.Add(start+2); triangles.Add(start+3);
    }

    // 照射中は白熱した芯から細い火花を噴き、実弾は着弾ごとに金属片を散らす。
    void Scatter(SparkBurst s)
    {
        float age=Time.time-s.born;
        float t=age/(s.beam ? .16f : .26f);
        if (s.scale<=0 || t>=1) return;
        var center=s.point+s.velocity*(age*(1-.46f*age))-Vector3.up*(11*age*age);
        float z=Vector3.Dot(center-view.position,view.forward);
        if (z<2) return;
        float unit=Mathf.Min(s.scale,z*(s.local ? .034f : .026f));
        var right=view.right;
        var up=view.up;
        float flash=1-age/(s.beam ? .064f : .047f);
        if (flash>0)
        {
            var glow=s.beam ? Mint : Gold;
            float r=unit*(1.25f+flash);
            Ray(center-right*r,center+right*r,unit*.42f,glow,flash,.78f);
            Ray(center-up*r*.52f,center+up*r*.52f,unit*.32f,Color.white,flash,.76f);
        }
        float fade=1-t*t;
        var ember=Color.Lerp(new Color(1,.68f,.09f),new Color(1,.11f,.008f),t);
        int count=s.pellet ? 4 : s.beam ? 6 : 9;
        for(int i=0;i<count;i++)
        {
            float seed=Mathf.Repeat(s.angle*.31f+i*.75488f,1);
            float a=s.angle+i*2.39996f+.42f*seed;
            var dir=right*Mathf.Cos(a)+up*Mathf.Sin(a);
            float travel=(s.beam ? 7.6f : 9)*(.48f+seed*.62f);
            if (!s.local) travel+=1.2f+seed*1.6f;
            var tip=center+(dir*(.6f+travel*t*(2-t))-up*(t*t*2.2f))*unit;
            var tail=(dir*(1.44f+seed*(s.local ? 2.2f : 3.1f))*(1-.65f*t)-up*(.58f*t))*unit;
            var hot=s.beam && i%3==0 ? Ice : ember;
            Ray(tip-tail,tip,unit*(.26f+.15f*seed),hot,fade,.12f);
            if (s.beam || i%3!=0) continue;
            // 破片が回転するたび、暗い裏面と熱を帯びた断面を見せる。
            float spin=a+t*(6+8*seed);
            var axis=(right*Mathf.Cos(spin)+up*Mathf.Sin(spin))*unit*(.52f+.36f*seed);
            var chip=center+(dir*travel*(t*.65f+(s.local ? .12f : .22f))-up*(3.1f*t*t))*unit;
            float glint=Mathf.Abs(Mathf.Sin(spin*1.4f));
            var metal=Color.Lerp(new Color(.055f,.073f,.115f),new Color(.61f,.79f,.92f),glint*glint);
            Ray(chip-axis,chip+axis,unit*(.2f+.24f*glint),metal,fade,1,true);
            Ray(chip,chip+axis,unit*.12f,hot,fade*(1-t),.6f);
        }
    }

    void CockpitHit(HoverShip ship)
    {
        float heat=ship.WeaponFlash;
        if (heat<=0) return;
        // 画面中央は描画しない。火花と同じメッシュに、HUDより奥の周辺光を足す。
        int first=points.Count;
        for (int i=0;i<4;i++)
        {
            float x=i==0 || i==3 ? -1 : 1, y=i<2 ? -1 : 1;
            for (int k=0;k<2;k++)
            {
                float u=x*(k==0 ? 1.01f : .64f), v=y*(k==0 ? 1.01f : .64f);
                points.Add(lens.ViewportToWorldPoint(new Vector3(.5f+.5f*u,.5f+.5f*v,1.2f)));
                coords.Add(new Vector2(u,v+3));
                colors.Add(new Color(1,1,1,heat));
            }
            int a=first+2*i,b=first+2*((i+1)%4);
            triangles.Add(a); triangles.Add(a+1); triangles.Add(b);
            triangles.Add(b); triangles.Add(a+1); triangles.Add(b+1);
        }

        // ミサイル、レール砲を含む全武器共通。初弾で装甲から剥がれた火花が後方へ流れる。
        float t=ship.VolleyAge/.27f;
        if (t>=1) return;
        var root=ship.transform.position-ship.MoveDir*1.5f;
        var right=ship.transform.right;
        for(int i=0;i<24;i++)
        {
            float seed=Mathf.Repeat(.618034f*i,1);
            float side=i%2==0 ? -1 : 1;
            float lift=Mathf.Sin(i*5.31f);
            var start=root+right*(side*(.42f+seed*1.24f))+ship.ShipUp*(lift*.26f);
            var velocity=right*(side*(1.3f+2.4f*seed))+ship.ShipUp*(lift*1.48f-.24f)-view.forward*(2+seed);
            var tip=start+velocity*t;
            Ray(tip-velocity*Mathf.Min(.24f,t+.04f),tip,.026f+.045f*seed,
                i%5==0 ? Color.white : new Color(1,.23f,.018f),heat*(1-t*t));
        }
    }

    void Impact(Strike item)
    {
        var hit=item.hit;
        float life=hit.destroyed?.45f:.21f;
        float age=life-(item.end-Time.time);
        float t=Mathf.Clamp01(age/life);
        Vector3 center=hit.point+hit.velocity*age;
        float distance=Vector3.Dot(center-view.position,view.forward);
        if (distance<4) return;
        float size=Mathf.Clamp(distance*.008f,.52f,3.1f)*(hit.destroyed?1.95f:1);
        var weapon=game.cannon.weapon;
        bool blast=weapon==WeaponSpec.Heavy || weapon.Missile;
        Color color=hit.destroyed?Gold:
            weapon==WeaponSpec.Beam?Mint:weapon==WeaponSpec.Rail?new Color(.67f,.18f,1):
            weapon==WeaponSpec.Spread?new Color(.34f,1,.66f):blast?Gold:hit.OnShip?Ice:Mint;
        float alpha=1-t*t;
        int count=hit.destroyed?20:blast?14:weapon==WeaponSpec.Spread?5:9;
        if (weapon==WeaponSpec.Heavy) size*=1.45f;
        else if (weapon.Missile && !hit.destroyed) size*=1.24f;
        for(int i=0;i<count;i++)
        {
            float angle=i*2.39996f;
            Vector3 dir=view.right*Mathf.Cos(angle)+view.up*Mathf.Sin(angle)+view.forward*(.51f*Mathf.Sin(3.2f*i));
            float reach=size*(.70f+.30f*Mathf.Cos(7.7f*i));
            Vector3 tip=center+dir*reach*(1.9f+7*t*(2-t));
            Ray(tip-dir*(reach*(2.6f-1.65f*t)),tip,.34f*size*alpha,color,alpha);
        }
        if (!hit.destroyed && !blast) return;
        if(game.track.CourseId==Track.Dragon && hit.OnShip)
        {
            // A momentary horizontal flash followed by hot fragments that slow
            // and fall behind the target. Reuse the same dynamic spark mesh.
            float flash=Mathf.Clamp01(1-6*t);
            float span=size*(hit.destroyed?11:6);
            for(int side=-1;side<=1;side+=2)
                Ray(center+view.right*(side*span),center,size*(.19f+flash*.54f),Gold,flash*.94f,0);
            if(hit.destroyed)
            {
                var flow=hit.velocity*(age*age*.81f);
                for(int j=0;j<15;j++)
                {
                    float a0=j*2.39996f+item.end;
                    var fan=view.right*Mathf.Cos(a0)+view.up*Mathf.Sin(a0);
                    float u=.43f+.57f*Mathf.Abs(Mathf.Sin(4.1f*j));
                    var fling=fan*(size*(2+13*u*t*(2-t)));
                    var ember=center+fling-flow*u-Vector3.up*(age*age*29);
                    Ray(ember-fling*.19f+flow*.12f,ember,size*.155f,
                        Color.Lerp(Gold,new Color(1,.054f,.006f),t),alpha*.89f);
                }
            }
        }
        float radius=size*(2+5.7f*t);
        var a=center+view.right*radius;
        for (int i=1;i<=36;i++)
        {
            float angle=2*Mathf.PI*i/36;
            var b=center+radius*(view.right*Mathf.Cos(angle)+view.up*Mathf.Sin(angle));
            Ray(a,b,.19f*size,Gold,alpha*.83f,1);
            a=b;
        }
    }

    // 光の筋は周辺から後ろへ抜ける。照準とその周囲は空けておく。
    void GroundBurst(HoverShip ship)
    {
        float t=ship.BreakAge;
        if(t<0 || t>.72f) return;
        var up=ship.BreakNormal;
        var center=ship.BreakPoint+up*.22f;
        if((center-view.position).sqrMagnitude>425*425) return;
        var x=Vector3.Cross(up,Mathf.Abs(up.z)<.9f?Vector3.forward:Vector3.right).normalized;
        var z=Vector3.Cross(x,up);
        Color hot=ship.WetCrash ? Ice : new Color(1,.27f,.045f);
        // 低く走る衝撃波の内側から、金属片よりも速い火花が放射状に飛び出す。
        float pulse=1-t/.38f;
        if(pulse>0)
        {
            float r=1+9*(1-pulse*pulse);
            var prev=center+x*r;
            for(int i=1;i<=32;i++)
            {
                float a=i*(Mathf.PI/16);
                var p=center+(x*Mathf.Cos(a)+z*Mathf.Sin(a))*r;
                Ray(prev,p,.32f*pulse,hot,.87f*pulse,1);
                prev=p;
            }
        }
        for(int i=0;i<44;i++)
        {
            float a=i*2.39996f;
            var v=(x*Mathf.Cos(a)+z*Mathf.Sin(a))*(7+i*13%24)+up*(6+i*7%18);
            var head=center+v*t-up*(23*t*t);
            if(Vector3.Dot(head-center,up)<0) continue;
            var tail=(v-up*(46*t))*Mathf.Min(t,.075f);
            Ray(head-tail,head,.067f+.018f*(i%4),i%3==0?Color.white:hot,1-t/.72f);
        }
    }

    void Thrust(HoverShip ship)
    {
        float amount=ship.ThrustPulse;
        if(amount<=.001f) return;
        float t=ship.LaunchAge;
        Color tint=ship.JetLaunch ? ship.ExhaustColor.linear : ship.GateActive ? Gold : Ice;
        for(int i=0;i<44;i++)
        {
            float a=i*2.39996f;
            float k=Mathf.Repeat(i*.618f+t*(2.1f+.3f*Mathf.Cos(i)),1);
            float x=Mathf.Cos(a),y=Mathf.Sin(a);
            var offset=view.right*(x*1.58f)+view.up*y;
            float radius=2.8f+k*2;
            var p=view.position+view.forward*(8-4*k)+offset*radius;
            float intensity=amount*Mathf.Sin(Mathf.PI*k);
            Ray(p+view.forward*(2+3*k),p,.115f,i%4==0?Color.white:tint,.63f*intensity);
        }
        // 噴射で広がる一瞬の凝結雲。機体後端からカメラへ抜けるときに消える。
        // 手動ブーストとドリフトはノズルで収束するため、外へ抜ける輪を重ねない。
        if(ship.JetLaunch || t>=.32f) return;
        float r=1.48f+t*21;
        Vector3 c=ship.transform.position-ship.MoveDir*(2.6f+10*t);
        Vector3 prev=c+view.right*r;
        for(int j=1;j<=40;j++)
        {
            float a=j*(Mathf.PI*2/40);
            Vector3 next=c+(view.right*Mathf.Cos(a)+view.up*(.71f*Mathf.Sin(a)))*r;
            Ray(prev,next,.22f+t*.9f,tint,.61f*amount*(1-t/.32f),1);
            prev=next;
        }
    }

    int lastFallPass=-1;
    float fallsStart=-1;

    // 通過したフレームで一度だけ鳴らす。高速飛行中も同じ長さの飛沫を残す。
    void Spray(int pass)
    {
        if (pass>=0 && pass!=lastFallPass)
        {
            lastFallPass=pass;
            fallsStart=Time.time;
            game.Sound.PlayWaterfall();
        }
        float age=Time.time-fallsStart;
        if (age>=.68f) return;

        var right=view.right;
        var up=view.up;
        var forward=view.forward;
        var root=game.ship.transform.position;
        float depth=Vector3.Dot(root-view.position,forward);
        // 両翼の外側から水煙と水滴。機体の移動に対して後ろに流れ、上がった粒は弧を描いて落ちる。
        for (int i=0;i<204;i++)
        {
            bool mist=i<42;
            float side=(i&1)==0 ? -1 : 1;
            float size=Mathf.Repeat(.7548777f*i+.35f,1);
            float arc=Mathf.Repeat(.5698403f*i+.15f,1);
            float speed=Mathf.Repeat(.3247179f*i+.74f,1);
            float delay=Mathf.Repeat(.4142136f*i,1)*(mist?.076f:.14f);
            float t=age-delay;
            float life=mist?.16f+.13f*size:.29f+.24f*speed;
            if(t<0 || t>=life) continue;
            float f=t/life;
            float drag=1/(1+1.9f*t);
            var launch=new Vector2(side*(9+speed*21),-6+arc*27);
            var offset=new Vector2(side*(1.14f+.83f*size),.22f*(arc-.5f))+launch*(t*drag);
            offset.y-=11*t*t;
            var center=root+right*offset.x+up*offset.y-forward*(depth*(.07f+.58f*f));
            var dir=(launch*(drag*drag)-Vector2.up*(22*t)).normalized;
            float radius=mist ? .32f+.34f*size+2.1f*t : (.029f+.105f*size*size)*(1-.43f*f);
            float length=mist ? radius*1.54f : radius*(1.26f+(1-f)*(1.4f+speed*2.6f));
            var axis=(right*dir.x+up*dir.y)*length;
            var edge=(up*dir.x-right*dir.y)*radius;
            float fade=Mathf.Clamp01(1.3f*(1-f))*Mathf.Clamp01((t+.01f)*47);
            var color=new Color(.52f+.31f*arc,.85f+.13f*arc,1,fade*(mist?.38f:.92f));
            // 同じメッシュ内で負のUVを水専用に使う。粒ごとのオブジェクトは作らない。
            int start=points.Count;
            points.Add(center-axis-edge); points.Add(center-axis+edge);
            points.Add(center+axis+edge); points.Add(center+axis-edge);
            float v=mist ? -6 : -3;
            coords.Add(new Vector2(-1,v-1)); coords.Add(new Vector2(1,v-1));
            coords.Add(new Vector2(1,v+1)); coords.Add(new Vector2(-1,v+1));
            for (int j=0;j<4;j++) colors.Add(color);
            triangles.Add(start); triangles.Add(start+1); triangles.Add(start+2);
            triangles.Add(start); triangles.Add(start+2); triangles.Add(start+3);
        }
    }

    // ゲートの色を引き継ぐ流れ星。機体と照準がある中央は空ける。
    void Passage(HoverShip ship)
    {
        if (ship.GatePasses!=gates || ship.RepairPasses!=repairs)
        {
            repair=ship.RepairPasses!=repairs;
            gates=ship.GatePasses;
            repairs=ship.RepairPasses;
            pickupEnd=Time.time+.42f;
        }
        float life=(pickupEnd-Time.time)/.42f;
        if (life<=0) return;
        for (int i=0;i<26;i++)
        {
            float angle=i*2.39996f;
            Vector3 dir=view.right*Mathf.Cos(angle)+view.up*Mathf.Sin(angle);
            float d=Mathf.Repeat(i*.618f+1-life,1);
            Vector3 p=view.position+view.forward*(6+14*d)+dir*(6+1.9f*Mathf.Cos(4.2f*i));
            Ray(p+view.forward*(3+4*d),p,.055f*(1+d),repair?Mint:Gold,life);
        }
    }

    // 追走中の機体を中心に左右から順に打ち上げる。視線の奥に置いて機体を隠さない。
    void Salute(float age,int side,int wave)
    {
        if (age<0 || age>=1.22f) return;
        float t=age/1.22f;
        float radius=wave==0?6.1f:4.95f;
        var center=game.ship.transform.position+view.forward*3.4f+view.right*(side*radius)
            +view.up*(wave%2==0?1.8f:.55f);
        Color color=(wave+side+1)%3==0?new Color(.016f,.4f,1):new Color(1,.29f,.016f);
        for(int i=0;i<42;i++)
        {
            float angle=i*2.39996f+wave;
            float depth=2f*(i+.5f)/42-1;
            float xy=Mathf.Sqrt(1-depth*depth);
            float speed=(5.3f+3f*Mathf.Sin(17*i+wave))*(wave==0?1.38f:1);
            var velocity=(view.right*(Mathf.Cos(angle)*xy)+view.up*(Mathf.Sin(angle)*xy)+view.forward*depth)*speed;
            var end=center+velocity*(age*(1.55f-.68f*age))-view.up*(age*age*3.1f);
            var delta=velocity*(1.55f-1.36f*age)-view.up*(6.2f*age);
            float shine=(1-t*t)*(.85f+.15f*Mathf.Sin(32*age+i));
            Ray(end-delta*Mathf.Min(age,.25f),end,.178f*(1-.50f*t),i%6==0?Color.white:color,shine,.2f);
            if(i%3!=0) continue;
            float sparkle=.14f+.08f*Mathf.Sin(i+age*22);
            Ray(end-view.right*sparkle,end+view.right*sparkle,.079f,color,shine,.85f);
            Ray(end-view.up*sparkle,end+view.up*sparkle,.079f,color,shine,.85f);
        }
    }

    // 外側を流れる短い紙吹雪。機体に近づくほど画角の外へ抜ける。
    void Confetti(float elapsed)
    {
        float fade=Mathf.Clamp01((GameBootstrap.FlybyDuration-elapsed)*2);
        for (int i=0;i<60;i++)
        {
            float seed=Mathf.Repeat(.618034f*i,1);
            float age=elapsed-seed*.78f;
            if (age<=0) continue;
            float t=Mathf.Repeat(age*.52f,1);
            float roll=i*3.73f+age*(3+4*seed);
            float x=4.25f+3.9f*Mathf.Repeat(i*.413f,1)+.85f*Mathf.Sin(roll*.52f);
            float y=6.9f+Mathf.Sin(roll*.38f)-6.6f*t-7.3f*t*t;
            var center=view.position+view.forward*(13-8*t)+view.right*(i%2==0?x:-x)+view.up*y;
            var axis=(view.right*Mathf.Cos(roll)+view.up*Mathf.Sin(roll))*(.063f+.089f*seed);
            Color color=i%3==0?new Color(.018f,.64f,1):i%3==1?new Color(1,.61f,.03f):Color.white;
            float width=.039f*(.14f+Mathf.Abs(Mathf.Cos(1.4f*roll)));
            float alpha=fade*Mathf.Clamp01(t*10)*Mathf.Clamp01((1-t)*8);
            Ray(center-axis,center+axis,width,color,alpha,1,true);
        }
    }

    void LateUpdate()
    {
        if (game==null || game.Paused) return;
        LapPassage();
        if (game.phase==GameBootstrap.Phase.Finish)
        {
            for(int i=0;i<5;i++)
            {
                float t=game.FinishElapsed-1.02f*i;
                Salute(t,-1,i);
                Salute(t-.16f,1,i);
            }
            Confetti(game.FinishElapsed);
        }
        else if (game.phase==GameBootstrap.Phase.Race && !game.ship.Recovering)
        {
            foreach (var item in strikes) if (item.end>Time.time) Impact(item);
            Passage(game.ship);
            Thrust(game.ship);
            if (game.track.CourseId==Track.JadeRiftId) Spray(game.track.FallPass(game.ship.Progress));
        }
        if(game.phase==GameBootstrap.Phase.Race)
        {
            foreach(var spray in sprays) Scatter(spray);
            foreach(var racer in game.racers) GroundBurst(racer.ship);
            if (!game.ship.Recovering) CockpitHit(game.ship);
        }
        display.enabled=points.Count>0;
        if (!display.enabled) return;
        frame.Clear();
        frame.SetVertices(points);
        frame.SetColors(colors);
        frame.SetUVs(0,coords);
        frame.SetTriangles(triangles,0);
        points.Clear();
        coords.Clear();
        colors.Clear();
        triangles.Clear();
    }
}
