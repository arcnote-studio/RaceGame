using System.Collections.Generic;
using UnityEngine;

// 撃つ対象（空中に浮かぶ中立ターゲット）。壊すと点数とエネルギーが少しもらえ、しばらくすると復活する。
public class AirTarget
{
    public Transform tf;
    public Vector3 basePos;
    public Vector3 up;
    public float phase;
    public float hp;
    public bool alive = true;
    public float respawnTimer;
    public float flash;
    public Vector3 Position => tf.position;
    public Vector3 Velocity;
}

public class TargetField : MonoBehaviour
{
    public const float HitRadius = 4.5f;
    public const int Count = 10;          // 1周に置く数
    public const int Points = 50;         // 1つ壊したときの点（1周分全部で、CP1回の1位と4～5位の差くらい）
    const float MaxHp = 3f;
    const float RespawnTime = 8f;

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
    float[] flashLife;
    int flashNext;

    public void Init(Track track)
    {
        var rnd = new System.Random(21);
        float Rn(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        var coreMesh = new MeshBuilder();
        coreMesh.AddBox(Vector3.zero, Quaternion.Euler(45f, 0f, 45f), new Vector3(2.6f, 2.6f, 2.6f));
        var core = coreMesh.ToMesh("TargetCore");
        var frameMesh = new MeshBuilder();
        frameMesh.AddBox(Vector3.zero, Quaternion.identity, new Vector3(7f, 0.25f, 0.25f));
        frameMesh.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0.25f, 7f, 0.25f));
        frameMesh.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0.25f, 0.25f, 7f));
        var frame = frameMesh.ToMesh("TargetFrame");

        for (int i = 0; i < Count; i++)
        {
            float sPos = 350f + i * (track.Length - 450f) / Count + Rn(-60f, 60f);
            Vector2 bd = track.Bounds2D(sPos);
            float ang = Rn(0f, Mathf.PI * 2f);
            float rad = Rn(0.15f, 0.7f);
            track.Frame(sPos, out _, out _, out _, out var u);
            var t = new AirTarget
            {
                basePos = track.TubeAmount(sPos) > 0.5f
                    ? track.Point(sPos, Mathf.Cos(ang) * bd.x * 0.45f, Mathf.Sin(ang) * bd.y * 0.45f)
                    : track.Point(sPos, Mathf.Cos(ang) * bd.x * rad, Mathf.Sin(ang) * bd.y * rad),
                up = u,
                phase = Rn(0f, 10f),
                hp = MaxHp,
            };
            var go = new GameObject("Target" + i);
            go.transform.SetParent(transform, false);
            go.transform.position = t.basePos;
            AddMesh(go.transform, core, Mats.Get("GlowOrange"));
            AddMesh(go.transform, frame, Mats.Get("GlowWhite"));
            t.tf = go.transform;
            targets.Add(t);
        }

        // 爆発の破片と閃光を先に用意しておく（使い回す）
        var cube = new MeshBuilder();
        cube.AddBox(Vector3.zero, Quaternion.identity, Vector3.one);
        var cubeMesh = cube.ToMesh("Debris");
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
        var flashMesh = coreMesh.ToMesh("Flash");
        for (int i = 0; i < flashes.Length; i++)
        {
            var go = new GameObject("Flash");
            go.transform.SetParent(transform, false);
            AddMesh(go.transform, flashMesh, Mats.Get("GlowYellow"));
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
        float dt = Time.deltaTime;
        float time = Time.time;
        foreach (var t in targets)
        {
            if (!t.alive)
            {
                t.respawnTimer -= dt;
                if (t.respawnTimer <= 0f)
                {
                    t.alive = true;
                    t.hp = MaxHp;
                    t.tf.gameObject.SetActive(true);
                }
                continue;
            }
            Vector3 prev = t.tf.position;
            t.tf.position = t.basePos + t.up * Mathf.Sin(time * 0.9f + t.phase) * 4f;
            t.Velocity = (t.tf.position - prev) / Mathf.Max(dt, 0.0001f);
            t.tf.rotation = Quaternion.Euler(time * 40f + t.phase * 30f, time * 70f, 0f);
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
            flashes[i].localScale = Vector3.one * (2f + a * 7f) * (flashLife[i] > 0f ? 1f : 0f);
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

    // 当たった。壊したら撃った機体に点数とエネルギー
    public void Damage(AirTarget t, float damage, Racer owner)
    {
        if (!t.alive) return;
        t.hp -= damage;
        t.flash = 1f;
        if (owner.isPlayer) PlayerHits++;
        if (t.hp > 0.01f) return;
        t.alive = false;
        t.respawnTimer = RespawnTime;
        t.tf.gameObject.SetActive(false);
        owner.AddTargetPoints(Points);
        owner.ship.AddEnergy(8f);
        if (owner.isPlayer) PlayerDestroyed++;
        Explode(t.Position, owner.ship.Velocity * 0.6f, 14);
    }

    // 爆発の見た目。carry は破片が一瞬で後ろへ消えないよう足す速さ
    public void Explode(Vector3 p, Vector3 carry, int pieces)
    {
        for (int k = 0; k < pieces; k++)
        {
            int i = debrisNext;
            debrisNext = (debrisNext + 1) % DebrisCount;
            debris[i].gameObject.SetActive(true);
            debris[i].position = p;
            debrisVel[i] = carry + Random.onUnitSphere * Random.Range(15f, 45f);
            debrisLife[i] = Random.Range(0.6f, 1.1f);
        }
        int f = flashNext;
        flashNext = (flashNext + 1) % flashes.Length;
        flashes[f].gameObject.SetActive(true);
        flashes[f].position = p;
        flashVel[f] = carry;
        flashLife[f] = 0.3f;
    }
}

// メイン砲。押している間、連射する。機体ごとに1つ。
// 1発ごとにエネルギーを少し使い（ブーストと共有）、熱がたまりすぎるとオーバーヒートしてしばらく撃てない。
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
    float cooldown, gunWait;
    bool side;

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
        weapon = w;
        var mb = new MeshBuilder();
        float s = w.bulletSize;
        mb.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0.35f * s, 0.35f * s, 5f));
        bulletMesh = mb.ToMesh("Bullet");
        bulletMat = Mats.Get(w.material);
        foreach (var b in bullets)
        {
            b.GetComponent<MeshFilter>().sharedMesh = bulletMesh;
            b.GetComponent<MeshRenderer>().sharedMaterial = bulletMat;
        }
    }

    void Update()
    {
        if (ship == null) return;
        float dt = Time.deltaTime;

        // 射撃エネルギーの回復（撃っている間は回復しない）
        gunWait -= dt;
        if (gunWait <= 0f) GunEnergy = Mathf.Min(MaxGunEnergy, GunEnergy + gunRegen * dt);
        if (Overheated && GunEnergy >= 30f) Overheated = false;

        FindLock();

        cooldown -= dt;
        if (ship.input.fire && ship.controlEnabled && !Overheated && cooldown <= 0f)
        {
            cooldown = weapon.interval;
            if (GunEnergy >= weapon.energy)
            {
                GunEnergy -= weapon.energy;
                gunWait = gunRegenDelay;
                Fire();
                if (GunEnergy < weapon.energy) { Overheated = true; OverheatCount++; }
            }
            else DryFires++;
        }

        for (int i = 0; i < Pool; i++)
        {
            if (bLife[i] <= 0f) continue;
            Vector3 a = bPos[i];
            bPos[i] += bVel[i] * dt;
            bLife[i] -= dt;
            var hit = field.HitTest(a, bPos[i]);
            if (hit != null) { field.Damage(hit, weapon.damage, owner); bLife[i] = 0f; }
            else
            {
                var hs = HitShip(a, bPos[i], dt);
                if (hs != null)
                {
                    hs.ship.TakeHit(weapon.damage);
                    ShipHits++;
                    field.Explode(bPos[i], hs.ship.Velocity * 0.9f, 3);
                    bLife[i] = 0f;
                }
            }
            if (bLife[i] <= 0f) { bullets[i].gameObject.SetActive(false); continue; }
            bullets[i].position = bPos[i];
            bullets[i].rotation = Quaternion.LookRotation(bVel[i] - ship.Velocity);
        }
    }

    // 弾の通り道がほかの機体に当たったか（機体も動いているので、機体から見た弾の動きで調べる）
    Racer HitShip(Vector3 a, Vector3 b, float dt)
    {
        foreach (var r in racers)
        {
            if (r == owner || r.ship == null) continue;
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
        foreach (var t in field.targets)
        {
            if (!t.alive) continue;
            Consider(t.Position, t.Velocity, null, origin, dir, minDot, ref bestScore);
        }
        foreach (var r in racers)
        {
            if (r == owner || r.ship == null) continue;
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
