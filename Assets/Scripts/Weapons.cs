using System.Collections.Generic;
using UnityEngine;

// 撃つ対象（空中に浮かぶ中立ターゲット）。壊すと点数とエネルギーが少しもらえ、しばらくすると復活する。
public class AirTarget
{
    public Transform tf;
    public Vector3 basePos;
    public Vector3 up;
    public float phase;
    public int hp;
    public bool alive = true;
    public float respawnTimer;
    public float flash;
    public Vector3 Position => tf.position;
    public Vector3 Velocity;
}

public class TargetField : MonoBehaviour
{
    public const float HitRadius = 4.5f;
    const int MaxHp = 3;
    const float RespawnTime = 8f;

    public readonly List<AirTarget> targets = new List<AirTarget>();
    public int Score { get; private set; }
    public int Destroyed { get; private set; } // 音の合図
    public int Hits { get; private set; }      // 音の合図

    HoverShip ship;

    // 破片（爆発の見た目）
    const int DebrisCount = 60;
    Transform[] debris;
    Vector3[] debrisVel;
    float[] debrisLife;
    int debrisNext;
    Transform[] flashes;
    float[] flashLife;
    int flashNext;

    public void Init(Track track, HoverShip s)
    {
        ship = s;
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

        const int N = 22;
        for (int i = 0; i < N; i++)
        {
            float sPos = 300f + i * (track.Length - 400f) / N + Rn(-40f, 40f);
            Vector2 bd = track.Bounds2D(sPos);
            float ang = Rn(0f, Mathf.PI * 2f);
            float rad = Rn(0.15f, 0.7f);
            track.Frame(sPos, out _, out _, out _, out var u);
            var t = new AirTarget
            {
                basePos = track.TubeAmount(sPos) > 0.5f
                    ? track.Point(sPos, Rn(-0.45f, 0.45f) * bd.x, -bd.y * Rn(0.55f, 0.8f)) // チューブでは底を走る機体から狙える低さに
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
        flashes = new Transform[4];
        flashLife = new float[4];
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("Flash");
            go.transform.SetParent(transform, false);
            AddMesh(go.transform, coreMesh.ToMesh("Flash"), Mats.Get("GlowYellow"));
            go.SetActive(false);
            flashes[i] = go.transform;
        }
    }

    static void AddMesh(Transform parent, Mesh mesh, Material mat)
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
            flashes[i].position += ship.Velocity * 0.6f * dt;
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

    public void Damage(AirTarget t)
    {
        if (!t.alive) return;
        t.hp--;
        t.flash = 1f;
        Hits++;
        if (t.hp > 0) return;
        t.alive = false;
        t.respawnTimer = RespawnTime;
        t.tf.gameObject.SetActive(false);
        Score += 100;
        Destroyed++;
        ship.AddEnergy(8f);
        Explode(t.Position);
    }

    void Explode(Vector3 p)
    {
        Vector3 carry = ship.Velocity * 0.6f; // 破片が一瞬で後ろへ消えないよう、機体の速さの一部を足す
        for (int k = 0; k < 14; k++)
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
        flashLife[f] = 0.3f;
    }

    // 照準の補正: 機体の前方のゆるい範囲にいる、いちばん狙いやすいターゲット
    public AirTarget FindTarget(Vector3 origin, Vector3 dir, float maxDist, float coneDeg)
    {
        AirTarget best = null;
        float bestScore = float.MaxValue;
        float minDot = Mathf.Cos(coneDeg * Mathf.Deg2Rad);
        foreach (var t in targets)
        {
            if (!t.alive) continue;
            Vector3 d = t.Position - origin;
            float dist = d.magnitude;
            if (dist > maxDist || dist < 8f) continue;
            float dot = Vector3.Dot(d / dist, dir);
            if (dot < minDot) continue;
            float score = (1f - dot) * 2000f + dist * 0.05f;
            if (score < bestScore) { bestScore = score; best = t; }
        }
        return best;
    }
}

// メイン砲。押している間、連射する。
// 1発ごとにエネルギーを少し使い（ブーストと共有）、熱がたまりすぎるとオーバーヒートしてしばらく撃てない。
public class MainCannon : MonoBehaviour
{
    public float fireInterval = 0.1f;  // 連射の間隔（秒）
    public float shotEnergy = 1.2f;    // 1発で使うエネルギー
    public float heatPerShot = 6.5f;   // 1発でたまる熱（100でオーバーヒート）
    public float coolRate = 28f;       // 1秒で下がる熱
    public float bulletSpeed = 520f;   // 弾の速さ（機体に対して）
    public float assistCone = 11f;     // 照準補正が効く角度（度）
    public float assistRange = 750f;

