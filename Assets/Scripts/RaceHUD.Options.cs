using UnityEngine;

public partial class RaceHUD
{
    const string SensitivityKey = "flight.sensitivity", InvertKey = "flight.invertY";
    static readonly string[] Sensitivities = { "75%", "100%", "125%" };
    int sensitivity;
    bool inverted, controlsTab;

    Rect TabRect(int i) => Box(.329f+.201f*i,.042f,.187f,.101f);
    Rect SensitivityRect(int i) => Box(.414f+.164f*i,.30f,.151f,.111f);
    Rect VerticalRect(int i) => Box(.414f+.246f*i,.553f,.233f,.111f);
    Rect RestoreControlsRect => Box(.58f,.815f,.316f,.117f);

    void HandleOptions()
    {
        if (Hit(TabRect(controlsTab?0:1)) || Input.GetKeyDown(KeyCode.Tab))
        {
            controlsTab = !controlsTab;
            game.Sound.Click();
            return;
        }
        if (controlsTab)
        {
            if (Hit(RestoreControlsRect)) { SetControls(1,false); return; }
            for (int i=0;i<3;i++)
                if (Hit(SensitivityRect(i))) { SetControls(i,inverted); return; }
            for (int i=0;i<2;i++)
                if (Hit(VerticalRect(i))) { SetControls(sensitivity,i==1); return; }
            return;
        }
        for (int i=0;i<SoundFx.Channels.Length;i++)
            for (int k=0;k<=4;k++)
                if (Hit(VolumeRect(i,k))) { game.Sound.SetLevel(i,k); return; }
        for (int i=0;i<SoundFx.Samples.Length;i++)
            if (Hit(SampleRect(i))) { game.Sound.PreviewEffect(i); return; }
        if (Hit(RestoreAudioRect)) game.Sound.RestoreAudio();
    }

    void SetControls(int scale, bool reverse)
    {
        sensitivity=scale;
        inverted=reverse;
        PlayerPrefs.SetInt(SensitivityKey,scale);
        PlayerPrefs.SetInt(InvertKey,reverse?1:0);
        PlayerPrefs.Save();
        game.Sound.Click();
    }

    void DrawOptions()
    {
        if (backdrop!=null) DrawTitleArt();
        Fill(Box(0,0,1,1),Panel);
        Text(Box(.055f,.04f,.26f,.1f),"オプション",.061f,Color.white,true);
        Button(TabRect(0),"音",!controlsTab);
        Button(TabRect(1),"操作",controlsTab);
        Button(BackRect,"もどる");
        if (!controlsTab) { DrawAudio(); return; }

        Text(Box(.07f,.30f,.33f,.111f),"指の動き",.042f,Frost,true);
        for (int i=0;i<3;i++) Button(SensitivityRect(i),Sensitivities[i],sensitivity==i);
        Text(Box(.07f,.425f,.86f,.057f),"数字が大きいほど、少しの動きで大きく曲がれます。",.033f,Color.white);
        Text(Box(.07f,.553f,.33f,.111f),"上下の操作",.042f,Frost,true);
        Button(VerticalRect(0),"そのまま",!inverted);
        Button(VerticalRect(1),"上下を逆に",inverted);
        Text(Box(.07f,.678f,.86f,.057f),inverted ? "下へ動かすと上がります。キーボードはＳキー。" : "上へ動かすと上がります。キーボードはＷキー。",.033f,Color.white);
        Button(RestoreControlsRect,"操作を元に戻す");
    }
}
