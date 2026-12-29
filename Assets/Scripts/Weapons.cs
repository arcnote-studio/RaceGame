using System.Collections.Generic;
using UnityEngine;

// 撃つ対象（空中に浮かぶ中立ターゲット）。通常は200点。先頭の周回時に全機共有で復活。
public class AirTarget
{
    public Transform tf;
    public Vector3 basePos;
    public Vector3 up;
    public float phase;
    public float hp, maxHp=TargetField.MaxHp, radius=TargetField.HitRadius, scale=1, sway=4;
    public int points=TargetField.Points, branch;
    public bool gem;
    public bool alive = true;
    public float flash;
    public Vector3 Position => tf.position;
    public Vector3 Velocity;
}

public partial class TargetField : MonoBehaviour
{
    public const float HitRadius = 4.5f;
    public const int Points = 200;
    public const float MaxHp = 1.8f; // 機体選択の威力表示で180
    int activeLap=1;
    public int ActiveLap => activeLap;
    // 先頭の周回で一斉補充。後続も表示中の的をその場で狙える。
    public bool Eligible(Racer racer) => !racer.finished;

    public void BeginLap(int lap)
    {
        if(lap<=activeLap || lap>GameBootstrap.Laps) return;
        activeLap=lap;
        foreach(var t in targets)
        {
            t.hp=t.maxHp;
            t.alive=true;
            t.flash=0;
            t.tf.position=t.basePos;
            t.Velocity=Vector3.zero;
            t.tf.gameObject.SetActive(true);
        }
    }

    public readonly List<AirTarget> targets = new List<AirTarget>();
    public int PlayerDestroyed { get; private set; } // 音の合図（プレイヤーが壊した）
    public int PlayerHits { get; private set; }      // 音の合図（プレイヤーが当てた）
    internal event System.Action MissileBurst;

    internal void Detonate(Vector3 point,Vector3 drift,bool localVictim,bool audible)
    {
        // 自機の至近では、画面を覆う閃光を抑えて翼の外で火球を見せる。
        Explode(point,drift,10,localVictim ? .54f : 1.82f);
        if (audible) MissileBurst?.Invoke();
    }

    // 破片（爆発の見た目）
    const int DebrisCount = 80;
    Transform[] debris;
    Vector3[] debrisVel;
    float[] debrisLife;
    int debrisNext;
    Transform[] flashes;
    Vector3[] flashVel;
    float[] flashLife, flashSize;
    int flashNext;

    public void Init(Track track)
    {
        // 二つのコース取りを選べるよう、開けた場所に高さの違う左右一対を置く。
        float[] stations = track.TargetStations;
        // 宇宙は遠くから片側を選び、緩いカーブに沿って次の組も狙える位置へ。
        Vector2 spread = (track.CourseId==Track.StardockId || track.CourseId==Track.MeteorId) ? new Vector2(.36f,.16f) : new Vector2(.53f,.29f);
        var quad = new MeshBuilder();
        quad.AddQuad(new Vector3(-6,-6,0),new Vector3(-6,6,0),new Vector3(6,6,0),new Vector3(6,-6,0),Vector3.back);
        var mesh = RaceArt.Own(quad.ToMesh("Neutral beacon"));
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*26);
        var mat = RaceArt.Own(new Material(Resources.Load<Shader>("TargetBeacon")));
        mat.mainTexture=RaceArt.Icons;
        for (int i=0;i<stations.Length*2;i++)
        {
            int pair=i/2, side=i%2==0?-1:1;
            float sPos=stations[pair]*track.Length;
            Vector2 bounds=track.Bounds2D(sPos);
            track.Frame(sPos,out _,out _,out _,out var u);
            var t=new AirTarget
            {
                basePos=track.Point(sPos,side*bounds.x*spread.x,side*(pair%2==0?-1:1)*bounds.y*spread.y),
                up=u,phase=i*1.81f,hp=MaxHp
            };
            if(track.MasterCourse) PlaceSpecial(t,track,pair,side,sPos);
            if(track.CourseId==Track.Night) t.branch=track.Branch(sPos,0,0);
            AddTarget(t);
        }
        // 格納庫内の左右一対はそのまま。屋上は前後にずらして、片側から順に狙えるようにする。
        if(track.CourseId==Track.Night)
        {
            foreach(var roof in Track.Hangars)
            {
                if(!roof.open) continue;
                int pairs=roof.end-roof.start>400?2:1;
                for(int row=0;row<pairs;row++)
                for(int side=-1;side<=1;side+=2)
                {
                    float s=Mathf.Lerp(roof.start,roof.end,(row+.63f)/pairs)+side*32;
                    float x=side*(row==0?29:37);
                    float y=Track.Hangar.Cruise+side*(row==0?8:-9);
                    track.Frame(s,out _,out _,out _,out var u);
                    AddTarget(new AirTarget{basePos=track.Point(s,x,y),up=u,phase=targets.Count*1.81f,
                        hp=MaxHp,branch=track.Branch(s,x,y)});
                }
            }
        }
        void AddTarget(AirTarget t)
        {
            var shape=mesh;
            var skin=mat;
            if(t.gem)
            {
                int cut=t.points/200-1;
                shape=cuts[cut]??=Cut(cut);
                skin=GemMaterial(cut);
            }
            else if(t.points>Points)
            {
                if(goldMarker==null)
                {
                    goldMarker=RaceArt.Own(new Material(mat));
                    goldMarker.SetFloat("_Gold",1);
                }
                skin=goldMarker;
            }
            var go = AeroMesh.Put(transform,shape,skin).gameObject;
            go.transform.localScale=Vector3.one*t.scale;
            go.name="Target"+targets.Count;
            go.transform.position=t.basePos;
            t.tf = go.transform;
            targets.Add(t);
        }

