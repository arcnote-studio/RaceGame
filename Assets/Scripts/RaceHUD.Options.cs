using UnityEngine;

public partial class RaceHUD
{
    const string SensitivityKey = "flight.sensitivity", InvertKey = "flight.invertY";
    static readonly string[] Sensitivities = { "75%", "100%", "125%" };
    int sensitivity;
    bool inverted;
    bool controlsTab;

    Rect TabRect(int i) => Box(.33f+.21f*i,.042f,.19f,.101f);
    Rect OptionRow(int i) => Box(.075f,.222f+i*.18f,.85f,.131f);
    Rect OptionCell(int row,int col,int columns)
    {
        var r=OptionRow(row);
        float pitch=r.width*.668f/columns;
        return new Rect(r.xMax-pitch*(columns-col),r.y,pitch-r.width*.009f,r.height);
    }
    Rect RestoreControlsRect => Box(.59f,.762f,.327f,.131f);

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
                if (Hit(OptionCell(0,i,3))) { SetControls(i,inverted); return; }
            for (int i=0;i<2;i++)
                if (Hit(OptionCell(1,i,2))) { SetControls(sensitivity,i==1); return; }
            return;
        }
        for (int i=0;i<SoundFx.Channels.Length;i++)
            for (int k=0;k<=4;k++)
                if (Hit(OptionCell(i,k,5))) { game.Sound.SetLevel(i,k); return; }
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

    void DrawOptionRow(int row,string title,string[] values,int selected)
    {
        var r=OptionRow(row);
        var header=new Rect(r.x,r.y,r.width*.303f,r.height);
        MenuBar(header,Tint,Accent,false);
        header.x+=r.width*.025f;
        header.width-=r.width*.04f;
        Text(header,title,.043f,Frost,true);
        for(int i=0;i<values.Length;i++)
            Button(OptionCell(row,i,values.Length),values[i],i==selected,.04f);
    }

    static readonly string[] VolumeLevels = { "OFF", "25%", "50%", "75%", "100%" };
    static readonly string[] VerticalModes = { "標準", "反転" };

    void DrawOptions()
    {
        if (backdrop!=null) DrawTitleArt();
        Fill(Box(0,0,1,1),Panel);
        Text(Box(.055f,.04f,.26f,.1f),"オプション",.061f,Color.white,true);
        Button(TabRect(0),"音量",!controlsTab);
        Button(TabRect(1),"操作",controlsTab);
        Button(BackRect,"もどる");
        if (controlsTab)
        {
            DrawOptionRow(0,"操作感度",Sensitivities,sensitivity);
            DrawOptionRow(1,"上下操作",VerticalModes,inverted?1:0);
            Button(RestoreControlsRect,"操作をリセット",false,.039f);
            return;
        }
        for(int i=0;i<SoundFx.Channels.Length;i++)
            DrawOptionRow(i,SoundFx.Channels[i],VolumeLevels,game.Sound.Level(i));
    }
}
