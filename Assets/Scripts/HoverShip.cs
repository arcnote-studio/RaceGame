using UnityEngine;

// 自機。コースの上を浮きながら走る。
// 位置は「コース上の距離 progress」と「左右のずれ x」で管理するので、落下や引っかかりが起きない。
public class HoverShip : MonoBehaviour
{
    [Header("速度 (m/s)  ※ 1 m/s = 3.6 km/h")]
    public float maxSpeed = 155f;       // 通常の最高速 ≒ 558 km/h
    public float boostMaxSpeed = 225f;  // ブースト中の最高速 ≒ 810 km/h
    public float accelRate = 0.45f;     // 加速の強さ
    public float brakePower = 110f;

    [Header("ハンドル")]
    public float steerRate = 1.5f;      // ハンドルを切ったときの向きの変わりやすさ
    public float yawDamping = 2.6f;     // 手を離したとき、まっすぐに戻る強さ
    public float curveDrift = 0.45f;    // カーブで外側にふくらむ強さ（0なら自動で曲がる）
    public float maxYaw = 0.38f;        // コースに対する向きの最大角（ラジアン）

    [Header("エネルギー（将来メイン砲と共有する予定）")]
    public float maxEnergy = 100f;
    public float boostDrain = 30f;      // ブースト中の1秒あたりの消費
    public float regen = 12f;           // 1秒あたりの回復
    public float regenDelay = 0.6f;     // ブースト後、回復が始まるまでの秒数
    public float wallEnergyCost = 4f;

    [Header("見た目")]
    public float hoverHeight = 1.1f;

    [HideInInspector] public Track track;
    [HideInInspector] public bool controlEnabled;

    public float Progress { get; private set; }  // スタートからの累計距離（周回しても増え続ける）
    public float X { get; private set; }         // 中心からの左右のずれ
    public float Yaw { get; private set; }       // コースに対する向き
    public float Speed { get; private set; }
    public float Energy { get; private set; }
    public bool Boosting { get; private set; }
    public float SteerVisual { get; private set; }
    public float Impact { get; private set; }    // 壁にぶつかった強さ（カメラの揺れ用）
    public float KmH => Speed * 3.6f;

    float regenWait;
    Transform[] flames;
    Vector3[] flameBaseScale;

    public void Init(Track t, float startProgress)
    {
        track = t;
        Progress = startProgress;
        Energy = maxEnergy;
        BuildModel();
        UpdateTransform(0f);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        float steer = controlEnabled ? ShipInput.Steer : 0f;
        bool wantBoost = controlEnabled && ShipInput.Boost;
        bool brake = controlEnabled && ShipInput.Brake;

        // --- エネルギーとブースト ---
        if (wantBoost && Energy > (Boosting ? 0f : 10f)) Boosting = true;
        else if (!wantBoost || Energy <= 0f) Boosting = false;

        if (Boosting)
        {
            Energy = Mathf.Max(0f, Energy - boostDrain * dt);
            regenWait = regenDelay;
        }
        else
        {
            regenWait -= dt;
            if (regenWait <= 0f) Energy = Mathf.Min(maxEnergy, Energy + regen * dt);
        }

        // --- 速度（アクセルは常にオン） ---
        if (controlEnabled)
        {
            float target = Boosting ? boostMaxSpeed : maxSpeed;
            if (Speed < target)
            {
                float rate = Boosting ? 1.3f : accelRate;
                Speed += ((target - Speed) * rate + (Boosting ? 15f : 4f)) * dt;
                Speed = Mathf.Min(Speed, target);
            }
            else
            {
                // ブースト後はゆっくり通常速度へ戻る
                Speed = Mathf.MoveTowards(Speed, target, 22f * dt);
            }
        }
        if (brake) Speed = Mathf.Max(0f, Speed - brakePower * dt);

        // --- ハンドル ---
        float k = track.Curvature(Progress);
        float yaw = Yaw;
        yaw += steer * steerRate * dt;
        yaw -= k * Speed * curveDrift * dt;   // カーブではまっすぐ進もうとして外にふくらむ
        yaw -= yaw * yawDamping * dt;         // 自然にコースの向きにそろう
        yaw = Mathf.Clamp(yaw, -maxYaw, maxYaw);
        Yaw = yaw;

        float x = X + Speed * Mathf.Sin(Yaw) * dt;
        Progress += Speed * Mathf.Cos(Yaw) * dt;

        // --- 壁との当たり ---
        Impact = Mathf.MoveTowards(Impact, 0f, dt * 3f);
        float lim = track.halfWidth - 1.8f;
        if (Mathf.Abs(x) > lim)
        {
            float side = Mathf.Sign(x);
            x = side * lim;
            float lateral = Speed * Mathf.Sin(Yaw) * side; // 壁に向かう速さ
            if (lateral > 6f)
            {
                Speed *= 0.88f;
                Energy = Mathf.Max(0f, Energy - wallEnergyCost);
                Impact = Mathf.Clamp01(lateral / 40f);
            }
            else
            {
                Speed = Mathf.Max(0f, Speed - 20f * dt); // こすっているだけ
            }
            if (Yaw * side > 0f) Yaw = -Yaw * 0.35f;      // 跳ね返る
        }
        X = x;

        SteerVisual = Mathf.Lerp(SteerVisual, steer, 1f - Mathf.Exp(-8f * dt));
        UpdateTransform(dt);
    }

