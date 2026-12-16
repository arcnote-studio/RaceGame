using UnityEngine;

public partial class RaceHUD
{
    // Name.txt の改行はロゴの改行。Web の表題とモード選択には1行で表示する。
    static string gameTitle;
    public static string GameTitle => gameTitle ??= Resources.Load<TextAsset>("Title/Name").text
        .Trim().Replace("\r","").Replace('\n',' ');

    static readonly string[] Art = { "Skyline", "Highrise", "Meteor" };
    static readonly string[] TitleLabels = { "START", "オプション", "遊び方" };
    static int bootArt = -1;
    Texture2D backdrop, wordmark;
    Camera titleCamera;
    int previewMask;
    float titleAge;
    bool titleDrawn;
    const float ClashTime=.46f;

    // 最初の操作で音が解禁される端末でも、難易度を選ぶまではタイトル曲を聴ける。
    public bool UsesTitleMusic => page==Page.Title || page==Page.Difficulty ||
        (page==Page.Guide && returnPage==Page.Title);
    public bool ShowingOptions => page==Page.Options;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetTitle()
    {
        bootArt = -1;
        gameTitle = null;
    }

    void Start()
    {
        difficulty = game.Plan?.difficulty ?? (RaceDifficulty)Mathf.Clamp(
            PlayerPrefs.GetInt(DifficultyKey,(int)RaceDifficulty.Normal),0,CpuSettings.Levels.Length-1);
        if (game.phase==GameBootstrap.Phase.Select) ReadSaves();
        // シーン再読込（レース終了、リトライ、連戦）は起動に数えない。
        if (game.phase != GameBootstrap.Phase.Select || bootArt >= 0 ||
            Application.absoluteURL.Contains("autotest")) return;

        const string key = "title.next";
        bootArt = Mathf.Clamp(PlayerPrefs.GetInt(key,0),0,Art.Length-1);
        PlayerPrefs.SetInt(key,(bootArt+1)%Art.Length);
        PlayerPrefs.Save();
        page = Page.Title;
        LoadTitle();
    }

    void LoadTitle()
    {
        if (titleCamera != null) return;
        titleAge=0;
        titleDrawn=false;
        backdrop = Resources.Load<Texture2D>("Title/" + Art[Mathf.Max(0,bootArt)]);
        wordmark = Resources.Load<Texture2D>("Title/Wordmark");
        titleCamera = Camera.main;
        previewMask = titleCamera.cullingMask;
        titleCamera.cullingMask = 0;
    }

    void ReleaseTitle()
    {
        if (titleCamera != null) titleCamera.cullingMask = previewMask;
        titleCamera = null;
        if (backdrop != null) Resources.UnloadAsset(backdrop);
        if (wordmark != null) Resources.UnloadAsset(wordmark);
        backdrop = wordmark = null;
    }

    void OnDestroy() => ReleaseTitle();

    Rect TitleButton(int i)
    {
        if (Screen.height > Screen.width)
            return Box(.195f,.665f+.099f*i,.61f,.083f);
        float w = Mathf.Min(.64f*Screen.width,.742f*Unit);
        float half=(w-.017f*Unit)*.5f;
        float x=(Screen.width-w)*.5f;
        return i==0 ? new Rect(x,.642f*Unit,w,.126f*Unit)
            : new Rect(i==1 ? x : x+w-half,.794f*Unit,half,.096f*Unit);
    }

    void HandleTitle(int delta, bool accept)
    {
        // Wait for the first actual frame. A slow WebGL startup must not skip the join.
        if (titleDrawn && titleAge<1)
        {
            float before=titleAge;
            titleAge+=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if (before<ClashTime && titleAge>=ClashTime) game.Sound.TitleImpact();
        }
        int n = TitleLabels.Length;
        cursor = (cursor+delta+n)%n;
        for (int i=0;i<n;i++)
        {
            if (Hit(TitleButton(i)) || (accept && i==cursor))
            {
                Open(i==0 ? Page.Difficulty : i==1 ? Page.Options : Page.Guide);
                return;
            }
        }
    }

