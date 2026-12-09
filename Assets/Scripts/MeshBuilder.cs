using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 簡単な形（四角・箱）を1つのメッシュにまとめて作るための道具。
// たくさんの部品を1メッシュにまとめると、スマホでも描画が軽くなる。
public class MeshBuilder
{
    public readonly List<Vector3> verts = new List<Vector3>();
    public readonly List<Vector3> normals = new List<Vector3>();
    public readonly List<Vector2> uvs = new List<Vector2>();
    public readonly List<int> tris = new List<int>();

    // a=左下, b=左上, c=右上, d=右下（表から見て）
    public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
    {
        int i = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
        uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0));
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
    }

    static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };
    static readonly Vector3[] FaceU = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.forward, Vector3.forward };

    public void AddBox(Vector3 center, Quaternion rot, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        for (int f = 0; f < 6; f++)
        {
            Vector3 n = FaceN[f], u = FaceU[f], r = Vector3.Cross(n, u);
            float hn = Mathf.Abs(Vector3.Dot(n, h));
            float hu = Mathf.Abs(Vector3.Dot(u, h));
            float hr = Mathf.Abs(Vector3.Dot(r, h));
            Vector3 c0 = n * hn;
            Vector3 a = c0 - r * hr - u * hu;
            Vector3 b = c0 - r * hr + u * hu;
            Vector3 c = c0 + r * hr + u * hu;
            Vector3 d = c0 + r * hr - u * hu;
            AddQuad(center + rot * a, center + rot * b, center + rot * c, center + rot * d, rot * n);
        }
    }

    public Mesh ToMesh(string name)
    {
        var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        m.SetVertices(verts);
        m.SetNormals(normals);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    public GameObject ToObject(string name, Material mat, Transform parent = null)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = ToMesh(name);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }
}
