using UnityEngine;

public partial class RaceHUD
{
    readonly struct Briefing
    {
        public readonly string role, flight, weapon;
        public Briefing(string role,string flight,string weapon)
        {
            this.role=role; this.flight=flight; this.weapon=weapon;
        }
    }

    static Briefing Brief(HullType hull) => hull switch
    {
        HullType.NovaA => new("万能型・機関銃","速さも旋回も標準。初めての一機に。","機関銃は押し続けて連射できる。"),
        HullType.NovaB => new("加速型・広角ミサイル","加速は最速。ブーストは短め。","広い範囲をロックし、３発で追う。"),
        HullType.BoltA => new("最速・長距離ミサイル","直線は最速。急カーブは苦手。","遠くまで届く２発。正面でロック。"),
        HullType.BoltB => new("高速・貫通レール砲","最高速は２番手。装甲は薄い。","一直線に貫通。重なった相手を狙う。"),
        HullType.WispA => new("旋回型・拡散弾","最高速は低いが、最も小回りが利く。","５発が広がる。近づくほど当てやすい。"),
        HullType.WispB => new("持続型・ビーム","速さは控えめ。ブーストは最長。","ビームは０．３秒当て続けると最大威力。"),
        HullType.TitanA => new("重装甲・爆発弾","装甲は最強。加速と旋回は遅い。","一拍おいて発射。爆風で周囲も攻撃。"),
        _ => new("重装甲・高威力弾","加速は最も遅いが、打たれ強い。","一撃で的を壊せる。次弾は少し待つ。")
    };

    // メニューと案内は端末の日本語フォントを使用。変化し続ける飛行計器は従来の数字描画を使う。
    static bool Japanese(string value)
    {
        foreach(char c in value) if(c>=0x3000) return true;
        return false;
    }

    void Caption(Rect area,string text,float size,Color color)
        => Label(area,text,size*Fit,TextAnchor.MiddleLeft,color,false,true);

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int RG_Caption(string text,[System.Runtime.InteropServices.Out] byte[] pixels,int w,int h);
    readonly System.Collections.Generic.Dictionary<string,(Texture2D texture,int width)> captions=new();

    bool DrawJapanese(Rect r,string text,float size,TextAnchor align,Color color,bool shadow)
    {
        // 2行の説明も行ごとに測る。全角と半角が混在するボタンを正しく中央揃えする。
        int split=text.IndexOf('\n');
        if(split>=0)
        {
            r.height*=.5f;
            DrawJapanese(r,text.Substring(0,split),size,align,color,shadow);
            r.y+=r.height;
            return DrawJapanese(r,text.Substring(split+1),size,align,color,shadow);
        }
        const int height=46;
        if(!captions.TryGetValue(text,out var entry))
        {
            int width=Mathf.Min(2048,35*text.Length+6);
            var pixels=new byte[width*height*4];
            int used=RG_Caption(text,pixels,width,height);
            if(used<=0) { captions[text]=(null,0); return false; }
            var bitmap=RaceArt.Own(new Texture2D(width,height,TextureFormat.RGBA32,false));
            bitmap.wrapMode=TextureWrapMode.Clamp;
            bitmap.SetPixelData(pixels,0);
            bitmap.Apply(false,true);
            entry=captions[text]=(bitmap,used);
        }
        if(entry.texture==null) return false;
        float scale=Mathf.Min(Unit*size/34,Mathf.Min(r.width/entry.width,r.height/height));
        float w=entry.width*scale,h=height*scale;
        float x=align==TextAnchor.MiddleRight?r.xMax-w:align==TextAnchor.MiddleCenter?r.center.x-w*.5f:r.x;
        var rect=new Rect(Mathf.Round(x),Mathf.Round(r.center.y-h*.5f),w,h);
        var uv=new Rect(0,0,(float)entry.width/entry.texture.width,1);
        Color old=GUI.color;
        if(shadow)
        {
            float d=Mathf.Max(1,scale*2);
            GUI.color=new Color(.005f,.023f,.065f,.85f*color.a);
            GUI.DrawTextureWithTexCoords(new Rect(rect.x,rect.y+d,w,h),entry.texture,uv);
        }
        GUI.color=color;
        GUI.DrawTextureWithTexCoords(rect,entry.texture,uv);
        GUI.color=old;
        return true;
    }
#else
    Font localFont;
    Font LocalFont => localFont ??= RaceArt.Own(Font.CreateDynamicFontFromOSFont(
        new[]{"Yu Gothic UI","Hiragino Sans","Noto Sans CJK JP","Meiryo","Droid Sans Fallback","Arial"},34));
#endif
}
