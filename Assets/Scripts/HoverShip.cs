using UnityEngine;

// 自機。コースの空間の中を、左右だけでなく上下にも自由に飛ぶ。
// 位置は「コース上の距離 Progress」「左右のずれ X」「上下のずれ Y」で管理する。
// 向きは、コースの進む方向に対して左右に Yaw、上下に Pitch だけ傾いている。
public class HoverShip : MonoBehaviour
{
    [Header("速度 (m/s)  ※ 1 m/s = 3.6 km/h")]
    public float maxSpeed = 155f;       // 通常の最高速 ≒ 558 km/h
    public float boostMaxSpeed = 225f;  // ブースト中の最高速 ≒ 810 km/h
    public float accelRate = 0.45f;
    public float brakePower = 150f;     // ブレーキの強さ（押している間はアクセルも切れる）

    [Header("操縦")]
    public float steerRate = 1.5f;      // 左右の向きの変わりやすさ
    public float pitchRate = 1.3f;      // 上下の向きの変わりやすさ
    public float yawDamping = 2.6f;     // 手を離したとき、コースの向きにそろう強さ
    public float curveDrift = 0.45f;    // カーブで外側にふくらむ強さ
    public float maxYaw = 0.38f;
    public float maxPitch = 0.4f;

    [Header("ドリフト（ブレーキ＋左右で発動）")]
    public float driftSteerRate = 3.0f;
    public float driftDecel = 18f;
    public float driftBodyAngle = 0.55f;
    public float driftRegenBonus = 2.5f;
    public float driftExitBoost = 12f;

    [Header("エネルギー（ブーストとメイン砲で共有）")]
    public float maxEnergy = 100f;
    public float boostDrain = 30f;
    public float regen = 12f;
    public float regenDelay = 0.6f;
    public float wallEnergyCost = 4f;

    [HideInInspector] public Track track;
    [HideInInspector] public bool controlEnabled;

    // レース用
    [HideInInspector] public ShipControl input;   // CPU はここに操作を入れる
    [HideInInspector] public bool usePlayerInput; // true ならタッチ・キーボードの操作で動く
    [HideInInspector] public ShipSpec spec;
    [HideInInspector] public float speedMul = 1f; // CPU の速さの調整（離れすぎないように）
    [HideInInspector] public float slip;          // スリップストリーム（前の機体の真後ろ）0～1
    public float Armor { get; private set; } = 1f;
    public int HitsTaken { get; private set; }    // 撃たれた回数（音の合図）
    public float HitFlash { get; private set; }

    // 基準機の値（特性の割合をかける元）
    const float BaseMax = 155f, BaseBoostMax = 225f, BaseAccel = 0.45f, BaseSteer = 1.5f, BasePitch = 1.3f, BaseMaxYaw = 0.38f;
    const float SlipBonus = 0.08f;   // スリップストリーム中は最高速が8%上がる
    const float HitSlow = 3.2f;      // 被弾1ダメージあたりの失速（m/s、装甲100のとき）

    public void ApplySpec(ShipSpec s)
    {
        spec = s;
        float sp = s.speed / 100f, ac = s.accel / 100f, ha = s.handling / 100f;
        maxSpeed = BaseMax * sp;
        boostMaxSpeed = BaseBoostMax * sp;
        accelRate = BaseAccel * ac;
        steerRate = BaseSteer * ha;
        pitchRate = BasePitch * ha;
        maxYaw = BaseMaxYaw * Mathf.Sqrt(ha);
        Armor = s.armor / 100f;
        if (accentMat != null) accentMat.SetColor("_BaseColor", s.color);
    }

    // 弾が当たった: 少し失速する（装甲が厚いほど少ない）
    public void TakeHit(float damage)
    {
        Speed = Mathf.Max(0f, Speed - HitSlow * damage / Armor);
        HitsTaken++;
        HitFlash = 1f;
        Impact = Mathf.Max(Impact, 0.25f);
    }

    // 機体同士がぶつかったときの押し合い
    public void Push(float dx, float dy, float speedScale)
    {
        X += dx; Y += dy;
        Speed *= speedScale;
    }

