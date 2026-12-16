using UnityEngine;

public partial class RaceHUD
{
    const string SensitivityKey = "flight.sensitivity", InvertKey = "flight.invertY";
    static readonly string[] Sensitivities = { "75%", "100%", "125%" };
    int sensitivity;
    bool inverted;
    int optionTab, demoGroup;

    Rect TabRect(int i) => Box(.308f+.166f*i,.042f,.151f,.101f);
    Rect SensitivityRect(int i) => Box(.414f+.164f*i,.30f,.151f,.111f);
    Rect VerticalRect(int i) => Box(.414f+.246f*i,.553f,.233f,.111f);
    Rect RestoreControlsRect => Box(.58f,.815f,.316f,.117f);

    void HandleOptions()
    {
        int next = Input.GetKeyDown(KeyCode.Tab) ? (optionTab+1)%3 : optionTab;
        for (int i=0;i<3;i++) if (Hit(TabRect(i))) next=i;
        if (optionTab==0 && Hit(OpenDemosRect)) next=2;
        if (next!=optionTab)
        {
            optionTab=next;
            game.Sound.Click();
            return;
        }
        if (optionTab==2)
        {
            for(int i=0;i<SoundFx.Groups.Length;i++)
                if(Hit(GroupRect(i))) { demoGroup=i; game.Sound.StopSample(); return; }
            var cues=game.Sound.Demos[demoGroup];
            for(int i=0;i<cues.Length;i++)
                if(Hit(DemoRect(i,cues.Length))) { game.Sound.PreviewEffect(demoGroup,i); return; }
            if(Hit(StopRect)) game.Sound.StopSample();
            return;
        }
        if (optionTab==1)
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

    Rect GroupRect(int i) => Box(.055f+.18f*i,.207f,.17f,.113f);
    Rect StopRect => Box(.742f,.826f,.202f,.112f);
    Rect DemoRect(int i,int count)
    {
        int cols = TallMenu ? 2 : (count+1)/2;
        float pitch=.9f/cols, step=TallMenu?.109f:.202f;
        return Box(.055f+(i%cols)*pitch,.362f+(i/cols)*step,pitch-.011f,step-.018f);
    }

    void DrawDemos()
    {
        var audio=game.Sound;
        for(int i=0;i<SoundFx.Groups.Length;i++)
            Button(GroupRect(i),SoundFx.Groups[i],demoGroup==i,.041f);
        var cues=audio.Demos[demoGroup];
        for(int i=0;i<cues.Length;i++)
        {
            Rect r=DemoRect(i,cues.Length);
            bool active=audio.PlayingDemo==i;
            if(demoGroup!=1) Button(r,cues[i].label,active,.045f);
            else
            {
                var spec=ShipSpec.All[i];
                bool focus=active || (menuHeld && r.Contains(menuOrigin));
                MenuBar(r,focus?Highlight:Tint,spec.color,focus);
                Text(new Rect(r.x+r.width*.08f,r.y,r.width*.84f,r.height*.54f),spec.name,.045f,Color.white,true);
                Text(new Rect(r.x+r.width*.08f,r.y+r.height*.48f,r.width*.84f,r.height*.46f),spec.Weapon.label,.035f,Frost);
            }
        }
        string status=audio.Blocked || audio.Previewing ? audio.SampleMessage : "聴きたい音をタップ";
        Text(Box(.062f,.823f,.65f,.105f),status,.039f,Frost,true);
        Button(StopRect,"停止");
    }

    void DrawOptions()
    {
        if (backdrop!=null) DrawTitleArt();
        Fill(Box(0,0,1,1),Panel);
        Text(Box(.055f,.04f,.26f,.1f),"オプション",.061f,Color.white,true);
        Button(TabRect(0),"音量",optionTab==0);
        Button(TabRect(1),"操作",optionTab==1);
        Button(TabRect(2),"試聴",optionTab==2);
        Button(BackRect,"もどる");
        if (optionTab==0) { DrawAudio(); return; }
        if (optionTab==2) { DrawDemos(); return; }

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
