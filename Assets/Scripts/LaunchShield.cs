using UnityEngine;

// ロケット、後方バリア、基地の攻撃を防いだときの全周の波紋は同じメッシュを使う。
public sealed class LaunchShield
{
    readonly MeshRenderer shell;
    readonly Material material;
    static readonly int Life = Shader.PropertyToID("_Life");
    static readonly int Rear = Shader.PropertyToID("_Rear");

    static Mesh BuildGeometry()
    {
        const int rings = 18, sides = 36;
        var vertices = new Vector3[(rings+1)*sides];
        var indices = new int[6*rings*sides];
        int k = 0;
        for (int row=0; row<=rings; row++)
        {
            float lat = Mathf.PI * (row/(float)rings - .5f);
            for (int col=0; col<sides; col++)
            {
                float lon = 2*Mathf.PI * col/sides;
                int a = row*sides+col, b = row*sides+(col+1)%sides;
                vertices[a] = new Vector3(Mathf.Cos(lon)*Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Sin(lon)*Mathf.Cos(lat));
                if (row == rings) continue;
                indices[k++]=a; indices[k++]=a+sides; indices[k++]=b+sides;
                indices[k++]=a; indices[k++]=b+sides; indices[k++]=b;
            }
        }
        return RaceArt.Own(new Mesh { name="Launch shield", vertices=vertices, triangles=indices });
    }

    public LaunchShield(Transform ship)
    {
        if (!RaceArt.Shield) RaceArt.Shield = BuildGeometry();
        material = RaceArt.Own(new Material(Resources.Load<Shader>("LaunchShield")));
        shell = AeroMesh.Put(ship, RaceArt.Shield, material);
        shell.transform.localScale = new Vector3(4.63f, 1.96f, 4.4f);
        shell.enabled = false;
    }

    public void Draw(float remaining, bool guard, float hit, bool baseBlock=false)
    {
        if (remaining <= 0 && !guard)
        {
            if (shell.enabled) shell.enabled = false;
            return;
        }
        shell.enabled = true;
        material.SetFloat(Life, remaining);
        material.SetFloat(Rear,guard ? (baseBlock ? -hit : 1+hit) : 0);
    }
}
