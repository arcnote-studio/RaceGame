using UnityEngine;

// 機体。コースの空間の中を、左右だけでなく上下にも自由に飛ぶ。
// 位置は「コース上の距離 Progress」「左右のずれ X」「上下のずれ Y」で管理する。
//
// 操作の考え方（わかりやすさ優先）:
// ・前へはコースに沿って自動で進む。速さはアクセル（常時）・ブースト・ブレーキで決まる。
// ・スティックを倒した方向へ、倒した量に比例した速さで横・縦に動く。離せばすぐ止まる（勝手に流れない）。
// ・ブレーキは押している間かならず減速する。ブーストはエネルギーがあればかならず加速する（ブレーキより優先）。
// ・チューブの中では、壁の近くにいると磁力で壁に張り付き、左右で筒を一周（天井まで）回れる。
//   「上」は筒の中心の向きになり、上を押すと壁から離れる。チューブを出ると向きは元に戻る。
public class HoverShip : MonoBehaviour
{
    [Header("速度 (m/s)  ※ 1 m/s = 3.6 km/h")]
    public float maxSpeed = 155f;       // 通常の最高速 ≒ 558 km/h
    public float boostMaxSpeed = 225f;  // ブースト中の最高速 ≒ 810 km/h
    public float accelRate = 0.45f;
    public float brakePower = 150f;     // ブレーキの強さ（m/s を1秒で減らす量）

    [Header("操縦（横・縦に動く速さ）")]
    public float lateralSpeed = 60f;    // スティックを横いっぱいに倒したときの横の速さ
    public float verticalSpeed = 48f;   // 縦いっぱいに倒したときの縦の速さ
    public float response = 7f;         // スティックに反応する速さ（大きいほどキビキビ）

    [Header("ドリフト（ブレーキ＋左右いっぱい）")]
    public float driftSideBonus = 1.6f; // ドリフト中は横に速く動ける
    public float driftBrakeScale = 0.35f; // ドリフト中の減速はブレーキの35%
    public float driftRegenBonus = 2.5f;
    public float driftExitBoost = 10f;

    [Header("エネルギー（ブーストとメイン砲で共有）")]
    public float maxEnergy = 100f;
    public float boostDrain = 30f;
    public float regen = 12f;
    public float regenDelay = 0.6f;

    [Header("チューブ（磁力で壁に張り付く）")]
    public float magnetStart = 0.5f;   // 中心からこの割合より外に出ると壁に引き寄せられる
    public float magnetPull = 140f;    // 引き寄せる強さ
    public float rideGap = 1.2f;       // 壁から機体までのすき間（m）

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
    const float BaseMax = 155f, BaseBoostMax = 225f, BaseAccel = 0.45f, BaseLateral = 60f, BaseVertical = 48f, BaseResponse = 7f;
    const float SlipBonus = 0.08f;   // スリップストリーム中は最高速が8%上がる
    const float HitSlow = 2.2f;      // 被弾1ダメージあたりの失速（m/s、装甲100のとき）

    public float Progress { get; private set; }
    public float X { get; private set; }
    public float Y { get; private set; }
    public float Yaw { get; private set; }     // 進む向きの左右の傾き（見た目・照準用）
    public float Pitch { get; private set; }   // 進む向きの上下の傾き（見た目・照準用）
    public float Speed { get; private set; }   // 前へ進む速さ
    public float Energy { get; private set; }
    public bool Boosting { get; private set; }
    public bool BoostDenied { get; private set; }  // ブーストを押したがエネルギー切れ
    public float SteerVisual { get; private set; }
    public float Impact { get; private set; }
    public float KmH => Speed * 3.6f;
    public bool Drifting { get; private set; }
    public float DriftAngle { get; private set; }
    public bool Braking { get; private set; }
    public int WallHits { get; private set; }
    public int DriftBoosts { get; private set; }
    public float hoverHeight => 0f;

