using UnityEngine;

// 機体の操作入力（プレイヤーはタッチ・キーボードから、CPU は AIPilot が入れる）
public struct ShipControl
{
    public float steer, lift;
    public bool boost, brake, fire;
}

public enum WeaponType { Rapid, Heavy }

// 武器の性能
public class WeaponSpec
{
    public string name;
    public float interval;     // 連射の間隔（秒）
    public float damage;       // 1発の威力（的の耐久は3）
    public float energy;       // 1発で使う射撃エネルギー（射撃用ゲージ100、ブーストとは別）
    public float bulletSpeed;
    public float assistCone;   // 照準補正の角度（度）
    public float bulletSize;
    public string material;

    public static readonly WeaponSpec Rapid = new WeaponSpec
    {
        name = "RAPID", interval = 0.1f, damage = 1f, energy = 3.5f,
        bulletSpeed = 520f, assistCone = 11f, bulletSize = 1f, material = "GlowYellow",
    };
    public static readonly WeaponSpec Heavy = new WeaponSpec
    {
        name = "HEAVY", interval = 0.24f, damage = 2.6f, energy = 8.5f,
        bulletSpeed = 450f, assistCone = 8f, bulletSize = 1.9f, material = "GlowOrange",
    };
    public static WeaponSpec Of(WeaponType t) => t == WeaponType.Heavy ? Heavy : Rapid;
}

public enum HullType { NovaA, NovaB, BoltA, BoltB, WispA, WispB, TitanA, TitanB }

// 機体の特性。基準機（NOVA）を100とした割合で決め、遊んで確かめながら調整する。
// 4系統（バランス / スピード / 旋回 / 重装）× 武器の性格 A（連射）/ B（重い一撃）の8種。
public class ShipSpec
{
    public HullType hull;
    public string name;
    public string line;        // 系統
    public int speed;          // 最高速
    public int accel;          // 加速
    public int handling;       // 旋回
    public int armor;          // 装甲（被弾したときの失速の少なさ）
    public WeaponType weapon;
    public Color color;

    public WeaponSpec Weapon => WeaponSpec.Of(weapon);

    static ShipSpec S(HullType hull, string n, string l, int sp, int ac, int ha, int ar, WeaponType w, Color c)
        => new ShipSpec { hull = hull, name = n, line = l, speed = sp, accel = ac, handling = ha, armor = ar, weapon = w, color = c };

    public static readonly ShipSpec[] All =
    {
        //                      最高速 加速 旋回 装甲
        S(HullType.NovaA, "NOVA-A",  "BALANCE", 100, 100, 100, 100, WeaponType.Rapid, new Color(0.97f, 0.13f, 0.09f)),
        S(HullType.NovaB, "NOVA-B",  "BALANCE", 100, 100, 100, 100, WeaponType.Heavy, new Color(0.2f, 0.45f, 1f)),
        S(HullType.BoltA, "BOLT-A",  "SPEED",   106,  94,  92,  90, WeaponType.Rapid, new Color(1f, 0.85f, 0.15f)),
        S(HullType.BoltB, "BOLT-B",  "SPEED",   106,  94,  92,  90, WeaponType.Heavy, new Color(1f, 0.5f, 0.1f)),
        S(HullType.WispA, "WISP-A",  "HANDLING", 96, 106, 116,  92, WeaponType.Rapid, new Color(0.3f, 1f, 0.45f)),
        S(HullType.WispB, "WISP-B",  "HANDLING", 96, 106, 116,  92, WeaponType.Heavy, new Color(0.65f, 1f, 0.2f)),
        S(HullType.TitanA, "TITAN-A", "HEAVY",    98,  92,  90, 125, WeaponType.Rapid, new Color(0.11f, 0.82f, 1f)),
        S(HullType.TitanB, "TITAN-B", "HEAVY",    98,  92,  90, 125, WeaponType.Heavy, new Color(0.85f, 0.3f, 1f)),
    };
}