        // 爆発の破片と閃光を先に用意しておく（使い回す）
        var cube = new MeshBuilder();
        cube.AddBox(Vector3.zero,Quaternion.identity,new Vector3(.1f,.09f,.71f));
        var cubeMesh = RaceArt.Own(cube.ToMesh("Debris"));
        debris = new Transform[DebrisCount];
        debrisVel = new Vector3[DebrisCount];
        debrisLife = new float[DebrisCount];
        for (int i = 0; i < DebrisCount; i++)
        {
            var go = new GameObject("Debris");
            go.transform.SetParent(transform, false);
            AddMesh(go.transform, cubeMesh, Mats.Get(i % 2 == 0 ? "GlowOrange" : "GlowYellow"));
            go.SetActive(false);
            debris[i] = go.transform;
        }
        flashes = new Transform[6];
        flashVel = new Vector3[6];
        flashLife = new float[6];
        flashSize = new float[6];
        var flashMaterial=RaceArt.Own(new Material(mat));
        flashMaterial.SetFloat("_Flash",1);
        for (int i = 0; i < flashes.Length; i++)
        {
            var go = new GameObject("Flash");
            go.transform.SetParent(transform, false);
            AddMesh(go.transform, mesh, flashMaterial);
            go.SetActive(false);
            flashes[i] = go.transform;
        }
    }

    public static void AddMesh(Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject("Mesh");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void Update()
    {
        if (Time.timeScale == 0) return;
        float dt = Time.deltaTime;
        float time = Time.time;
        foreach (var t in targets)
        {
            if (!t.alive) continue;
            Vector3 prev = t.tf.position;
            t.tf.position = t.basePos + t.up * Mathf.Sin(time * 0.9f + t.phase) * t.sway;
            t.Velocity = (t.tf.position - prev) / Mathf.Max(dt, 0.0001f);
            t.flash = Mathf.Max(0f, t.flash - dt * 6f);
            t.tf.localScale = Vector3.one * (t.scale*(1f+t.flash*(t.gem?.12f:.35f)));
            if(t.gem) t.tf.localRotation=Quaternion.Euler(6*Mathf.Sin(time*1.7f+t.phase),time*56+45*t.phase,0);
        }

        for (int i = 0; i < DebrisCount; i++)
        {
            if (debrisLife[i] <= 0f) continue;
            debrisLife[i] -= dt;
            debrisVel[i] *= Mathf.Exp(-1.5f * dt);
            debris[i].position += debrisVel[i] * dt;
            debris[i].Rotate(400f * dt, 300f * dt, 0f);
            debris[i].localScale = Vector3.one * Mathf.Max(0f, debrisLife[i]) * (shard[i]?.24f:1.6f);
            if (debrisLife[i] <= 0f) debris[i].gameObject.SetActive(false);
        }
        for (int i = 0; i < flashes.Length; i++)
        {
            if (flashLife[i] <= 0f) continue;
            flashLife[i] -= dt;
            float a = 1f - flashLife[i] / 0.3f;
            flashes[i].localScale = Vector3.one * (.25f+Mathf.Sin(a*Mathf.PI)*.60f)*(1f-a)*flashSize[i];
            flashes[i].position += flashVel[i] * dt;
            if (flashLife[i] <= 0f) flashes[i].gameObject.SetActive(false);
        }
    }

    // 得点は破壊した機体だけに入る。ブーストには影響させない。
    public void Damage(AirTarget t, float damage, Racer owner, bool feedback=true)
    {
        if (!t.alive || !Eligible(owner)) return;
        t.hp -= damage;
        bool destroyed = t.hp <= 0.00001f; // 端数の誤差だけを許容し、威力179では壊さない。
        t.flash = 1f;
        if (owner.isPlayer && (feedback || destroyed))
        {
            PlayerHits++;
            owner.gun?.Confirm(new HitCue(t.Position, t.Velocity, null, destroyed));
        }
        if (!destroyed) return;
        t.alive = false;
        t.tf.gameObject.SetActive(false);
        owner.DestroyTarget(t.points);
        if (owner.isPlayer) PlayerDestroyed++;
        Explode(t.Position, owner.ship.Velocity * 0.6f, t.gem?10+t.points/50:14,t.scale,t.gem?t.points/200-1:-1);
    }

    // 爆発の見た目。carry は破片が一瞬で後ろへ消えないよう足す速さ
    public void Explode(Vector3 p, Vector3 carry, int pieces, float size=1,int cut=-1)
    {
        for (int k = 0; k < pieces; k++)
        {
            int i = debrisNext;
            debrisNext = (debrisNext + 1) % DebrisCount;
            if(cut>=0 || shard[i])
            {
                if(!shard[i])
                {
                    var filter=debris[i].GetComponentInChildren<MeshFilter>(true);
                    shardMeshes[i]=filter;
                    shardMaterials[i]=filter.GetComponent<MeshRenderer>();
                    boxMesh=filter.sharedMesh;
                }
                shard[i]=cut>=0;
                shardMeshes[i].sharedMesh=cut>=0?cuts[cut]:boxMesh;
                shardMaterials[i].sharedMaterial=cut>=0?GemMaterial(cut):Mats.Get(i%2==0?"GlowOrange":"GlowYellow");
            }
            debris[i].gameObject.SetActive(true);
            debris[i].position = p;
            debris[i].localScale=Vector3.one;
            debrisVel[i] = carry + Random.onUnitSphere * Random.Range(15f, 45f);
            debrisLife[i] = Random.Range(0.6f, 1.1f);
        }
        int f = flashNext;
        flashNext = (flashNext + 1) % flashes.Length;
        flashes[f].gameObject.SetActive(true);
        flashes[f].position = p;
        flashes[f].localScale=Vector3.one*.28f;
        flashVel[f] = carry;
        flashSize[f] = size;
        flashLife[f] = 0.3f;
    }
}

