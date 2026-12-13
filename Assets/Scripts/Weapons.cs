using System.Collections.Generic;
using UnityEngine;

// 撃つ対象（空中に浮かぶ中立ターゲット）。壊すと50点。先頭の周回時に全機共有で復活。
public class AirTarget
{
    public Transform tf;
    public Vector3 basePos;
    public Vector3 up;
    public float phase;
    public float hp;
    public bool alive = true;
    public float flash;
    public Vector3 Position => tf.position;
    public Vector3 Velocity;
}

public class TargetField : MonoBehaviour
{
    public const float HitRadius = 4.5f;
    public const int Count = 10;          // 1周に置く数
    public const int Points = 50;         // 1つ壊したときの点（1周分全部で、CP1回の1位と4～5位の差くらい）
    public const float MaxHp = 3f;
    int activeLap=1;
    public bool Eligible(Racer racer) => !racer.finished && 1+racer.cp/GameBootstrap.CpPerLap==activeLap;

    public void BeginLap(int lap)
    {
        if(lap<=activeLap || lap>GameBootstrap.Laps) return;
        activeLap=lap;
        foreach(var t in targets)
        {
            t.hp=MaxHp;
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
        float[] stations = track.Route.stations;
        var quad = new MeshBuilder();
        quad.AddQuad(new Vector3(-6,-6,0),new Vector3(-6,6,0),new Vector3(6,6,0),new Vector3(6,-6,0),Vector3.back);
        var mesh = RaceArt.Own(quad.ToMesh("Neutral beacon"));
        mesh.bounds=new Bounds(Vector3.zero,Vector3.one*26);
        var mat = RaceArt.Own(new Material(Resources.Load<Shader>("TargetBeacon")));
        mat.mainTexture=RaceArt.Icons;
        for (int i=0;i<Count;i++)
        {
            int pair=i/2, side=i%2==0?-1:1;
            float sPos=stations[pair]*track.Length;
            Vector2 bounds=track.Bounds2D(sPos);
            track.Frame(sPos,out _,out _,out _,out var u);
            var t=new AirTarget
            {
                basePos=track.Point(sPos,side*bounds.x*.53f,side*(pair%2==0?-1:1)*bounds.y*.29f),
                up=u,phase=i*1.81f,hp=MaxHp
            };
            var go = AeroMesh.Put(transform,mesh,mat).gameObject;
            go.name="Target"+i;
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
            t.tf.position = t.basePos + t.up * Mathf.Sin(time * 0.9f + t.phase) * 4f;
            t.Velocity = (t.tf.position - prev) / Mathf.Max(dt, 0.0001f);
            t.flash = Mathf.Max(0f, t.flash - dt * 6f);
            t.tf.localScale = Vector3.one * (1f + t.flash * 0.35f);
        }

        for (int i = 0; i < DebrisCount; i++)
        {
            if (debrisLife[i] <= 0f) continue;
            debrisLife[i] -= dt;
            debrisVel[i] *= Mathf.Exp(-1.5f * dt);
            debris[i].position += debrisVel[i] * dt;
            debris[i].Rotate(400f * dt, 300f * dt, 0f);
            debris[i].localScale = Vector3.one * Mathf.Max(0f, debrisLife[i]) * 1.6f;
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

    // 弾の通り道（a→b）がターゲットに当たったか
    public AirTarget HitTest(Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float len2 = Mathf.Max(ab.sqrMagnitude, 0.0001f);
        foreach (var t in targets)
        {
            if (!t.alive) continue;
            Vector3 c = t.Position;
            float k = Mathf.Clamp01(Vector3.Dot(c - a, ab) / len2);
            if ((a + ab * k - c).sqrMagnitude < HitRadius * HitRadius) return t;
        }
        return null;
    }

    // 得点は破壊した機体だけに入る。ブーストには影響させない。
    public void Damage(AirTarget t, float damage, Racer owner)
    {
        if (!t.alive || !Eligible(owner)) return;
        t.hp -= damage;
        t.flash = 1f;
        if (owner.isPlayer)
        {
            PlayerHits++;
            owner.gun?.Confirm(new HitCue(t.Position, t.Velocity, null, t.hp<=.01f));
        }
        if (t.hp > 0.01f) return;
        t.alive = false;
        t.tf.gameObject.SetActive(false);
        owner.AddTargetPoints(Points);
        if (owner.isPlayer) PlayerDestroyed++;
        Explode(t.Position, owner.ship.Velocity * 0.6f, 14);
    }

    // 爆発の見た目。carry は破片が一瞬で後ろへ消えないよう足す速さ
    public void Explode(Vector3 p, Vector3 carry, int pieces, float size=1)
    {
        for (int k = 0; k < pieces; k++)
        {
            int i = debrisNext;
            debrisNext = (debrisNext + 1) % DebrisCount;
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
public class MainCannon : MonoBehaviour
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
    public HitCue Marker { get; private set; }
    public float MarkerUntil { get; private set; }
    public float DownUntil { get; private set; }
    public string DownName { get; private set; }
    internal void Confirm(HitCue hit)
    {
        if (!owner.isPlayer || owner.finished) return;
        if (hit.OnShip && hit.destroyed)
        {
            DownName = hit.rival;
            DownUntil = Time.time + 1.05f;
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
    public HoverShip LockShip { get; private set; }

    public float shotEnergy => weapon.energy;

    Racer owner;
    HoverShip ship;
    TargetField field;
    List<Racer> racers;
    const float RestartEnergy = 30f;
    float cooldown, gunWait;
    bool side, bufferedShot;
    public float ShotFlash { get; private set; }
    public float RecoverySeconds => !Overheated ? 0f :
        Mathf.Max(0f, gunWait) + Mathf.Max(0f, RestartEnergy - GunEnergy) / Mathf.Max(.01f, gunRegen);

    const int Pool = 36;
    Transform[] bullets;
    Vector3[] bPos, bVel;
    float[] bLife;
    Material bulletMat;
    Mesh bulletMesh;

    public void Init(Racer o, TargetField f, List<Racer> all)
    {
        owner = o;
        ship = o.ship;
        field = f;
        racers = all;
        bullets = new Transform[Pool];
        bPos = new Vector3[Pool];
        bVel = new Vector3[Pool];
        bLife = new float[Pool];
        for (int i = 0; i < Pool; i++)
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

    public void ApplyWeapon(WeaponSpec w)
    {
        assistRange = w.assistRange;
        if(weapon==w && bulletMesh!=null) return;
        if (bulletMesh!=null) Destroy(bulletMesh);
        weapon = w;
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

    // 操縦・入力の取り込みが全機で終わってから、今フレームの発射を判定する。
    void LateUpdate()
    {
        if (Time.timeScale == 0) return;
        if (ship == null) return;
        float dt = Time.deltaTime;
        ShotFlash = Mathf.MoveTowards(ShotFlash, 0f, dt * 9f);

        gunWait -= dt;
        if (gunWait <= 0f) GunEnergy = Mathf.Min(MaxGunEnergy, GunEnergy + gunRegen * dt);
        if (Overheated && GunEnergy >= RestartEnergy) Overheated = false;

        if (ship.Recovering)
        {
            bufferedShot = HasLock = false;
            LockShip = null;
            for (int i=0; i<Pool; i++)
            {
                if (bLife[i]<=0) continue;
                bLife[i]=0;
                bullets[i].gameObject.SetActive(false);
            }
            return;
        }
        FindLock();
        bool firing = cooldown > 0;
        cooldown -= dt;
        if (owner.finished || !ship.controlEnabled) bufferedShot = false;
        else
        {
            // 連射間隔中の押し直しを一発だけ保持。押しっぱなしでは予約を増やさない。
            // 冷却中は終了直前のタップだけ受け取り、離して数秒後に勝手に撃つのを防ぐ。
            if (ship.usePlayerInput && ShipInput.FirePressed)
            {
                if (!Overheated || RecoverySeconds <= .15f) bufferedShot = true;
                else DryFires++;
            }
            if (!Overheated && cooldown <= 0f && (bufferedShot || ship.input.fire))
            {
                bufferedShot = false;
                // 連射中のみ1フレーム未満の端数を繰り越す。冷却や押し直しでまとめ撃ちしない。
                cooldown = weapon.interval + (firing ? Mathf.Max(cooldown, -weapon.interval * .5f) : 0);
                if (GunEnergy >= weapon.energy)
                {
                    GunEnergy -= weapon.energy;
                    gunWait = gunRegenDelay;
                    Fire();
                    ShotFlash = 1f;
                    if (GunEnergy < weapon.energy) { Overheated = true; OverheatCount++; }
                }
                else DryFires++;
            }
        }

        for (int i = 0; i < Pool; i++)
        {
            if (bLife[i] <= 0f) continue;
            Vector3 a = bPos[i];
            bPos[i] += bVel[i] * dt;
            bLife[i] -= dt;
            if(owner.finished) { bLife[i]=0; bullets[i].gameObject.SetActive(false); continue; }
            var hit = field.Eligible(owner) ? field.HitTest(a,bPos[i]) : null;
            if (hit != null) { field.Damage(hit, weapon.damage, owner); bLife[i] = 0f; }
            else
            {
                var hs = HitShip(a, bPos[i], dt);
                if (hs != null)
                {
                    if (hs.ship.TakeHit(weapon.damage))
                    {
                        ShipHits++;
                        if (owner.isPlayer)
                            Confirm(new HitCue(hs.ship.transform.position, hs.ship.Velocity, hs.ship.spec.name, hs.ship.Recovering));
                        if (!hs.ship.Recovering) field.Explode(hs.ship.transform.position, hs.ship.Velocity * 0.9f, 3);
                    }
                    bLife[i] = 0f;
                }
            }
            if (bLife[i] <= 0f) { bullets[i].gameObject.SetActive(false); continue; }
            // プレイヤーの光弾だけ、遠ざかるにつれて光跡を伸ばす。当たり判定は変えない。
            if (owner.isPlayer)
            {
                float age = 1.4f - bLife[i];
                float width = Mathf.Lerp(1.4f, 5.5f, Mathf.Clamp01(age * 3f));
                bullets[i].localScale = new Vector3(width, width, Mathf.Min(5f, 1f + age * 60f));
            }
            bullets[i].position = bPos[i];
            bullets[i].rotation = Quaternion.LookRotation(bVel[i] - ship.Velocity);
        }
    }

    // 弾の通り道がほかの機体に当たったか（機体も動いているので、機体から見た弾の動きで調べる）
    Racer HitShip(Vector3 a, Vector3 b, float dt)
    {
        foreach (var r in racers)
        {
            if (r == owner || r.finished || r.ship == null || r.ship.Recovering) continue;
            Vector3 p = r.ship.transform.position;
            Vector3 a2 = a - (p - r.ship.Velocity * dt);
            Vector3 b2 = b - p;
            Vector3 ab = b2 - a2;
            float k = Mathf.Clamp01(Vector3.Dot(-a2, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
            if ((a2 + ab * k).sqrMagnitude < ShipHitRadius * ShipHitRadius) return r;
        }
        return null;
    }

    // 照準の補正: 機体の前方のゆるい範囲にいる、いちばん狙いやすい相手（中立ターゲットかほかの機体）
    void FindLock()
    {
        Vector3 origin = ship.transform.position;
        Vector3 dir = ship.MoveDir;
        float minDot = Mathf.Cos(weapon.assistCone * Mathf.Deg2Rad);
        float bestScore = float.MaxValue;
        HasLock = false;
        LockShip = null;
        if (field.Eligible(owner)) foreach (var t in field.targets)
        {
            if (!t.alive) continue;
            Consider(t.Position, t.Velocity, null, origin, dir, minDot, ref bestScore);
        }
        foreach (var r in racers)
        {
            if (r == owner || r.finished || r.ship == null || r.ship.Recovering || r.ship.RocketActive) continue;
            Consider(r.ship.transform.position, r.ship.Velocity, r.ship, origin, dir, minDot, ref bestScore);
        }
    }

    void Consider(Vector3 pos, Vector3 vel, HoverShip s, Vector3 origin, Vector3 dir, float minDot, ref float bestScore)
    {
        Vector3 d = pos - origin;
        float dist = d.magnitude;
        if (dist > assistRange || dist < 8f) return;
        float dot = Vector3.Dot(d / dist, dir);
        if (dot < minDot) return;
        float score = (1f - dot) * 2000f + dist * 0.05f;
        if (score >= bestScore) return;
        bestScore = score;
        HasLock = true;
        LockPos = pos;
        LockVel = vel;
        LockShip = s;
    }

    void Fire()
    {
        var t = ship.transform;
        side = !side;
        Vector3 muzzle = t.position + t.forward * 2.5f + t.right * (side ? 0.6f : -0.6f) - t.up * 0.2f;
        Vector3 dir = ship.MoveDir;
        if (HasLock)
        {
            // 当たるように、相手の動きを見越して少し先を狙う
            Vector3 rel = LockVel - ship.Velocity;
            float tt = Vector3.Distance(LockPos, muzzle) / weapon.bulletSpeed;
            Vector3 aim = LockPos + rel * tt;
            dir = (aim - muzzle).normalized;
        }
        if (aimError > 0f)
            dir = Quaternion.AngleAxis(Random.Range(-aimError, aimError), t.up) * Quaternion.AngleAxis(Random.Range(-aimError, aimError), t.right) * dir;
        int i = ShotsFired % Pool;
        ShotsFired++;
        bPos[i] = muzzle;
        bVel[i] = ship.Velocity + dir * weapon.bulletSpeed;
        bLife[i] = 1.4f;
        bullets[i].gameObject.SetActive(true);
        bullets[i].position = muzzle;
    }
}
