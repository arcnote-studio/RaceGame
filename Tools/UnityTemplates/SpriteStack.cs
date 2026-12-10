// Sprite stacking renderer (pseudo-3D from 2D slices) for a top-down 2D camera.
// Import the slices strip (bpy_kit.voxel_slices) as Sprite, Sprite Mode = Multiple,
// slice it by cell count (layers x 1), Filter Mode = Point, Compression = None.
// Put this on an empty GameObject, drag the slices into `slices` (bottom first).
// Rotate the GameObject's `angle` (degrees) instead of its Transform rotation.
using UnityEngine;

public class SpriteStack : MonoBehaviour
{
    public Sprite[] slices;
    [Tooltip("Screen-space height between layers, in world units (1 pixel = 1/PPU).")]
    public float layerSpacing = 1f / 16f;
    [Tooltip("Copies per layer to fill gaps when zoomed in (1 = off).")]
    public int fill = 1;
    public float angle;          // heading in degrees (0 = slices' up)
    public int sortingOrderBase;

    Transform[] layers;

    void Start() => Build();

    public void Build()
    {
        foreach (Transform c in transform) Destroy(c.gameObject);
        layers = new Transform[slices.Length * fill];
        for (int i = 0; i < layers.Length; i++)
        {
            var go = new GameObject($"slice_{i}");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = slices[i / fill];
            sr.sortingOrder = sortingOrderBase + i;
            layers[i] = go.transform;
        }
    }

    void LateUpdate()
    {
        if (layers == null) return;
        // offset each layer "up the screen" so the stack always faces the camera
        Vector3 up = Camera.main ? Camera.main.transform.up : Vector3.up;
        Quaternion rot = Quaternion.Euler(0, 0, angle);
        for (int i = 0; i < layers.Length; i++)
        {
            layers[i].position = transform.position + up * (layerSpacing * i / fill);
            layers[i].rotation = rot;
        }
    }
}
