using UnityEngine;

// 機体の操作入力（プレイヤーはタッチ・キーボードから、CPU は AIPilot が入れる）
public struct ShipControl
{
    public float steer, lift;
    public bool boost, brake, fire;
}

// 装備名と表示値を選択画面・プレイヤー・CPUで共有。音のキーは既存の機体別素材を維持。
public sealed class WeaponSpec
{
    public readonly string name, label, sound, material;
    public readonly float interval, damage, energy, bulletSpeed, assistCone, assistRange, bulletSize;
    public bool Missile => this==Long || this==Wide;
    public bool ImpactSpray => this==Rapid || this==Beam || this==Spread || this==Surge;
    public int Pellets => this==Spread ? 5 : 1;
    public const float Delay=.12f;
    // 旧ビーム1周期分の威力と消費を、照射した時間に比例させる。
    public float PowerPerSecond => damage / interval;
    public float EnergyPerSecond => energy / interval;

    WeaponSpec(string name, string label, string sound, float seconds, float power, float cost,
               float speed, float cone, float range, float size)
    {
        this.name=name;
        this.label=label;
        this.sound=sound;
        interval=seconds;
        damage=power;
        energy=cost;
        bulletSpeed=speed;
        assistCone=cone;
        assistRange=range;
        bulletSize=size;
        material=size>=1.4f ? "GlowOrange" : "GlowYellow";
    }

    // 威力・消費は1回分。ミサイルの編隊は1回の命中、拡散弾は5個で表記の威力になる。
    public static readonly WeaponSpec Rapid = new("BLASTER", "機関銃", "RAPID", .05f,.5f,1.75f,520,11,750,1f);
    public static readonly WeaponSpec Long = new("LANCE", "長距離ミサイル", "PULSE", .64f,3f,17.6f,0,7,750,1f);
    public static readonly WeaponSpec Wide = new("SWARM", "広角ミサイル", "HEAVY", .72f,2f,11f,0,22,460,1f);
    public static readonly WeaponSpec Spread = new("SPREAD", "拡散弾", "WIDE", .34f,3.25f,10f,510,13,450,.92f);
    public static readonly WeaponSpec Heavy = new("CANNON", "爆発弾", "FLUX", .67f,4.2f,14f,695,8,630,2.4f);
    public static readonly WeaponSpec Beam = new("BEAM", "ビーム", "ECHO", .43f,2.5f,9f,0,3,480,1f);
    public static readonly WeaponSpec Rail = new("RAIL", "レール砲", "FOCUS", .52f,3.6f,12f,0,1.5f,865,1f);
    public static readonly WeaponSpec Surge = new("SURGE", "高威力弾", "SURGE", .32f,3f,12f,410,7,525,2f);
}

public enum HullType { NovaA, NovaB, BoltA, BoltB, WispA, WispB, TitanA, TitanB }

public sealed class ShipSpec
{
    public readonly HullType hull;
    public readonly string name, role, traits;
    internal const float BaseMax = 155f * Track.Pace, BaseBoostMax = 225f * Track.Pace;
    public readonly float maxSpeed, boostMaxSpeed;
    // NOVA-A を 100 とした指数。装甲は被弾時の失速を抑え、容量はブーストの持続時間に効く。
    public readonly int speed, accel, handling, armor, capacity;
    public readonly WeaponSpec Weapon;
    public readonly Color color;

    ShipSpec(HullType hull, string name, string role, string traits, int sp, int ac, int ha, int ar, int energy, WeaponSpec weapon, Color c,
             int normalOffsetKmh = 0)
    {
        this.hull = hull;
        this.name = name;
        this.role = role;
        this.traits = traits;
        // 通常最高速だけをkm/h単位で微調整。表示用の指数は調整後の速度から求める。
        maxSpeed = BaseMax * (sp / 100f) + normalOffsetKmh / 3.6f;
        boostMaxSpeed = BaseBoostMax * (sp / 100f);
        speed = Mathf.RoundToInt(100f * maxSpeed / BaseMax);
        accel = ac;
        handling = ha;
        armor = ar;
        capacity = energy;
        Weapon = weapon;
        color = c;
    }

    public static readonly ShipSpec[] All =
    {
        new(HullType.NovaA, "NOVA-A", "万能型", "速さ・加速・旋回　標準",
            100, 100, 100, 100, 100, WeaponSpec.Rapid, new Color(.97f, .13f, .09f)),
        new(HullType.NovaB, "NOVA-B", "加速型", "加速1位　／　ブースト短め",
            100, 116, 96, 106, 91, WeaponSpec.Wide, new Color(.2f, .45f, 1f)),
        new(HullType.BoltA, "BOLT-A", "直線型", "最高速2位　／　ブースト最短",
            104, 94, 92, 90, 84, WeaponSpec.Long, new Color(1f, .85f, .15f), normalOffsetKmh: -5),
        new(HullType.BoltB, "BOLT-B", "高速型", "最高速1位　／　耐久低め",
            104, 99, 93, 88, 98, WeaponSpec.Rail, new Color(1f, .5f, .1f)),
        new(HullType.WispA, "WISP-A", "旋回型", "旋回1位　／　最高速低め",
            98, 106, 118, 92, 96, WeaponSpec.Spread, new Color(.3f, 1f, .45f)),
        new(HullType.WispB, "WISP-B", "持続型", "ブースト最長　／　耐久8位",
            98, 96, 108, 87, 130, WeaponSpec.Beam, new Color(.65f, 1f, .2f)),
        new(HullType.TitanA, "TITAN-A", "重装型", "耐久1位　／　旋回8位",
            98, 92, 90, 125, 112, WeaponSpec.Heavy, new Color(.11f, .82f, 1f)),
        new(HullType.TitanB, "TITAN-B", "重装型", "耐久2位　／　加速8位",
            100, 89, 94, 114, 103, WeaponSpec.Surge, new Color(.85f, .3f, 1f)),
    };
}
