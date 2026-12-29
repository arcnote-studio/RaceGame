using UnityEngine;

// 機体の操作入力（プレイヤーは画面操作から、CPU は AIPilot が入れる）
public struct ShipControl
{
    public float steer, lift;
    public bool boost, barrier, fire;
}

internal enum ImpactKind { Projectile, Missile, Beam }

// 装備名と表示値を選択画面・プレイヤー・CPUで共有。音のキーは既存の機体別素材を維持。
public sealed class WeaponSpec
{
    public readonly string name, label, sound, material;
    public readonly float interval, damage, energy, bulletSpeed, assistCone, assistRange, bulletSize;
    public bool Missile => this==Long || this==Wide;
    internal ImpactKind HitKind => Missile ? ImpactKind.Missile : this==Beam ? ImpactKind.Beam : ImpactKind.Projectile;
    public bool ImpactSpray => this==Rapid || this==Beam || this==Spread || this==Surge;
    public readonly int Pellets;
    public const float Delay=.12f;
    // 旧ビーム1周期分の威力と消費を、照射した時間に比例させる。
    public float PowerPerSecond => damage / interval;
    public float EnergyPerSecond => energy / interval;

    WeaponSpec(string name, string label, string sound, float seconds, float power, float cost,
               float speed, float cone, float range, float size, int pellets=1)
    {
        this.name=name;
        this.label=label;
        this.sound=sound;
        interval=seconds;
        Pellets=pellets;
        damage=power*pellets;
        energy=cost;
        bulletSpeed=speed;
        assistCone=cone;
        assistRange=range;
        bulletSize=size;
        material=size>=1.4f ? "GlowOrange" : "GlowYellow";
    }

    // 威力は1発分、消費は1射分。ミサイル編隊はまとめて1発とする。
    public static readonly WeaponSpec Rapid = new("BLASTER", "機関銃", "RAPID", .05f,.5f,1.75f,520,11,750,1f);
    public static readonly WeaponSpec Long = new("LANCE", "長距離ミサイル", "PULSE", .64f,3f,17.6f,0,7,750,1f);
    public static readonly WeaponSpec Wide = new("SWARM", "広角ミサイル", "HEAVY", .72f,2f,11f,0,22,460,1f);
    public static readonly WeaponSpec Spread = new("SPREAD", "拡散弾", "WIDE", .34f,.65f,10f,510,13,450,.92f,pellets:9);
    public static readonly WeaponSpec Heavy = new("CANNON", "爆発弾", "FLUX", .67f,4.2f,14f,695,8,630,2.4f);
    public static readonly WeaponSpec Beam = new("BEAM", "ビーム", "ECHO", .43f,2.875f,9f,0,12,560,1f);
    public static readonly WeaponSpec Rail = new("RAIL", "レール砲", "FOCUS", .52f,3.6f,12f,0,8,1000,1f);
    public static readonly WeaponSpec Surge = new("SURGE", "高威力弾", "SURGE", .32f,3f,12f,410,11,600,2f);
}

public enum HullType { NovaA, NovaB, BoltA, BoltB, WispA, WispB, TitanA, TitanB }

public sealed class ShipSpec
{
    public readonly HullType hull;
    public readonly string name, role, traits;
    // 基準機を12 km/h引き上げ、機体間の速度比とブースト倍率を保つ。
    internal const float BaseMax = 155f * Track.Pace + 12f / 3.6f;
    internal const float BaseBoostMax = BaseMax * (225f / 155f);
    public readonly float maxSpeed, boostMaxSpeed;
    // NOVA-A を 100 とした指数。装甲は被弾時の失速を抑え、容量はブーストの持続時間に効く。
    public readonly int speed, accel, handling, armor, capacity;
    public readonly WeaponSpec Weapon;
    public readonly Color color;

    ShipSpec(HullType hull, string name, string role, string traits, int sp, int ac, int ha, int ar, int energy, WeaponSpec weapon, Color c)
    {
        this.hull = hull;
        this.name = name;
        this.role = role;
        this.traits = traits;
        speed = sp;
        maxSpeed = BaseMax * (speed / 100f);
        boostMaxSpeed = BaseBoostMax * (speed / 100f);
        accel = ac;
        handling = ha;
        armor = ar;
        capacity = energy;
        Weapon = weapon;
        color = c;
    }

    public static readonly ShipSpec[] All =
    {
        new(HullType.NovaA, "NOVA-A", "万能型", "バランス重視",
            100, 100, 100, 100, 100, WeaponSpec.Rapid, new Color(.97f, .13f, .09f)),
        new(HullType.NovaB, "NOVA-B", "加速型", "高加速・短時間ブースト",
            100, 116, 96, 106, 91, WeaponSpec.Wide, new Color(.2f, .45f, 1f)),
        new(HullType.BoltA, "BOLT-A", "狙撃型", "長射程・軽装甲",
            100, 94, 92, 85, 84, WeaponSpec.Long, new Color(1f, .85f, .15f)),
        new(HullType.BoltB, "BOLT-B", "高速型", "最高速重視・軽装甲",
            104, 99, 93, 88, 98, WeaponSpec.Rail, new Color(1f, .5f, .1f)),
        new(HullType.WispA, "WISP-A", "旋回型", "軽快な旋回・高加速",
            101, 106, 118, 92, 96, WeaponSpec.Spread, new Color(.3f, 1f, .45f)),
        new(HullType.WispB, "WISP-B", "持続型", "長時間ブースト・軽装甲",
            102, 96, 108, 87, 130, WeaponSpec.Beam, new Color(.65f, 1f, .2f)),
        new(HullType.TitanA, "TITAN-A", "重装型", "高耐久・旋回は重め",
            100, 92, 90, 125, 112, WeaponSpec.Heavy, new Color(.11f, .82f, 1f)),
        new(HullType.TitanB, "TITAN-B", "重装型", "高耐久・加速は控えめ",
            100, 89, 94, 114, 103, WeaponSpec.Surge, new Color(.85f, .3f, 1f)),
    };
}
