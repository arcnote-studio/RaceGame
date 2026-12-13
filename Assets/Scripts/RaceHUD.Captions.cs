using UnityEngine;

public partial class RaceHUD
{
    readonly struct Briefing
    {
        public readonly string role, flight, weapon, shortEnglish;
        public Briefing(string role,string flight,string weapon,string shortEnglish)
        {
            this.role=role; this.flight=flight; this.weapon=weapon; this.shortEnglish=shortEnglish;
        }
    }

    static Briefing Brief(HullType hull) => hull switch
    {
        HullType.NovaA => new("万能型・機関銃","速さも旋回も標準。初めての一機に。","機関銃は押し続けて連射できる。","Balanced / rapid fire"),
        HullType.NovaB => new("加速型・広角ミサイル","加速は最速。ブーストは短め。","広い範囲をロックし、３発で追う。","Quick / wide lock"),
        HullType.BoltA => new("最速・長距離ミサイル","直線は最速。急カーブは苦手。","遠くまで届く２発。正面でロック。","Fastest / long lock"),
        HullType.BoltB => new("高速・貫通レール砲","最高速は２番手。装甲は薄い。","一直線に貫通。重なった相手を狙う。","Fast / piercing rail"),
        HullType.WispA => new("旋回型・拡散弾","最高速は低いが、最も小回りが利く。","５発が広がる。近づくほど当てやすい。","Agile / spread shot"),
        HullType.WispB => new("持続型・ビーム","速さは控えめ。ブーストは最長。","ビームは０．３秒当て続けると最大威力。","Long boost / beam"),
        HullType.TitanA => new("重装甲・爆発弾","装甲は最強。加速と旋回は遅い。","一拍おいて発射。爆風で周囲も攻撃。","Armored / splash"),
        _ => new("重装甲・高威力弾","加速は最も遅いが、打たれ強い。","一撃で的を壊せる。次弾は少し待つ。","Slow start / heavy")
    };

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern int RG_Caption(string text,[System.Runtime.InteropServices.Out] byte[] pixels,int w,int h);
    readonly System.Collections.Generic.Dictionary<string,Texture2D> captions=new();
#endif

    void Caption(Rect area,string text,string fallback,float size,Color color)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!captions.TryGetValue(text,out var texture))
        {
            int width=40*text.Length+4;
            const int height=56;
            var pixels=new byte[width*height*4];
            if (RG_Caption(text,pixels,width,height)!=0)
            {
                texture=RaceArt.Own(new Texture2D(width,height,TextureFormat.RGBA32,true));
                texture.SetPixelData(pixels,0);
                texture.Apply(true,true);
            }
            captions.Add(text,texture);
        }
        if (texture!=null)
        {
            float scale=Mathf.Min(Unit*size*Fit/40,area.width/texture.width,area.height/texture.height);
            var r=new Rect(area.x,area.center.y-texture.height*scale*.5f,texture.width*scale,texture.height*scale);
            var old=GUI.color;
            GUI.color=color;
            GUI.DrawTexture(r,texture);
            GUI.color=old;
            return;
        }
#endif
        Text(area,fallback,size*.92f,color);
    }
}
