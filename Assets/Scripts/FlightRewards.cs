using UnityEngine;

// 解放済みの情報は実績から復元し、選んだ色と声だけを保存する。
internal static class FlightRewards
{
    internal readonly struct Choice
    {
        public readonly string name, prefix;
        public readonly int required;
        public Choice(string name,int required=0,string prefix="")
        {
            this.name=name;
            this.required=required;
            this.prefix=prefix;
        }
        public bool Available => FlightLog.EarnedCount>=required || FlightLog.Unlocked>=required;
    }

    internal static readonly Choice[] Paints = { new("標準"), new("ナイト",10), new("フレア",30), new("クラウン",FlightLog.Awards.Length) };
    internal static readonly Choice[] Voices = { new("標準"), new("男性",20,"Male"), new("ポップ",40,"Pop") };
    const string VoiceKey="flight.announcer";
    static string PaintKey(HullType hull) => "flight.paint."+(int)hull;

    static int Selected(string key, Choice[] choices)
    {
        int i=PlayerPrefs.GetInt(key,0);
        return i>=0 && i<choices.Length && choices[i].Available ? i : 0;
    }
    static bool Choose(string key,Choice[] choices,int i)
    {
        if (i<0 || i>=choices.Length || !choices[i].Available) return false;
        if (Selected(key,choices)==i) return false;
        PlayerPrefs.SetInt(key,i);
        PlayerPrefs.Save();
        return true;
    }

    internal static int Paint(HullType hull) => Selected(PaintKey(hull),Paints);
    internal static bool ChoosePaint(HullType hull,int i) => Choose(PaintKey(hull),Paints,i);
    internal static int Voice => Selected(VoiceKey,Voices);
    internal static bool ChooseVoice(int i) => Choose(VoiceKey,Voices,i);

    internal static string Progress(int before)
    {
        int next=int.MaxValue, unlocked=0;
        string reward="", latest="";
        void Check(Choice choice,string kind)
        {
            if (!choice.Available && choice.required<next)
            {
                next=choice.required;
                reward=kind+"・"+choice.name;
            }
            if (choice.Available && choice.required>System.Math.Max(before,FlightLog.Unlocked))
            {
                latest=kind+"・"+choice.name;
                unlocked++;
            }
        }
        for(int i=1;i<Paints.Length;i++) Check(Paints[i],"機体色");
        for(int i=1;i<Voices.Length;i++) Check(Voices[i],"ボイス");
        if (unlocked>1) return $"特典を{unlocked}つ解放";
        if (unlocked==1) return latest+" 解放";
        return next==int.MaxValue ? "全特典を解放" : $"あと{next-FlightLog.EarnedCount}個で {reward}";
    }
}