    public float Heat { get; private set; }
    public bool Overheated { get; private set; }
    public int ShotsFired { get; private set; }   // 音の合図
    public int OverheatCount { get; private set; } // 音の合図
    public int DryFires { get; private set; }      // エネルギー不足で撃てなかった（音の合図）
    public AirTarget LockTarget { get; private set; }

    HoverShip ship;
    TargetField field;
    float cooldown;
    bool side;

    const int Pool = 40;
    Transform[] bullets;
    Vector3[] bPos, bVel;
    float[] bLife;

    public void Init(HoverShip s, TargetField f)
    {
        ship = s;
        field = f;
        var mb = new MeshBuilder();
        mb.AddBox(Vector3.zero, Quaternion.identity, new Vector3(0.35f, 0.35f, 5f));
        var mesh = mb.ToMesh("Bullet");
        bullets = new Transform[Pool];
        bPos = new Vector3[Pool];
        bVel = new Vector3[Pool];
        bLife = new float[Pool];
        for (int i = 0; i < Pool; i++)
        {
            var go = new GameObject("Bullet");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Get("GlowYellow");
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            bullets[i] = go.transform;
        }
    }

    void Update()
    {
        if (ship == null) return;
        float dt = Time.deltaTime;

        Heat = Mathf.Max(0f, Heat - coolRate * (Overheated ? 0.8f : 1f) * dt);
        if (Overheated && Heat <= 25f) Overheated = false;

        Vector3 origin = ship.transform.position;
        LockTarget = field.FindTarget(origin, ship.MoveDir, assistRange, assistCone);

        cooldown -= dt;
        if (ShipInput.Fire && ship.controlEnabled && !Overheated && cooldown <= 0f)
        {
            cooldown = fireInterval;
            if (ship.UseEnergy(shotEnergy))
            {
                Fire();
                Heat += heatPerShot;
                if (Heat >= 100f) { Heat = 100f; Overheated = true; OverheatCount++; }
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
            if (hit != null) { field.Damage(hit); bLife[i] = 0f; }
            if (bLife[i] <= 0f) { bullets[i].gameObject.SetActive(false); continue; }
            bullets[i].position = bPos[i];
            bullets[i].rotation = Quaternion.LookRotation(bVel[i] - ship.Velocity);
        }
    }

    void Fire()
    {
        var t = ship.transform;
        side = !side;
        Vector3 muzzle = t.position + t.forward * 2.5f + t.right * (side ? 0.6f : -0.6f) - t.up * 0.2f;
        Vector3 dir = ship.MoveDir;
        if (LockTarget != null)
        {
            // 当たるように、相手の動きを見越して少し先を狙う
            Vector3 rel = LockTarget.Velocity - ship.Velocity;
            float tt = Vector3.Distance(LockTarget.Position, muzzle) / bulletSpeed;
            Vector3 aim = LockTarget.Position + rel * tt;
            dir = (aim - muzzle).normalized;
        }
        int i = ShotsFired % Pool;
        ShotsFired++;
        bPos[i] = muzzle;
        bVel[i] = ship.Velocity + dir * bulletSpeed;
        bLife[i] = 1.4f;
        bullets[i].gameObject.SetActive(true);
        bullets[i].position = muzzle;
    }
}