// 1件の有効な命中を、照準・着弾エフェクト・音で共有する。発射やロックだけでは出さない。
public readonly struct HitCue
{
    public readonly Vector3 point, velocity;
    public readonly string rival;
    public readonly bool destroyed;
    public bool OnShip => rival != null;
    public HitCue(Vector3 point,Vector3 velocity,string rival,bool destroyed)
    {
        this.point=point;
        this.velocity=velocity;
        this.rival=rival;
        this.destroyed=destroyed;
    }
}

// メイン砲。押している間、連射する。機体ごとに1つ。
// 1発ごとにエネルギーを少し使い（射撃専用）、熱がたまりすぎるとオーバーヒートしてしばらく撃てない。
// 弾は中立ターゲットと、ほかの機体に当たる（機体に当たると相手が少し失速する）。
public partial class MainCannon : MonoBehaviour
{
    public const float ShipHitRadius = 3.2f;
    public const float MaxGunEnergy = 100f;
    public float gunRegen = 14f;       // 射撃エネルギーが1秒で回復する量
    public float gunRegenDelay = 0.4f; // 撃ち終わってから回復が始まるまで
    public float assistRange = 750f;
    public float aimError;             // CPU の狙いのぶれ（度）

    public WeaponSpec weapon = WeaponSpec.Rapid;
    public float GunEnergy { get; private set; } = MaxGunEnergy; // 射撃用エネルギー（ブーストとは別）
    public bool Overheated { get; private set; }  // 射撃エネルギー切れ（少し回復するまで撃てない）
    public int ShotsFired { get; private set; }   // 音の合図
    public int OverheatCount { get; private set; } // 音の合図
    public int DryFires { get; private set; }      // エネルギー不足で撃てなかった（音の合図）
    public int ShipHits { get; private set; }      // 機体に当てた回数（音の合図）

