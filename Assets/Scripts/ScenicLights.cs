using UnityEngine;

// 近距離の灯具にだけかかる光のにじみ。全灯をまとめ、カメラに向ける処理は頂点側で行う。
sealed class ScenicLights
{
    readonly LandscapeBatch batch;
    public ScenicLights(Transform parent)
    {
        var mat=RaceArt.Own(new Material(Resources.Load<Shader>("LampScatter")));
        batch=new LandscapeBatch(mat,parent);
    }

    public void Light(Vector3 center,Color32 color,float radius)
    {
        color.a=(byte)Mathf.Clamp(Mathf.RoundToInt(radius*255/52),1,255);
        batch.Face(center,center,center,center,color);
    }

    public void Flush()=>batch.Flush("Light spill");
}
