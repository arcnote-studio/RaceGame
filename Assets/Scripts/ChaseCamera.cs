using UnityEngine;

// 機体の後ろから追いかけるカメラ。速度に応じて視野を広げ、ブーストや衝突で揺らす。
public class ChaseCamera : MonoBehaviour
{
    public HoverShip ship;
    public float baseFov = 60f;

    Camera cam;
    float camX, camY, camYaw, camPitch, boostAmt, dist = 8f;
    Vector3 camUp = Vector3.up;

    void Awake() { cam = GetComponent<Camera>(); }

    void LateUpdate()
    {
        if (ship == null) return;
        float dt = Time.deltaTime;
        var track = ship.track;

        float k = 1f - Mathf.Exp(-7f * dt);
        camX = Mathf.Lerp(camX, ship.X, k);
        camY = Mathf.Lerp(camY, ship.Y, k);
        camYaw = Mathf.Lerp(camYaw, ship.Yaw, 1f - Mathf.Exp(-4f * dt));
        camPitch = Mathf.Lerp(camPitch, ship.Pitch, 1f - Mathf.Exp(-4f * dt));
        boostAmt = Mathf.Lerp(boostAmt, ship.Boosting ? 1f : 0f, 1f - Mathf.Exp(-3f * dt));

        track.Frame(ship.Progress, out var p, out var f, out var r, out var u);
        camUp = Vector3.Slerp(camUp, u, 1f - Mathf.Exp(-5f * dt));

        float sn = Mathf.Clamp01(ship.Speed / ship.maxSpeed);
        float targetDist = 7.5f + sn * 1.0f + boostAmt * 2.5f;
        dist = Mathf.Lerp(dist, targetDist, 1f - Mathf.Exp(-3f * dt));

        Vector3 dir = ship.DirFromAngles(ship.Progress, camYaw * 0.6f, camPitch * 0.6f);
        Vector3 basePos = p + r * camX + u * camY;
        Vector3 pos = basePos - dir * dist + camUp * (2.4f + boostAmt * 0.3f);
        Vector3 look = basePos + dir * 30f + camUp * 0.8f;

        float shake = boostAmt * 0.06f + ship.Impact * 0.5f + sn * 0.015f;
        if (shake > 0f)
        {
            float t = Time.time * 30f;
            pos += r * (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * shake * 2f + u * (Mathf.PerlinNoise(0.7f, t) - 0.5f) * shake * 2f;
        }

        transform.position = pos;
        transform.rotation = Quaternion.LookRotation(look - pos, camUp);
        cam.fieldOfView = baseFov + sn * 16f + boostAmt * 14f;
    }
}