    public event System.Action<HitCue> Confirmed;
    // 命中音やマーカーの間引きとは別に、実際の着弾点から火花を出す。
    internal event System.Action<Racer,Vector3,Vector3,bool> Sparked;
    public HitCue Marker { get; private set; }
    public float MarkerUntil { get; private set; }
    public const float DownDuration = 1.45f;
    public float DownUntil { get; private set; }
    public string DownName { get; private set; }
    public int DownCount { get; private set; }
    internal void Confirm(HitCue hit)
    {
        if (!owner.isPlayer || owner.finished) return;
        if (hit.OnShip && hit.destroyed)
        {
            // 同時撃墜や表示中の追撃は同じ通知にまとめる。
            DownCount = Time.time < DownUntil ? DownCount + 1 : 1;
            DownName = hit.rival;
            DownUntil = Time.time + DownDuration;
        }
        // 撃破の直後に別の弾が当たっても、強調を一瞬で消さない。
        if (hit.destroyed || !Marker.destroyed || Time.time >= MarkerUntil)
        {
            Marker = hit;
            MarkerUntil = Time.time + (hit.destroyed ? .34f : .21f);
        }
        Confirmed?.Invoke(hit);
    }

    // 照準補正で狙っている相手（中立ターゲットか、ほかの機体）
    public bool HasLock { get; private set; }
    public Vector3 LockPos { get; private set; }
    public Vector3 LockVel { get; private set; }
    public HoverShip LockShip => lockedRacer?.ship;
    public int LockPoints => lockedBeacon?.points??0;
    internal bool AimingAtTarget => !owner.isPlayer && lockedBeacon is {alive:true};
    internal AirTarget ApproachTarget { get; private set; }
    public float LockAge => Time.time - lockStart;
    public event System.Action MissileLocked;

    Racer lockedRacer, pingedRacer;
    AirTarget lockedBeacon, pingedBeacon;
    float lockStart, nextPing, lastContact;
    float delay;
    int bulletIndex;

    Racer owner;
    HoverShip ship;
    TargetField field;
    List<Racer> racers;
    const float RestartEnergy = 30f;
    float cooldown, gunWait;
    bool side, bufferedShot;
    public float ShotFlash { get; private set; }
    float GunRegenRate => gunRegen * (1f + .10f * ship.RechargeAssist);
    public float RecoverySeconds => !Overheated ? 0f :
        Mathf.Max(0f, gunWait) + Mathf.Max(0f, RestartEnergy - GunEnergy) / Mathf.Max(.01f, GunRegenRate);

    const int MeshPool = 36;
    // SURGE は600 m先でブースト中の相手にも追いつける飛行時間を確保する。
    float ShotLifetime => weapon==WeaponSpec.Surge ? 1.9f : 1.4f;
    int Pool => bLife.Length;
    Transform[] bullets;
    Vector3[] bPos, bVel;
    float[] bLife;
    Material bulletMat;
    Mesh bulletMesh;

    public void Init(Racer o, TargetField f, List<Racer> all)
    {
        owner = o;
        ship = o.ship;
        ship.Relaunched += RefillGun;
        field = f;
        racers = all;
        bullets = new Transform[MeshPool];
        for (int i = 0; i < bullets.Length; i++)
        {
            var go = new GameObject("Bullet");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            bullets[i] = go.transform;
        }
        ApplyWeapon(weapon);
    }

    void RefillGun()
    {
        GunEnergy = MaxGunEnergy;
        Overheated = false;
        gunWait = cooldown = 0;
    }

