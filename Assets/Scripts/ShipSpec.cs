using UnityEngine;

// 機体の操作入力（プレイヤーはタッチ・キーボードから、CPU は AIPilot が入れる）
public struct ShipControl
{
    public float steer, lift;
    public bool boost, brake, fire;
}

// 仮のゲーム内装備。表示とレース処理の両方から参照する。
public sealed class WeaponSpec
{
    public readonly string name, material;
    public readonly float interval, damage, energy, bulletSpeed, assistCone, assistRange, bulletSize;

    WeaponSpec(string name, float seconds, float power, float cost, float speed, float cone, float range, float size)
    {
        this.name = name;
        interval = seconds;
        damage = power;
        energy = cost;
        bulletSpeed = speed;
        assistCone = cone;
        assistRange = range;
        bulletSize = size;
        material = size >= 1.4f ? "GlowOrange" : "GlowYellow";
    }

    //                                  間隔  威力  消費  弾速  補正角 距離 太さ
    public static readonly WeaponSpec Rapid = new("RAPID", .1f, 1f, 3.5f, 520, 11, 750, 1f);
    public static readonly WeaponSpec Heavy = new("HEAVY", .24f, 2.6f, 8.5f, 450, 8, 630, 1.9f);
    public static readonly WeaponSpec Pulse = new("PULSE", .083f, .8f, 3f, 530, 9, 700, .88f);
    public static readonly WeaponSpec Focus = new("FOCUS", .17f, 1.6f, 6f, 645, 7, 865, 1.4f);
    public static readonly WeaponSpec Wide = new("WIDE", .12f, 1f, 4.3f, 465, 16, 510, 1.1f);
    public static readonly WeaponSpec Echo = new("ECHO", .145f, 1.25f, 3.7f, 495, 12, 620, 1.2f);
    public static readonly WeaponSpec Flux = new("FLUX", .19f, 1.8f, 6.1f, 480, 13, 575, 1.5f);
    public static readonly WeaponSpec Surge = new("SURGE", .32f, 3f, 12f, 410, 7, 525, 2f);
}

public enum HullType { NovaA, NovaB, BoltA, BoltB, WispA, WispB, TitanA, TitanB }

public sealed class ShipSpec
{
    public readonly HullType hull;
    public readonly string name, line, tip;
    // NOVA-A を 100 とした指数。装甲は被弾時の失速を抑え、容量はブーストの持続時間に効く。
    public readonly int speed, accel, handling, armor, capacity;
    public readonly WeaponSpec Weapon;
    public readonly Color color;

    ShipSpec(HullType hull, string name, string role, string tip, int sp, int ac, int ha, int ar, int energy, WeaponSpec weapon, Color c)
    {
        this.hull = hull;
        this.name = name;
        line = role;
        this.tip = tip;
        speed = sp;
        accel = ac;
        handling = ha;
        armor = ar;
        capacity = energy;
        Weapon = weapon;
        color = c;
    }

    public static readonly ShipSpec[] All =
    {
        new(HullType.NovaA, "NOVA-A", "BALANCED", "Steady handling for a first flight",
            100, 100, 100, 100, 100, WeaponSpec.Rapid, new Color(.97f, .13f, .09f)),
        new(HullType.NovaB, "NOVA-B", "PURSUIT", "Quick recovery after a hit",
            99, 116, 96, 106, 91, WeaponSpec.Heavy, new Color(.2f, .45f, 1f)),
        new(HullType.BoltA, "BOLT-A", "SPRINTER", "Fastest on straights, short boost",
            106, 94, 92, 90, 84, WeaponSpec.Pulse, new Color(1f, .85f, .15f)),
        new(HullType.BoltB, "BOLT-B", "PRECISION", "Long reach with narrow aim assist",
            104, 99, 93, 88, 98, WeaponSpec.Focus, new Color(1f, .5f, .1f)),
        new(HullType.WispA, "WISP-A", "AGILITY", "Tight turns and wide aim assist",
            96, 106, 118, 92, 96, WeaponSpec.Wide, new Color(.3f, 1f, .45f)),
        new(HullType.WispB, "WISP-B", "ENDURANCE", "Longest boost, low impact shots",
            97, 96, 108, 87, 130, WeaponSpec.Echo, new Color(.65f, 1f, .2f)),
        new(HullType.TitanA, "TITAN-A", "FORTRESS", "Least speed lost when hit",
            98, 92, 90, 125, 112, WeaponSpec.Flux, new Color(.11f, .82f, 1f)),
        new(HullType.TitanB, "TITAN-B", "POWER", "One hit per target, slow reload",
            99, 89, 94, 114, 103, WeaponSpec.Surge, new Color(.85f, .3f, 1f)),
    };
}
