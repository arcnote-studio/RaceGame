using UnityEngine;

public partial class RaceHUD
{
    // 装備名と数値は選択中の機体から取得。ミサイルの軌跡の本数は命中数に含めない。
    static string WeaponFeature(WeaponSpec gun)
    {
        if (gun.Missile) return $"ロック {gun.assistRange:0} m";
        if (gun==WeaponSpec.Rail) return "直線貫通";
        if (gun==WeaponSpec.Spread) return $"{gun.Pellets}発同時";
        if (gun==WeaponSpec.Beam) return "長押しで連続照射";
        if (gun==WeaponSpec.Heavy) return $"範囲攻撃・発射まで{WeaponSpec.Delay:0.##}秒";
        return $"毎秒{1f/gun.interval:0.#}発";
    }

    static string TargetHits(WeaponSpec gun)
    {
        int count=Mathf.CeilToInt(TargetField.MaxHp/(gun.damage/gun.Pellets));
        if (gun==WeaponSpec.Beam) return $"約{TargetField.MaxHp/gun.PowerPerSecond:0.00}秒";
        if (gun.Missile) return count+"回命中";
        return count+"発命中";
    }

    // 的の耐久と同じ固定の単位を使う。拡散弾は全弾、ビームは1秒間の合計。
    static int PowerIndex(float power) => Mathf.RoundToInt(100f*power);

    // 和文を含む行は記号・数値も同じ書体にしてベースラインを揃える。
    // 単独の英数字、速度やタイムには数字幅が揃った Oxanium を使う。
    Font japaneseFont, timingFont;

    static bool Japanese(string value)
    {
        foreach(char c in value) if(c>0xff) return true;
        return false;
    }

    void Caption(Rect area,string text,float size,Color color)
        => Label(area,text,size*Fit,TextAnchor.MiddleLeft,color,false,true);
}