    public float Progress { get; private set; }
    public float X { get; private set; }
    public float Y { get; private set; }
    public float Yaw { get; private set; }
    public float Pitch { get; private set; }
    public float Speed { get; private set; }
    public float Energy { get; private set; }
    public bool Boosting { get; private set; }
    public float SteerVisual { get; private set; }
    public float Impact { get; private set; }
    public float KmH => Speed * 3.6f;
    public bool Drifting { get; private set; }
    public float DriftAngle { get; private set; }
    public bool Braking { get; private set; }
    public int WallHits { get; private set; }
    public int DriftBoosts { get; private set; }
    public float hoverHeight => 0f; // カメラ用（空中なので0）

    // 機体が進んでいる向き（世界の座標）
    public Vector3 MoveDir { get; private set; } = Vector3.forward;
    public Vector3 Velocity => MoveDir * Speed;
    public float TubeAmount { get; private set; }   // 1ならチューブの中
    public Vector3 ShipUp { get; private set; } = Vector3.up; // 機体の上方向（チューブでは筒の中心向き）

    float regenWait;
    float driftDir, driftTime;
    float pitchVisual;
    Material accentMat;
    Transform[] flames;
    Vector3[] flameBaseScale;

    public void Init(Track t, float startProgress, float startX = 0f)
    {
        track = t;
        Progress = startProgress;
        X = startX;
        Y = -Track.OpenHalfH + 6f; // 最初は床の近くから
        Energy = maxEnergy;
        BuildModel();
        UpdateTransform();
    }

    // メイン砲などがエネルギーを使う
    public bool UseEnergy(float amount)
    {
        if (Energy < amount) return false;
        Energy -= amount;
        regenWait = regenDelay;
        return true;
    }

    public void AddEnergy(float amount) => Energy = Mathf.Min(maxEnergy, Energy + amount);

    // 操縦の基準の傾き（ラジアン）。開けた区間では0。チューブで壁に張り付くと、
    // 張り付いた位置に合わせて回る（天井に張り付けば逆さまになる）。
    // Yaw/Pitch はこの傾けた基準に対する角度。
    public float ControlRoll { get; private set; }
    public bool OnWall { get; private set; }   // チューブの壁に張り付いているか

    [Header("チューブ（磁力で壁に張り付く）")]
    public float magnetStart = 0.6f;   // 中心からこの割合より外に出ると壁に引き寄せられる
    public float magnetPull = 1.6f;    // 引き寄せる強さ
    public float rideGap = 1.2f;       // 壁から機体までのすき間（m）

    // 操縦の基準（傾き込み）での右と上を、コースの左右(r)・上下(u)の成分で返す
    static Vector2 RightOf(float roll) => new Vector2(Mathf.Cos(roll), Mathf.Sin(roll));
    static Vector2 UpOf(float roll) => new Vector2(-Mathf.Sin(roll), Mathf.Cos(roll));

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        if (usePlayerInput)
        {
            input.steer = ShipInput.Steer; input.lift = ShipInput.Lift;
            input.boost = ShipInput.Boost; input.brake = ShipInput.Brake; input.fire = ShipInput.Fire;
        }
        HitFlash = Mathf.MoveTowards(HitFlash, 0f, dt * 4f);
        float steer = controlEnabled ? input.steer : 0f;
        float lift = controlEnabled ? input.lift : 0f;
        bool wantBoost = controlEnabled && input.boost;
        bool brake = controlEnabled && input.brake;
        TubeAmount = track.TubeAmount(Progress);

        // --- ドリフト ---
        if (!Drifting && brake && Mathf.Abs(steer) > 0.25f && Speed > 70f)
        {
            Drifting = true;
            driftDir = Mathf.Sign(steer);
            driftTime = 0f;
        }
        if (Drifting && (!brake || Speed < 45f))
        {
            Drifting = false;
            if (driftTime > 1f && controlEnabled) { Speed += driftExitBoost; DriftBoosts++; }
        }
        if (Drifting) driftTime += dt;
        Braking = brake && !Drifting;

        // --- エネルギーとブースト ---
        // 押したときにエネルギーが少しでもあれば発動する（以前は10未満だと発動しなかった）
        if (wantBoost && Energy > 1f) Boosting = true;
        else if (!wantBoost || Energy <= 0f) Boosting = false;
        BoostDenied = wantBoost && !Boosting;
        if (Boosting)
        {
            Energy = Mathf.Max(0f, Energy - boostDrain * dt);
            regenWait = regenDelay;
        }
        else
        {
            regenWait -= dt;
            float rg = regen * (Drifting ? driftRegenBonus : 1f);
            if (regenWait <= 0f) Energy = Mathf.Min(maxEnergy, Energy + rg * dt);
        }