    public void ApplyWeapon(WeaponSpec w)
    {
        assistRange = w.assistRange;
        if(weapon==w && bulletMesh!=null) return;
        if (bulletMesh!=null) Destroy(bulletMesh);
        weapon = w;
        // 拡散弾は最大5射が同時に飛ぶ。描画はShotTrailsなので判定用の枠だけ増やす。
        int slots=w==WeaponSpec.Spread ? Mathf.CeilToInt(ShotLifetime/w.interval)*w.Pellets : MeshPool;
        if(bLife==null || Pool!=slots)
        {
            bPos=new Vector3[slots];
            bVel=new Vector3[slots];
            bLife=new float[slots];
            bulletIndex=0;
        }
        var mb = new MeshBuilder();
        float s = w.bulletSize;
        mb.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0.19f * s, 0.19f * s, 3.6f));
        bulletMesh = RaceArt.Own(mb.ToMesh("Bullet"));
        bulletMat = Mats.Get(w.material);
        foreach (var b in bullets)
        {
            b.GetComponent<MeshFilter>().sharedMesh = bulletMesh;
            b.GetComponent<MeshRenderer>().sharedMaterial = bulletMat;
        }
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) bufferedShot = false;
    }

    void ClearShots()
    {
        bufferedShot=HasLock=false;
        lockedRacer=pingedRacer=null;
        lockedBeacon=pingedBeacon=ApproachTarget=null;
        delay=lightLeft=0;
        BeamActive=false;
        foreach (var wave in waves) wave.active=false;
        for (int i=0;i<Pool;i++)
        {
            if (bLife[i]<=0) continue;
            bLife[i]=0;
            if(i<bullets.Length) bullets[i].gameObject.SetActive(false);
        }
    }

    // 操縦入力の後で、全機が同じ処理を通る。時間停止中は発射予約も演出も進めない。
    void LateUpdate()
    {
        if (Time.timeScale==0 || ship==null) return;
        Tick(Time.deltaTime);
    }

    void Tick(float dt)
    {
        ShotFlash=Mathf.MoveTowards(ShotFlash,0,dt*9);
        gunWait-=dt;
        if (gunWait<=0) GunEnergy=Mathf.Min(MaxGunEnergy,GunEnergy+GunRegenRate*dt);
        if (Overheated && GunEnergy>=RestartEnergy) Overheated=false;
        if (ship.Recovering || owner.finished)
        {
            ClearShots();
            return;
        }
        if (ship.controlEnabled) FindLock();
        else bufferedShot=false;
        if (weapon==WeaponSpec.Beam)
        {
            UpdateBeam(dt);
            return;
        }
        lightLeft=Mathf.Max(0,lightLeft-dt);
        AdvanceWaves(dt);
        if (delay>0)
        {
            delay-=dt;
            if (delay<=0 && ship.controlEnabled) Fire();
        }
        bool firing=cooldown>0;
        cooldown-=dt;
        if (ship.controlEnabled)
        {
            if (ship.usePlayerInput && ShipInput.FirePressed)
            {
                if (!Overheated || RecoverySeconds<=.15f) bufferedShot=true;
                else DryFires++;
            }
            if (!Overheated && cooldown<=0 && (bufferedShot || ship.input.fire))
            {
                // 機関銃の長押しは50msの周期を維持。重いフレームでも取り戻すのは1発まで。
                bool rapidHold=weapon==WeaponSpec.Rapid && ship.input.fire && !bufferedShot;
                bufferedShot=false;
                float carryLimit=weapon.interval*(rapidHold?1.5f:.5f);
                cooldown=firing?Mathf.Max(cooldown,-carryLimit):0;
                do
                {
                    cooldown+=weapon.interval;
                    if (GunEnergy<weapon.energy) { DryFires++; break; }
                    GunEnergy-=weapon.energy;
                    gunWait=gunRegenDelay;
                    if (weapon==WeaponSpec.Heavy) delay=WeaponSpec.Delay;
                    else Fire();
                    if (GunEnergy<weapon.energy) { Overheated=true; OverheatCount++; }
                }
                while (!Overheated && cooldown<=0);
            }
        }
        AdvanceShots(dt);
    }

    void FindLock()
    {
        Vector3 origin=ship.transform.position, dir=ship.MoveDir;
        float minDot=Mathf.Cos(weapon.assistCone*Mathf.Deg2Rad);
        var oldRacer=lockedRacer;
        var oldBeacon=lockedBeacon;
        var oldTarget=ApproachTarget;
        ApproachTarget=null;
        bool cpu=!owner.isPlayer && owner.ai!=null;
        float lookDot=cpu && !weapon.Missile ? owner.ai.TargetLookDot : float.PositiveInfinity;
        float bestApproach=float.MaxValue;
        float best=float.MaxValue;
        lockedRacer=null;
        lockedBeacon=null;
        void Consider(Vector3 pos,Vector3 vel,Racer other,AirTarget beacon)
        {
            Vector3 d=pos-origin;
            float dist=d.magnitude;
            if (dist>assistRange || dist<8) return;
            float dot=Vector3.Dot(d/dist,dir);
            // CPUは価値の高い的、削りかけの的を優先。探索と発射時のロック判定は分ける。
            float priority=0;
            if (cpu && beacon!=null && (dot>=minDot || dot>lookDot))
            {
                float bonus=(beacon.gem?10:7)+8*(beacon.points/TargetField.Points-1)+16*(1-beacon.hp/beacon.maxHp);
                priority=bonus+(beacon==oldBeacon?7:0);
                if (dot>lookDot && dist>75 && dist<540)
                {
                    float cost=(1-dot)*800+dist*.06f-bonus-(beacon==oldTarget?15:0);
                    if (cost<bestApproach) { bestApproach=cost; ApproachTarget=beacon; }
                }
            }
            if (dot<minDot) return;
            float score=(1-dot)*2000+dist*.05f-priority;
            // 隣り合う相手機間で枠や音が瞬時に往復しないよう、今の相手を少し優先する。
            if (weapon.Missile && other==oldRacer && beacon==oldBeacon) score-=6;
            if (score>=best) return;
            best=score;
            LockPos=pos; LockVel=vel;
            lockedRacer=other;
            lockedBeacon=beacon;
        }
        if (field.Eligible(owner))
            foreach (var t in field.targets)
                if (t.alive && CanReachTarget(t)) Consider(t.Position,t.Velocity,null,t);
        foreach (var r in racers)
        {
            if (r==owner || r.finished || r.ship==null || Track.Divided(ship.Branch,r.ship.Branch) || r.ship.Recovering || r.ship.RocketActive) continue;
            Consider(r.ship.transform.position,r.ship.Velocity,r,null);
        }
        HasLock=lockedRacer!=null || lockedBeacon!=null;
        if (oldRacer!=lockedRacer || oldBeacon!=lockedBeacon) lockStart=Time.time;
        if (!owner.isPlayer || !weapon.Missile) return;
        // 敵機のLOCKと的のMARKは同じ音。追跡中と一瞬の見失いでは鳴らし直さない。
        if (!HasLock)
        {
            if (Time.time-lastContact>.12f)
            {
                pingedRacer=null;
                pingedBeacon=null;
            }
            return;
        }
        lastContact=Time.time;
        if ((pingedRacer==lockedRacer && pingedBeacon==lockedBeacon) || Time.time<nextPing) return;
        pingedRacer=lockedRacer;
        pingedBeacon=lockedBeacon;
        nextPing=Time.time+.32f;
        MissileLocked?.Invoke();
    }

    Vector3 Muzzle => ship.transform.position+ship.transform.forward*2.5f+
        ship.transform.right*(side?.6f:-.6f)-ship.transform.up*.2f;

    // 弾は発射時の自機速度を引き継ぐ。相対速度の横成分を相殺した残りが接近に使える。
    // 発射後は誘導しないため、相手が旋回すれば回避できる。
    Vector3 SurgeDirection(Vector3 muzzle)
    {
        Vector3 delta=LockPos-muzzle;
        Vector3 line=delta.normalized;
        Vector3 relative=LockVel-ship.Velocity;
        Vector3 lateral=relative-line*Vector3.Dot(relative,line);
        float forwardSq=weapon.bulletSpeed*weapon.bulletSpeed-lateral.sqrMagnitude;
        if (forwardSq<=0) return line;
        return (line*Mathf.Sqrt(forwardSq)+lateral)/weapon.bulletSpeed;
    }

    void Fire()
    {
        ShotsFired++;
        ShotFlash=1;
        side=!side;
        Vector3 muzzle=Muzzle;
        if (weapon.Missile)
        {
            LaunchWave(muzzle);
            return;
        }
        bool instant=weapon==WeaponSpec.Rail;
        var dir=ship.MoveDir;
        if (HasLock && weapon==WeaponSpec.Surge) dir=SurgeDirection(muzzle);
        else if (HasLock)
        {
            float lead=instant?0:Vector3.Distance(LockPos,muzzle)/weapon.bulletSpeed;
            dir=(LockPos+(LockVel-ship.Velocity)*lead-muzzle).normalized;
        }
        var t=ship.transform;
        float spread=aimError;
        if (AimingAtTarget) spread*=weapon==WeaponSpec.Rapid || weapon==WeaponSpec.Spread ? .32f : .72f;
        if (spread>0)
            dir=Quaternion.AngleAxis(Random.Range(-spread,spread),t.up)*Quaternion.AngleAxis(Random.Range(-spread,spread),t.right)*dir;
        if (instant)
        {
            lightLeft=RailFlash;
            lightEnd=muzzle+dir*assistRange;
            // 貫通弾もロールで弾かれた位置まで。手前の的や機体には通常どおり当たる。
            foreach (var r in racers)
            {
                if (r==owner || r.finished || r.ship==null || !r.ship.RollGuard || Track.Divided(ship.Branch,r.ship.Branch)) continue;
                float k=Touch(muzzle,lightEnd,r.ship.transform.position,ShipHitRadius);
                if (k<=1) lightEnd=Vector3.Lerp(muzzle,lightEnd,k);
            }
            FirstTouch(muzzle,lightEnd,0,true);
            return;
        }
        bool shotgun=weapon==WeaponSpec.Spread;
        var aim=shotgun ? Quaternion.LookRotation(dir,ship.ShipUp) : Quaternion.identity;
        for (int j=0;j<weapon.Pellets;j++)
        {
            int i=bulletIndex++%Pool;
            Vector3 direction=shotgun ? aim*PelletDirection(j) : dir;
            bPos[i]=muzzle;
            bVel[i]=ship.Velocity+direction*weapon.bulletSpeed;
            bLife[i]=ShotLifetime;
            if (shotgun || weapon==WeaponSpec.Heavy) continue;
            bullets[i].gameObject.SetActive(true);
            bullets[i].position=muzzle;
        }
    }

    static Vector3 PelletDirection(int index)
    {
        // 真ん中の1発は照準どおり。通常の的を狙えるように左右の2発も中心に寄せる。
        if(index==0) return Vector3.forward;
        if(index<=2)
        {
            float x=(index==1 ? -1 : 1)*Random.Range(.025f,.038f);
            return new Vector3(x,Random.Range(-.014f,.014f),1).normalized;
        }
        // 残りは横長の楕円を6分割。各区画で角度と広がりをばらし、片寄りを抑える。
        float angle=(index-3+Random.Range(-.20f,.20f))*Mathf.PI/3;
        float radius=Random.Range(.84f,1.16f);
        return new Vector3(.122f*radius*Mathf.Cos(angle),.074f*radius*Mathf.Sin(angle),1).normalized;
    }

    // 共通のゲーム内接触判定。先に触れたものが優先。貫通時は各相手を一度ずつ扱う。
    static float Touch(Vector3 a,Vector3 b,Vector3 center,float radius,float beamRadius=0)
    {
        Vector3 d=b-a;
        float k=Mathf.Clamp01(Vector3.Dot(center-a,d)/Mathf.Max(.0001f,d.sqrMagnitude));
        var offset=a+k*d-center;
        if (beamRadius>0)
        {
            // 照射範囲は円柱。両端は円盤までの距離で判定して射程を延ばさない。
            if (k==0 || k==1)
                offset-=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(offset,d),beamRadius);
            else radius+=beamRadius;
        }
        return offset.sqrMagnitude<=radius*radius ? k : 2f;
    }

    readonly struct Contact
    {
        public readonly Racer pilot;
        public readonly AirTarget target;
        public bool Found => pilot!=null || target!=null;
        public Vector3 Point => pilot!=null ? pilot.ship.transform.position : target.Position;
        public float Radius => pilot!=null ? ShipHitRadius : target.radius;
        public Vector3 Velocity => pilot!=null ? pilot.ship.Velocity : target.Velocity;
        public Contact(Racer pilot,AirTarget target) { this.pilot=pilot; this.target=target; }

        // 判定球の手前側で光らせる。かすったときも火花を中心へ吸い寄せない。
        public Vector3 Surface(Vector3 start,Vector3 direction)
        {
            Vector3 delta=Point-start;
            float radius=Radius;
            float along=Vector3.Dot(delta,direction);
            float inside=radius*radius-(delta-direction*along).sqrMagnitude;
            return start+direction*Mathf.Max(0,along-Mathf.Sqrt(Mathf.Max(0,inside)));
        }
    }

    Contact FirstTouch(Vector3 a,Vector3 b,float dt,bool through=false,float life=0,float beamRadius=0)
    {
        Contact nearest=default;
        float best=2;
        HoverShip threatened=null;
        float horizon=Mathf.Min(life,HoverShip.AlertWindow), soonest=2;
        if (field.Eligible(owner))
        {
            foreach(var t in field.targets)
            {
                if (!t.alive || !CanReachTarget(t)) continue;
                float k=Touch(a+t.Velocity*dt,b,t.Position,t.radius,beamRadius);
                if (k>=2) continue;
                var hit=new Contact(null,t);
                if (through) Apply(hit,weapon.damage,b-a);
                else if (k<best) { nearest=hit; best=k; }
            }
        }
        foreach (var r in racers)
        {
            if (r==owner || r.finished || r.ship==null || Track.Divided(ship.Branch,r.ship.Branch) || r.ship.Recovering) continue;
            var center=r.ship.transform.position;
            var start=a+r.ship.Velocity*dt;
            float k=Touch(start,b,center,ShipHitRadius,beamRadius);
            if (k>=2)
            {
                // 直進する弾がこのまま進んで機体の近くを通る時だけ。通過済みや即着弾は除く。
                if (horizon>0 && dt>0 && !r.ship.RocketActive && Vector3.Dot(center-b,b-start)>0)
                {
                    float near=Touch(b,b+(b-start)*(horizon/dt),center,ShipHitRadius+1.5f);
                    if (near<soonest) { soonest=near; threatened=r.ship; }
                }
                continue;
            }
            var hit=new Contact(r,null);
            if (through) Apply(hit,weapon.damage,b-a);
            else if (k<best) { nearest=hit; best=k; }
        }
        if (!nearest.Found && threatened!=null) threatened.AlertIncoming(soonest*horizon);
        return nearest;
    }

    bool CanReachTarget(AirTarget target)
    {
        if(target.branch==0) return true;
        // 分岐前の長距離ロックでも、低空のまま屋上の的を取ることはできない。
        if(ship.track.CourseId==Track.Night)
            return (target.branch>0)==(ship.Y>=Track.Hangar.Divide);
        return !Track.Divided(ship.Branch,target.branch);
    }

    bool Apply(Contact hit,float power,Vector3 approach,bool feedback=true)
    {
        if (hit.target!=null)
        {
            if (!hit.target.alive || !CanReachTarget(hit.target) || !field.Eligible(owner)) return false;
            field.Damage(hit.target,power,owner,feedback);
            return true;
        }
        if (hit.pilot==null || hit.pilot==owner || hit.pilot.finished || owner.finished) return false;
        var other=hit.pilot.ship;
        if (Track.Divided(ship.Branch,other.Branch)) return false;
        bool continuous=weapon==WeaponSpec.Beam;
        if (other.BlockWeapon(approach,weapon)) return false;
        if (!other.TakeHit(power,continuous || weapon==WeaponSpec.Rapid,feedback,weapon)) return false;
        if (!feedback && !other.Recovering) return true;
        ShipHits++;
        if (owner.isPlayer)
            Confirm(new HitCue(other.transform.position,other.Velocity,other.spec.name,other.Recovering));
        // TakeHit は既に墜落中の相手やバリアに対して false。最後の一撃だけを数える。
        if (other.Recovering) owner.KnockOutRival();
        else if (!weapon.Missile && !weapon.ImpactSpray) field.Explode(other.transform.position,other.Velocity*.9f,3);
        return true;
    }

    void Splash(Contact direct,Vector3 point)
    {
        const float reach=16;
        field.Explode(point,ship.Velocity*.48f,22,2.2f);
        foreach (var r in racers)
        {
            if (r==owner || r==direct.pilot || r.ship==null || r.ship.Recovering || r.finished) continue;
            if ((point-r.ship.transform.position).sqrMagnitude<reach*reach)
                Apply(new Contact(r,null),weapon.damage*.45f,r.ship.transform.position-point);
        }
        if (field.Eligible(owner)) foreach (var t in field.targets)
            if (t!=direct.target && t.alive && (point-t.Position).sqrMagnitude<reach*reach)
                Apply(new Contact(null,t),weapon.damage*.45f,t.Position-point);
    }

    void AdvanceShots(float dt)
    {
        float power=weapon.damage/weapon.Pellets;
        for (int i=0;i<Pool;i++)
        {
            if (bLife[i]<=0) continue;
            Vector3 a=bPos[i];
            bPos[i]+=bVel[i]*dt;
            bLife[i]-=dt;
            var hit=FirstTouch(a,bPos[i],dt,life:bLife[i]);
            if (hit.Found)
            {
                var point=hit.Point;
                var velocity=hit.Velocity;
                if (Apply(hit,power,bVel[i]))
                {
                    if (weapon==WeaponSpec.Heavy) Splash(hit,point);
                    else if (weapon.ImpactSpray)
                    {
                        var p=hit.Surface(a+velocity*dt,(bVel[i]-velocity).normalized);
                        Sparked?.Invoke(owner,p,velocity,hit.pilot?.isPlayer==true);
                    }
                }
                bLife[i]=0;
            }
            if (weapon==WeaponSpec.Heavy || weapon==WeaponSpec.Spread) continue;
            if (bLife[i]<=0) { bullets[i].gameObject.SetActive(false); continue; }
            if (owner.isPlayer)
            {
                float age=ShotLifetime-bLife[i];
                float width=Mathf.Lerp(1.4f,5.5f,Mathf.Clamp01(age*3));
                bullets[i].localScale=new Vector3(width,width,Mathf.Min(5,1+age*60));
            }
            bullets[i].position=bPos[i];
            bullets[i].rotation=Quaternion.LookRotation(bVel[i]-ship.Velocity);
        }
    }
}