    public Vector3 MoveDir { get; private set; } = Vector3.forward;
    public Vector3 Velocity => MoveDir * Speed;
    public float TubeAmount { get; private set; }   // 1ならチューブの中
    public Vector3 ShipUp { get; private set; } = Vector3.up;
    // 操縦の基準の傾き（ラジアン）。開けた区間では0。チューブで壁に張り付くと張り付いた位置に合わせて回る。
    public float ControlRoll { get; private set; }
    public bool OnWall { get; private set; }

    Vector2 vel;            // 横・縦の動き（コースの左右・上下の成分, m/s）
    float regenWait;
    float driftDir, driftTime;
    float pitchVisual;
    Material accentMat;
    Transform[] flames;
    Vector3[] flameBaseScale;

    public void ApplySpec(ShipSpec s)
    {
        spec = s;
        float sp = s.speed / 100f, ac = s.accel / 100f, ha = s.handling / 100f;
        maxSpeed = BaseMax * sp;
        boostMaxSpeed = BaseBoostMax * sp;
        accelRate = BaseAccel * ac;
        lateralSpeed = BaseLateral * ha;
        verticalSpeed = BaseVertical * ha;
        response = BaseResponse * ha;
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

    public void Init(Track t, float startProgress, float startX = 0f)
    {
        track = t;
        Progress = startProgress;
        X = startX;
        Y = -40f; // スタートの門の中から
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

    // 操縦の基準（傾き込み）での右と上を、コースの左右・上下の成分で返す
    static Vector2 RightOf(float roll) => new Vector2(Mathf.Cos(roll), Mathf.Sin(roll));
    static Vector2 UpOf(float roll) => new Vector2(-Mathf.Sin(roll), Mathf.Cos(roll));
    public Vector2 ControlRight => RightOf(ControlRoll);
    public Vector2 ControlUp => UpOf(ControlRoll);

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        if (usePlayerInput)
        {
            input.steer = ShipInput.Steer; input.lift = ShipInput.Lift;
            input.boost = ShipInput.Boost; input.brake = ShipInput.Brake; input.fire = ShipInput.Fire;
        }
        HitFlash = Mathf.MoveTowards(HitFlash, 0f, dt * 4f);
        Impact = Mathf.MoveTowards(Impact, 0f, dt * 3f);
        float steer = controlEnabled ? Mathf.Clamp(input.steer, -1f, 1f) : 0f;
        float lift = controlEnabled ? Mathf.Clamp(input.lift, -1f, 1f) : 0f;
        bool wantBoost = controlEnabled && input.boost;
        bool brake = controlEnabled && input.brake;

        // --- エネルギーとブースト（エネルギーが少しでもあれば必ず発動） ---
        if (wantBoost && Energy > 1f) Boosting = true;
        else if (!wantBoost || Energy <= 0f) Boosting = false;
        BoostDenied = wantBoost && !Boosting;
        if (Boosting) brake = false; // ブーストはブレーキより優先

        // --- ドリフト（ブレーキ＋左右いっぱい） ---
        if (!Drifting && brake && Mathf.Abs(steer) > 0.6f && Speed > 60f)
        {
            Drifting = true;
            driftDir = Mathf.Sign(steer);
            driftTime = 0f;
        }
        if (Drifting && (!brake || Mathf.Abs(steer) < 0.3f || Speed < 40f))
        {
            Drifting = false;
            if (driftTime > 0.8f && !brake) { Speed += driftExitBoost; DriftBoosts++; }
        }
        if (Drifting) driftTime += dt;
        Braking = brake && !Drifting;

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

        // --- 前へ進む速さ ---
        if (brake) Speed = Mathf.Max(0f, Speed - brakePower * (Drifting ? driftBrakeScale : 1f) * dt);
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

        // --- 横・縦の動き: スティックの向きと量で決まる。離すとすぐ止まる ---
        TubeAmount = track.TubeAmount(Progress);
        bool inTube = TubeAmount > 0.98f;
        Vector2 rc = RightOf(ControlRoll), uc = UpOf(ControlRoll);
        float side = lateralSpeed * (Drifting ? driftSideBonus : 1f);
        // 止まっているときは横にも動きにくい（その場で横滑りしないように）
        float moveScale = Mathf.Clamp01(Speed / 60f) * 0.7f + 0.3f;
        Vector2 want = (rc * steer * side + uc * lift * verticalSpeed) * moveScale;
        vel = Vector2.Lerp(vel, want, 1f - Mathf.Exp(-response * dt));

        // チューブ: 壁の近くにいると磁力で壁へ（上=中心向きを押している間は引き寄せない）
        float rideR = Track.TubeR - rideGap;
        Vector2 pos = new Vector2(X, Y);
        float radial = pos.magnitude;
        if (inTube && lift < 0.3f && radial > 0.01f)
        {
            float m = Mathf.InverseLerp(rideR * magnetStart, rideR * 0.8f, radial);
            if (m > 0f) vel += pos / radial * magnetPull * m * dt;
        }

        pos += vel * dt;
        Progress += Speed * dt;

        // --- チューブの壁に張り付く ---
        TubeAmount = track.TubeAmount(Progress);
        inTube = TubeAmount > 0.98f;
        radial = pos.magnitude;
        OnWall = false;
        if (inTube && radial >= rideR)
        {
            Vector2 n = pos / radial;
            pos = n * rideR;
            OnWall = true;
            float o = Vector2.Dot(vel, n);
            if (o > 0f) vel -= n * o; // 壁に向かう動きは止め、壁に沿った動きは残す
        }

        // --- 操縦の基準の向き: チューブの壁では張り付いた位置に合わせる（天井なら逆さま）、外では水平に戻す ---
        if (inTube)
        {
            float wallness = Mathf.InverseLerp(rideR * 0.45f, rideR * 0.9f, radial);
            if (wallness > 0f)
            {
                float targetRoll = Mathf.Atan2(pos.x, -pos.y); // 真下=0、右の壁=+90度、天井=180度
                ControlRoll = Mathf.LerpAngle(ControlRoll * Mathf.Rad2Deg, targetRoll * Mathf.Rad2Deg, 1f - Mathf.Exp(-14f * wallness * dt)) * Mathf.Deg2Rad;
            }
        }
        else
        {
            ControlRoll = Mathf.LerpAngle(ControlRoll * Mathf.Rad2Deg, 0f, 1f - Mathf.Exp(-2.5f * dt)) * Mathf.Deg2Rad;
        }

        // --- 飛べる範囲の外側（見えない壁）: 内側に戻し、外向きの動きだけ消す。減速はしない ---
        Vector2 bd = track.Bounds2D(Progress);
        float pw = track.BoundsPower(Progress);
        float q = Track.BoundsRatio(pos, bd, pw);
        if (q > 1f)
        {
            pos /= q;
            Vector2 n = Track.BoundsNormal(pos, bd, pw);
            float o = Vector2.Dot(vel, n);
            if (o > 0f)
            {
                if (o > 35f) { WallHits++; Impact = Mathf.Clamp01(o / 80f); }
                vel -= n * o;
            }
        }
        X = pos.x; Y = pos.y;

        // --- 見た目と照準のための向き ---
        rc = RightOf(ControlRoll); uc = UpOf(ControlRoll);
        float fwd = Mathf.Max(Speed, 25f);
        Yaw = Mathf.Atan2(Vector2.Dot(vel, rc), fwd);
        Pitch = Mathf.Atan2(Vector2.Dot(vel, uc), fwd);
        float targetDrift = Drifting ? driftDir * 0.55f : 0f;
        DriftAngle = Mathf.Lerp(DriftAngle, targetDrift, 1f - Mathf.Exp(-(Drifting ? 6f : 4f) * dt));
        SteerVisual = Mathf.Lerp(SteerVisual, steer, 1f - Mathf.Exp(-8f * dt));
        pitchVisual = Mathf.Lerp(pitchVisual, lift, 1f - Mathf.Exp(-6f * dt));
        UpdateTransform();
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