    void UpdateTransform(float dt)
    {
        track.Frame(Progress, out var p, out var f, out var r, out var u);
        float bob = Mathf.Sin(Time.time * 3.1f) * 0.08f + Mathf.Sin(Time.time * 7.3f) * 0.03f;
        transform.position = p + r * X + u * (hoverHeight + bob);
        Vector3 shipFwd = Quaternion.AngleAxis(Yaw * Mathf.Rad2Deg, u) * f;
        float roll = -SteerVisual * 30f;
        float pitch = Boosting ? -2f : 0f;
        transform.rotation = Quaternion.LookRotation(shipFwd, u) * Quaternion.Euler(pitch, 0f, roll);

        // 噴射の炎の長さ
        if (flames != null)
        {
            float n = Speed / maxSpeed;
            float len = 0.3f + n * 0.7f + (Boosting ? 0.9f + Mathf.Sin(Time.time * 40f) * 0.15f : 0f);
            for (int i = 0; i < flames.Length; i++)
            {
                var s = flameBaseScale[i];
                flames[i].localScale = new Vector3(s.x, s.y, s.z * len);
            }
        }
    }

    // 箱を組み合わせた簡単な機体モデル
    void BuildModel()
    {
        var body = new MeshBuilder();
        body.AddBox(new Vector3(0, 0, 0.2f), Quaternion.identity, new Vector3(1.3f, 0.45f, 3.6f));          // 胴体
        body.AddBox(new Vector3(0, -0.05f, 2.3f), Quaternion.Euler(8f, 0, 0), new Vector3(0.8f, 0.3f, 1.4f)); // 機首
        body.AddBox(new Vector3(0, -0.05f, -1.0f), Quaternion.identity, new Vector3(4.4f, 0.12f, 1.5f));    // 主翼
        body.AddBox(new Vector3(-1.35f, 0.05f, -0.9f), Quaternion.identity, new Vector3(0.6f, 0.55f, 2.0f)); // 左エンジン
        body.AddBox(new Vector3(1.35f, 0.05f, -0.9f), Quaternion.identity, new Vector3(0.6f, 0.55f, 2.0f));  // 右エンジン
        body.ToObject("ShipBody", Mats.Get("ShipBody"), transform);

        var accent = new MeshBuilder();
        accent.AddBox(new Vector3(-2.15f, 0.35f, -1.3f), Quaternion.identity, new Vector3(0.1f, 0.8f, 0.9f));
        accent.AddBox(new Vector3(2.15f, 0.35f, -1.3f), Quaternion.identity, new Vector3(0.1f, 0.8f, 0.9f));
        accent.AddBox(new Vector3(0, 0.24f, 0.0f), Quaternion.identity, new Vector3(0.5f, 0.06f, 3.0f));
        accent.ToObject("ShipAccent", Mats.Get("ShipAccent"), transform);

        var canopy = new MeshBuilder();
        canopy.AddBox(new Vector3(0, 0.32f, 0.9f), Quaternion.Euler(-6f, 0, 0), new Vector3(0.6f, 0.3f, 1.2f));
        canopy.ToObject("Canopy", Mats.Get("GlowCyan"), transform);

        // 影（浮いている感じを出すため、路面に暗い板を置く）
        var shadow = new MeshBuilder();
        shadow.AddBox(new Vector3(0, -hoverHeight + 0.05f, 0), Quaternion.identity, new Vector3(3.6f, 0.01f, 4.2f));
        var sh = shadow.ToObject("Shadow", Mats.Get("Shadow"), transform);
        sh.transform.localPosition = Vector3.zero;

        // 噴射炎（後ろ向きに伸びる）
        flames = new Transform[2];
        flameBaseScale = new Vector3[2];
        for (int i = 0; i < 2; i++)
        {
            var fm = new MeshBuilder();
            fm.AddBox(new Vector3(0, 0, -0.5f), Quaternion.identity, new Vector3(1f, 1f, 1f)); // 原点から後ろへ伸びる
            var go = fm.ToObject("Flame" + i, Mats.Get("GlowOrange"), transform);
            go.transform.localPosition = new Vector3(i == 0 ? -1.35f : 1.35f, 0.05f, -1.9f);
            flameBaseScale[i] = new Vector3(0.4f, 0.4f, 1f);
            go.transform.localScale = flameBaseScale[i];
            flames[i] = go.transform;
        }
    }
}