    void DrawTitleArt()
    {
        float w=Screen.width, h=Screen.height;
        if (backdrop != null)
        {
            // 全面を埋め、横長では中央、縦長では機体のキャノピー寄りを残す。
            float ratio=w*backdrop.height/(h*backdrop.width);
            float u=Mathf.Min(1,ratio), v=Mathf.Min(1,1/ratio);
            float x=(1-u)*(h>w?.72f:.48f);
            GUI.DrawTextureWithTexCoords(Box(0,0,1,1),backdrop,new Rect(x,(1-v)*.5f,u,v),false);
        }
        else Fill(Box(0,0,1,1),Panel);
    }

    void DrawTitle()
    {
        DrawTitleArt();
        float w=Screen.width, h=Screen.height;
        bool tall=h>w;
        titleDrawn=true;
        float t=titleAge-ClashTime;
        float width=tall ? Mathf.Min(.94f*w,.82f*h) : Mathf.Min(.76f*w,.98f*h);
        float join=Mathf.Clamp01(titleAge/ClashTime);
        float kick=Mathf.Clamp01(t/.26f);
        float flash=t<0?0:Mathf.Clamp01(1-t/.145f);
        width*=1+.042f*flash*flash;
        float offset=(w+width)*.51f*(1-join*join)+width*.047f*Mathf.Sin(Mathf.PI*kick)*(1-kick);
        var logo=new Rect((w-width)*.5f,h*(tall?.303f:.338f)-width*.25f,width,width*.5f);
        if (wordmark != null)
        {
            // One font atlas, two independent rows. Preserve their slant and overlap.
            GUI.DrawTextureWithTexCoords(new Rect(logo.x-offset,logo.y,width,width/3),wordmark,new Rect(0,.5f,1,.5f));
            GUI.DrawTextureWithTexCoords(new Rect(logo.x+offset,logo.y+width/6,width,width/3),wordmark,new Rect(0,0,1,.5f));
            if (flash>0) Fill(Box(0,0,1,1),new Color(.8f,.96f,1,.46f*flash*flash));
        }
        else Label(logo,GameTitle,.09f,TextAnchor.MiddleCenter,Color.white,true,true);

        if (game.Sound.Blocked && game.Sound.Level(0)>0 && titleAge>=ClashTime)
        {
            var hint=new Rect((w-.54f*Unit)*.5f,TitleButton(0).y-.069f*Unit,.54f*Unit,.055f*Unit);
            Fill(hint,Navy);
            Label(hint,"タップで音楽スタート",.031f,TextAnchor.MiddleCenter,Color.white,true,true);
        }

        for (int i=0;i<TitleLabels.Length;i++)
        {
            Rect r=TitleButton(i);
            bool pressed=menuHeld && r.Contains(menuOrigin);
            bool focus=menuHeld ? pressed : cursor==i;
            Color edge=focus ? new Color(1,.95f,.64f) : new Color(.32f,.9f,1);
            Color ink=focus ? new Color(.016f,.06f,.15f) : Color.white;
            float bevel=r.height*.13f;
            var bar=new Rect(r.x+bevel,r.y,r.width-2*bevel,r.height);
            var before=GUI.matrix;
            var skew=Matrix4x4.identity;
            skew.m01=-.26f;
            skew.m03=.26f*r.center.y;
            GUI.matrix=before*skew;
            Fill(new Rect(bar.x,bar.y+bar.height*.06f,bar.width,bar.height),new Color(.004f,.024f,.09f,.8f));
            Fill(bar,focus ? (pressed ? new Color(1,.6f,.05f) : new Color(1,.78f,.06f)) : new Color(.015f,.063f,.15f,.93f));
            Fill(new Rect(bar.x,bar.y,bar.width,bar.height*.035f),edge);
            Fill(new Rect(bar.x,bar.y,bar.height*.08f,bar.height),edge);
            GUI.matrix=before;
            var text=new Rect(r.x+r.width*.06f,r.y,r.width*(i==0?.80f:.88f),r.height);
            float size=Mathf.Min(r.height/Unit*.57f,i==0?.072f:.038f);
            Label(text,TitleLabels[i],size,TextAnchor.MiddleCenter,ink,true,true,!focus);
            if (i!=0) continue;
            float shift=focus ? .012f*Mathf.Sin(Time.unscaledTime*5f) : 0;
            Label(new Rect(r.x+r.width*((tall?.658f:.625f)+shift),r.y,r.width*.15f,r.height),"»",
                size*1.24f,TextAnchor.MiddleCenter,focus ? ink : edge,true,true,!focus);
        }
    }
}
