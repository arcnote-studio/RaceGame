using UnityEngine;

// ゲーム全体の準備と、レースの進行（カウントダウン・周回タイム）を受け持つ。
// シーンにはこのスクリプトとカメラ・ライトだけを置き、コースや機体は起動時にプログラムで作る。
public class GameBootstrap : MonoBehaviour
{
    public Track track;
    public HoverShip ship;
    public TargetField targets;
    public MainCannon cannon;

    public float countdown = 3f;   // 0 になったらスタート（マイナスはスタート後の経過）
    public int lap;
    public float lastLap = -1f, bestLap = -1f;
    public float lapFlash;            // 周回したときの表示時間
    float lapStart;

    public const float StartProgress = -25f;

    public float CurrentLapTime => countdown > 0f ? 0f : Time.time - lapStart;

    void Awake()
    {
        // 見た目の基本設定（霧で遠くを暗くして、奥行きを出す）
        var bg = new Color(0.03f, 0.04f, 0.1f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = bg;
        RenderSettings.fogStartDistance = 250f;
        RenderSettings.fogEndDistance = 1500f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.4f, 0.42f, 0.55f);

        var trackGo = new GameObject("Track");
        track = trackGo.AddComponent<Track>();
        track.Build();
        Scenery.Build(track, trackGo.transform);

        var shipGo = new GameObject("Ship");
        ship = shipGo.AddComponent<HoverShip>();
        ship.Init(track, StartProgress);

        var cam = Camera.main;
        if (cam == null) cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = bg;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 2200f;
        cam.gameObject.AddComponent<ChaseCamera>().ship = ship;

        new GameObject("SpeedLines").AddComponent<SpeedLines>().Init(ship);

        targets = new GameObject("Targets").AddComponent<TargetField>();
        targets.Init(track, ship);
        cannon = new GameObject("MainCannon").AddComponent<MainCannon>();
        cannon.Init(ship, targets);

        gameObject.AddComponent<RaceHUD>().game = this;
        gameObject.AddComponent<SoundFx>().Init(this);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        lapFlash -= dt;
        if (countdown > 0f)
        {
            countdown -= dt;
            if (countdown <= 0f)
            {
                ship.controlEnabled = true;
                lapStart = Time.time;
                lap = 1;
            }
            return;
        }
        countdown -= dt; // スタート後の経過（表示用）

        if (ship.Progress >= lap * track.Length)
        {
            lastLap = Time.time - lapStart;
            if (bestLap < 0f || lastLap < bestLap) bestLap = lastLap;
            lapStart = Time.time;
            lap++;
            lapFlash = 3f;
        }
    }

    public void Restart()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene(0);
    }
}
