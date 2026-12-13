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
    public readonly string name, description, sound, material;
    public readonly float interval, damage, energy, bulletSpeed, assistCone, assistRange, bulletSize;
    public bool Missile => this==Long || this==Wide;
    public int Pellets => this==Spread ? 5 : 1;
    public const float BeamDuration=.30f, Delay=.12f;

    WeaponSpec(string name, string description, string sound, float seconds, float power, float cost,
               float speed, float cone, float range, float size)
    {
        this.name=name;
        this.description=description;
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
    public static readonly WeaponSpec Rapid = new("BLASTER", "Sustained rapid fire", "RAPID", .10f,1f,3.5f,520,11,750,1f);
    public static readonly WeaponSpec Long = new("LANCE", "Long-range missiles / narrow lock", "PULSE", .64f,3f,16f,0,7,850,1f);
    public static readonly WeaponSpec Wide = new("SWARM", "Wide-lock missiles / slow volleys", "HEAVY", .72f,2f,11f,0,22,460,1f);
    public static readonly WeaponSpec Spread = new("SPREAD", "Five shots fan out at close range", "WIDE", .34f,3.25f,10f,510,13,450,.92f);
    public static readonly WeaponSpec Heavy = new("CANNON", "Brief delay, then a splash blast", "FLUX", .67f,4.2f,14f,695,8,630,2.4f);
    public static readonly WeaponSpec Beam = new("BEAM", "Hold on target for the full 0.3 s", "ECHO", .43f,2.5f,9f,0,9,480,1f);
    public static readonly WeaponSpec Rail = new("RAIL", "Pierces targets / manual aim", "FOCUS", .52f,3.6f,12f,0,1.5f,865,1f);
    public static readonly WeaponSpec Surge = new("SURGE", "Single heavy shot", "SURGE", .32f,3f,12f,410,7,525,2f);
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
            99, 116, 96, 106, 91, WeaponSpec.Wide, new Color(.2f, .45f, 1f)),
        new(HullType.BoltA, "BOLT-A", "SPRINTER", "Fastest on straights, short boost",
            106, 94, 92, 90, 84, WeaponSpec.Long, new Color(1f, .85f, .15f)),
        new(HullType.BoltB, "BOLT-B", "PRECISION", "Long reach with narrow aim assist",
            104, 99, 93, 88, 98, WeaponSpec.Rail, new Color(1f, .5f, .1f)),
        new(HullType.WispA, "WISP-A", "AGILITY", "Tight turns and close-range fire",
            96, 106, 118, 92, 96, WeaponSpec.Spread, new Color(.3f, 1f, .45f)),
        new(HullType.WispB, "WISP-B", "ENDURANCE", "Longest boost, steady tracking",
            97, 96, 108, 87, 130, WeaponSpec.Beam, new Color(.65f, 1f, .2f)),
        new(HullType.TitanA, "TITAN-A", "FORTRESS", "Heavy armor, heavy blast",
            98, 92, 90, 125, 112, WeaponSpec.Heavy, new Color(.11f, .82f, 1f)),
        new(HullType.TitanB, "TITAN-B", "POWER", "One hit per target, slow reload",
            99, 89, 94, 114, 103, WeaponSpec.Surge, new Color(.85f, .3f, 1f)),
    };
}
