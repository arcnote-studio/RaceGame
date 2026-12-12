using UnityEngine;

// 弾・速度線・破片用の発光マテリアル。
// マテリアル本体はエディタの ProjectSetup が Assets/Resources/Materials に作る。
public static class Mats
{
    public static Material Get(string name)
    {
        var m = Resources.Load<Material>("Materials/" + name);
        if (m == null) Debug.LogError("Material not found: " + name);
        return m;
    }
}