        // --- 速度 ---
        // ブーストはブレーキより優先（両方押していても加速する）
        if (Boosting && !Drifting) brake = false;
        if (Drifting) Speed = Mathf.Max(0f, Speed - driftDecel * dt);
        else if (brake) Speed = Mathf.Max(0f, Speed - brakePower * dt);
        else if (controlEnabled)
        {
            float target = (Boosting ? boostMaxSpeed : maxSpeed) * speedMul * (1f + SlipBonus * slip);
            if (Speed < target)
            {
                float rate = Boosting ? 1.3f : accelRate;
                Speed += ((target - Speed) * rate + (Boosting ? 15f : 4f)) * dt;
                Speed = Mathf.Min(Speed, target);
            }
            else Speed = Mathf.MoveTowards(Speed, target, 22f * dt);
        }

        // --- コースが曲がることによる、まっすぐ進もうとするずれ（操縦の基準の向きに直す） ---
        float kh = track.CurvatureH(Progress);
        float kv = track.CurvatureV(Progress);
        Vector2 rc = RightOf(ControlRoll), uc = UpOf(ControlRoll);
        Vector2 curveWorld = new Vector2(-kh, -kv) * (Speed * curveDrift); // (左右, 上下)
        float curveYaw = Vector2.Dot(curveWorld, rc);
        float curvePitch = Vector2.Dot(curveWorld, uc);

        // --- 左右の向き ---
        float yaw = Yaw;
        if (Drifting)
        {
            float amount = Mathf.Clamp(0.55f + 0.45f * steer * driftDir, 0.15f, 1f);
            yaw += driftDir * amount * driftSteerRate * dt;
            yaw += curveYaw * 0.4f * dt;
            yaw -= yaw * yawDamping * 0.6f * dt;
            yaw = Mathf.Clamp(yaw, -maxYaw * 1.6f, maxYaw * 1.6f);
        }
        else
        {
            yaw += steer * steerRate * dt;
            yaw += curveYaw * dt;
            yaw -= yaw * yawDamping * dt;
            yaw = Mathf.Clamp(yaw, -maxYaw, maxYaw);
        }

        // --- 上下の向き ---
        float pitch = Pitch;
        pitch += lift * pitchRate * dt;
        pitch += curvePitch * dt;
        pitch -= pitch * yawDamping * dt;

        // --- チューブ: 中心から外に出ると、磁力で壁に引き寄せられる（上を押している間は引き寄せない） ---
        Vector2 bd = track.Bounds2D(Progress);
        float rideR = Track.TubeR - rideGap;
        float radial = new Vector2(X, Y).magnitude;
        bool inTube = TubeAmount > 0.98f;
        if (inTube && lift < 0.3f)
        {
            float m = Mathf.InverseLerp(rideR * magnetStart, rideR, radial);
            if (m > 0f)
            {
                // 外向き（壁の方向）を、操縦の基準の上下成分に直して下向きに引く
                Vector2 outDir = new Vector2(X, Y) / Mathf.Max(radial, 0.001f);
                float outInPitch = Vector2.Dot(outDir, uc);   // 外向きが「上」に対してどれだけか
                float outInYaw = Vector2.Dot(outDir, rc);
                pitch += outInPitch * magnetPull * m * dt;
                yaw += outInYaw * magnetPull * m * dt * 0.3f;
            }
        }
        pitch = Mathf.Clamp(pitch, -maxPitch, maxPitch);
        Yaw = yaw;
        Pitch = pitch;

        float targetDrift = Drifting ? driftDir * driftBodyAngle : 0f;
        DriftAngle = Mathf.Lerp(DriftAngle, targetDrift, 1f - Mathf.Exp(-(Drifting ? 6f : 4f) * dt));

        // --- 移動（操縦の基準での左右・上下を、コースの左右・上下に直して動かす） ---
        float cp = Mathf.Cos(Pitch);
        Vector2 moveLocal = new Vector2(Mathf.Sin(Yaw) * cp, Mathf.Sin(Pitch));
        Vector2 move = rc * moveLocal.x + uc * moveLocal.y;
        float x = X + Speed * move.x * dt;
        float y = Y + Speed * move.y * dt;
        Progress += Speed * Mathf.Cos(Yaw) * cp * dt;

