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
    static extern int RG_Caption(string text,[System.Runtime.InteropServices.Out] byte[] pixels,int w,int h,int emphasis);
    readonly System.Collections.Generic.Dictionary<(string,int),(Texture2D texture,int width)> captions=new();

    bool DrawJapanese(Rect r,string text,float size,TextAnchor align,Color color,bool shadow,int emphasis)
    {
        // 2行の説明も行ごとに測る。全角と半角が混在するボタンを正しく中央揃えする。
        int split=text.IndexOf('\n');
        if(split>=0)
        {
            r.height*=.5f;
            DrawJapanese(r,text.Substring(0,split),size,align,color,shadow,emphasis);
            r.y+=r.height;
            return DrawJapanese(r,text.Substring(split+1),size,align,color,shadow,emphasis);
        }
        const int height=46;
        var key=(text,emphasis);
        if(!captions.TryGetValue(key,out var entry))
        {
            int width=Mathf.Min(2048,36*text.Length+12);
            var pixels=new byte[width*height*4];
            int used=RG_Caption(text,pixels,width,height,emphasis);
            if(used<=0) { captions[key]=(null,0); return false; }
            // 縮小時に細い線や濁点が消えないよう、段階的に縮小した画像も初回だけ作る。
            var bitmap=RaceArt.Own(new Texture2D(width,height,TextureFormat.RGBA32,true));
            bitmap.filterMode=FilterMode.Trilinear;
            bitmap.wrapMode=TextureWrapMode.Clamp;
            bitmap.SetPixelData(pixels,0);
            bitmap.Apply(true,true);
            entry=captions[key]=(bitmap,used);
        }
        if(entry.texture==null) return false;
        float scale=Mathf.Min(Unit*size/34,Mathf.Min(r.width/entry.width,r.height/height));
        float w=entry.width*scale,h=height*scale;
        float x=align==TextAnchor.MiddleRight?r.xMax-w:align==TextAnchor.MiddleCenter?r.center.x-w*.5f:r.x;
        var rect=new Rect(Mathf.Round(x),Mathf.Round(r.center.y-h*.5f),Mathf.Round(w),Mathf.Round(h));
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