        // --- チューブの壁に張り付く ---
        TubeAmount = track.TubeAmount(Progress);
        inTube = TubeAmount > 0.98f;
        Vector2 pos2 = new Vector2(x, y);
        float rad2 = pos2.magnitude;
        OnWall = false;
        if (inTube && rad2 >= rideR)
        {
            // 壁の上に乗せる。壁に向かう動きは止め、壁に沿った動きは残す（減速しない）
            pos2 = pos2 / rad2 * rideR;
            OnWall = true;
            x = pos2.x; y = pos2.y;
            Vector2 outDir = pos2 / rideR;
            if (Vector2.Dot(move, outDir) > 0f) RemoveOutward(outDir);
        }

        // --- 張り付いた位置に合わせて操縦の基準を回す（天井なら逆さま） ---
        float targetRoll = ControlRoll;
        float rollRate = 0f;
        if (inTube)
        {
            float wallness = Mathf.InverseLerp(rideR * 0.5f, rideR, rad2);
            if (wallness > 0f)
            {
                // 張り付く位置の角度（真下=0、右の壁=+90度）
                targetRoll = Mathf.Atan2(x, -y);
                rollRate = 10f * wallness;
            }
        }
        else
        {
            targetRoll = 0f;          // 開けた区間では水平に戻す
            rollRate = 2.5f;
        }
        if (rollRate > 0f)
        {
            float newRoll = Mathf.LerpAngle(ControlRoll * Mathf.Rad2Deg, targetRoll * Mathf.Rad2Deg, 1f - Mathf.Exp(-rollRate * dt)) * Mathf.Deg2Rad;
            SetControlRoll(newRoll);
        }

        // --- 飛べる範囲の外側（見えない壁）: 位置を内側に戻すだけで、基本は減速しない ---
        Impact = Mathf.MoveTowards(Impact, 0f, dt * 3f);
        bd = track.Bounds2D(Progress);
        float qx = x / bd.x, qy = y / bd.y;
        float r2 = Mathf.Sqrt(qx * qx + qy * qy);
        if (r2 > 1f)
        {
            x /= r2; y /= r2;
            Vector2 n = new Vector2(x / (bd.x * bd.x), y / (bd.y * bd.y)).normalized;
            rc = RightOf(ControlRoll); uc = UpOf(ControlRoll);
            Vector2 mv = rc * (Mathf.Sin(Yaw) * Mathf.Cos(Pitch)) + uc * Mathf.Sin(Pitch);
            float outward = Vector2.Dot(mv, n);
            // 真正面から強く突っ込んだときだけ、少し減速する
            if (outward * Speed > 35f)
            {
                Speed *= 0.95f;
                Energy = Mathf.Max(0f, Energy - wallEnergyCost * 0.5f);
                Impact = Mathf.Clamp01(outward * Speed / 60f);
                WallHits++;
            }
            if (outward > 0f) RemoveOutward(n, 0.3f);
        }
        X = x; Y = y;

        SteerVisual = Mathf.Lerp(SteerVisual, steer, 1f - Mathf.Exp(-8f * dt));
        pitchVisual = Mathf.Lerp(pitchVisual, lift, 1f - Mathf.Exp(-6f * dt));
        UpdateTransform();
    }

    public bool BoostDenied { get; private set; }  // ブーストを押したがエネルギー切れ

    // 進む向きから、外向き(n: コースの左右・上下)の成分を取り除く。bounce は跳ね返りの強さ
    void RemoveOutward(Vector2 n, float bounce = 0f)
    {
        Vector2 rc = RightOf(ControlRoll), uc = UpOf(ControlRoll);
        Vector2 mv = rc * Mathf.Sin(Yaw) + uc * Mathf.Sin(Pitch);
        float o = Vector2.Dot(mv, n);
        if (o <= 0f) return;
        mv -= n * o * (1f + bounce);
        Yaw = Mathf.Asin(Mathf.Clamp(Vector2.Dot(mv, rc), -0.95f, 0.95f));
        Pitch = Mathf.Asin(Mathf.Clamp(Vector2.Dot(mv, uc), -0.95f, 0.95f));
    }

    // 操縦の基準を回す。進んでいる向きが急に変わらないよう、Yaw/Pitch も合わせて直す
    void SetControlRoll(float newRoll)
    {
        Vector2 mvWorld = RightOf(ControlRoll) * Mathf.Sin(Yaw) + UpOf(ControlRoll) * Mathf.Sin(Pitch);
        ControlRoll = newRoll;
        Yaw = Mathf.Asin(Mathf.Clamp(Vector2.Dot(mvWorld, RightOf(newRoll)), -0.95f, 0.95f));
        Pitch = Mathf.Asin(Mathf.Clamp(Vector2.Dot(mvWorld, UpOf(newRoll)), -0.95f, 0.95f));
    }

    // コースに対する角度から、世界の向きを求める（操縦の基準の傾き込み）
    public Vector3 DirFromAngles(float s, float yaw, float pitch)
    {
        track.Frame(s, out _, out var f, out var r, out var u);
        Vector2 rc = RightOf(ControlRoll), uc = UpOf(ControlRoll);
        Vector3 right = r * rc.x + u * rc.y;
        Vector3 upv = r * uc.x + u * uc.y;
        return (Mathf.Cos(pitch) * (Mathf.Cos(yaw) * f + Mathf.Sin(yaw) * right) + Mathf.Sin(pitch) * upv).normalized;
    }

    void UpdateTransform()
    {
        track.Frame(Progress, out var p, out var f, out var r, out var u);
        float bob = OnWall ? 0f : Mathf.Sin(Time.time * 2.3f) * 0.12f;
        Vector2 uc = UpOf(ControlRoll);
        Vector3 shipUp = (r * uc.x + u * uc.y).normalized;
        transform.position = p + r * X + u * Y + shipUp * bob;
        MoveDir = DirFromAngles(Progress, Yaw, Pitch);
        Vector3 bodyDir = DirFromAngles(Progress, Yaw + DriftAngle, Pitch);
        float roll = -SteerVisual * 28f - DriftAngle * Mathf.Rad2Deg * 0.5f;
        ShipUp = shipUp;
        transform.rotation = Quaternion.LookRotation(bodyDir, shipUp) * Quaternion.Euler(-pitchVisual * 6f, 0f, roll);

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
        body.AddBox(new Vector3(0, -0.25f, 1.2f), Quaternion.identity, new Vector3(0.25f, 0.2f, 1.0f));     // 砲身
        body.ToObject("ShipBody", Mats.Get("ShipBody"), transform);

        var accent = new MeshBuilder();
        accent.AddBox(new Vector3(-2.15f, 0.35f, -1.3f), Quaternion.identity, new Vector3(0.1f, 0.8f, 0.9f));
        accent.AddBox(new Vector3(2.15f, 0.35f, -1.3f), Quaternion.identity, new Vector3(0.1f, 0.8f, 0.9f));
        accent.AddBox(new Vector3(0, 0.24f, 0.0f), Quaternion.identity, new Vector3(0.5f, 0.06f, 3.0f));
        accent.AddBox(new Vector3(-2.2f, -0.05f, -1.0f), Quaternion.identity, new Vector3(0.5f, 0.16f, 1.2f)); // 翼の先（機体の色）
        accent.AddBox(new Vector3(2.2f, -0.05f, -1.0f), Quaternion.identity, new Vector3(0.5f, 0.16f, 1.2f));
        accentMat = new Material(Mats.Get("ShipAccent"));
        if (spec != null) accentMat.SetColor("_BaseColor", spec.color);
        accent.ToObject("ShipAccent", accentMat, transform);

        var canopy = new MeshBuilder();
        canopy.AddBox(new Vector3(0, 0.32f, 0.9f), Quaternion.Euler(-6f, 0, 0), new Vector3(0.6f, 0.3f, 1.2f));
        canopy.ToObject("Canopy", Mats.Get("GlowCyan"), transform);

        flames = new Transform[2];
        flameBaseScale = new Vector3[2];
        for (int i = 0; i < 2; i++)
        {
            var fm = new MeshBuilder();
            fm.AddBox(new Vector3(0, 0, -0.5f), Quaternion.identity, new Vector3(1f, 1f, 1f));
            var go = fm.ToObject("Flame" + i, Mats.Get("GlowOrange"), transform);
            go.transform.localPosition = new Vector3(i == 0 ? -1.35f : 1.35f, 0.05f, -1.9f);
            flameBaseScale[i] = new Vector3(0.4f, 0.4f, 1f);
            go.transform.localScale = flameBaseScale[i];
            flames[i] = go.transform;
        }
    }
}
