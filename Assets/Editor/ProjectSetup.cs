using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// プロジェクトの初期設定と WebGL ビルドをコマンドラインから実行するためのスクリプト。
// 使い方（例）:
//   Unity.exe -batchmode -quit -projectPath <path> -executeMethod ProjectSetup.Setup
//   Unity.exe -batchmode -quit -projectPath <path> -executeMethod ProjectSetup.BuildWebGL
//   Unity.exe -batchmode -quit -projectPath <path> -executeMethod ProjectSetup.SetupAndBuild
public static class ProjectSetup
{
    const string SettingsDir = "Assets/Settings";
    const string MaterialDir = "Assets/Resources/Materials";
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string BuildDir = "docs"; // GitHub Pages で公開するフォルダ

    const string Lit = "Universal Render Pipeline/Lit";
    const string Unlit = "Universal Render Pipeline/Unlit";

    [MenuItem("RaceGame/Setup Project")]
    public static void Setup()
    {
        Directory.CreateDirectory(SettingsDir);

        // --- URP の設定 ---
        var rendererPath = SettingsDir + "/URP_Renderer.asset";
        var pipelinePath = SettingsDir + "/URP_Mobile.asset";
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (renderer == null)
        {
            renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, rendererPath);
        }
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
        if (pipeline == null)
        {
            pipeline = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline, pipelinePath);
        }
        // スマホ向けに軽めの設定（影なし）
        pipeline.renderScale = 1f;
        pipeline.msaaSampleCount = 1;
        pipeline.supportsHDR = false;
        pipeline.shadowDistance = 0f;
        EditorUtility.SetDirty(pipeline);

        GraphicsSettings.defaultRenderPipeline = pipeline;
        var currentQuality = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = pipeline;
        }
        QualitySettings.SetQualityLevel(currentQuality, false);

        // --- Player / WebGL の設定 ---
        PlayerSettings.companyName = "ArcNote";
        PlayerSettings.productName = "RaceGame";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        // GitHub Pages は圧縮ファイル用のヘッダーを付けないので、解凍をブラウザ側で行う
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.memorySize = 256;
        PlayerSettings.runInBackground = false;

        CreateMaterials();
        CreateScene();

        AssetDatabase.SaveAssets();
        Debug.Log("[ProjectSetup] Setup finished.");
    }

    // ゲームで使うマテリアル（色・見た目）を作る。実行時に Resources から読み込む。
    static void CreateMaterials()
    {
        Directory.CreateDirectory(MaterialDir);
        Mat("Road", Lit, Color.white, smooth: 0.55f);
        Mat("Building", Lit, new Color(0.13f, 0.15f, 0.22f), smooth: 0.2f);
        Mat("ShipBody", Lit, new Color(0.92f, 0.93f, 0.96f), smooth: 0.75f, metal: 0.2f);
        Mat("ShipAccent", Lit, new Color(0.9f, 0.15f, 0.1f), smooth: 0.6f);
        Mat("Dark", Unlit, new Color(0.05f, 0.06f, 0.1f), cullOff: true);
        Mat("Shadow", Unlit, new Color(0.01f, 0.01f, 0.02f));
        Mat("GlowCyan", Unlit, new Color(0.2f, 0.95f, 1f), cullOff: true);
        Mat("GlowMagenta", Unlit, new Color(1f, 0.2f, 0.7f), cullOff: true);
        Mat("GlowOrange", Unlit, new Color(1f, 0.55f, 0.12f), cullOff: true);
        Mat("GlowWhite", Unlit, new Color(0.9f, 0.95f, 1f), cullOff: true);
        Mat("GlowYellow", Unlit, new Color(1f, 0.92f, 0.35f), cullOff: true);
        Mat("Tunnel", Unlit, Color.white, cullOff: true);
        Mat("Ground", Unlit, Color.white);
    }

    static void Mat(string name, string shaderName, Color color, float smooth = 0.5f, float metal = 0f, bool cullOff = false)
    {
        var path = MaterialDir + "/" + name + ".mat";
        var shader = Shader.Find(shaderName);
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else m.shader = shader;
        m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", cullOff ? 0f : 2f);
        m.doubleSidedGI = cullOff;
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
    }

    // シーン: カメラ・ライト・GameBootstrap だけ。コースや機体は起動時に作られる。
    static void CreateScene()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.04f, 0.1f);
        cam.farClipPlane = 2200f;

        var lightGo = new GameObject("Sun", typeof(Light));
        var light = lightGo.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.3f;
        light.color = new Color(1f, 0.95f, 0.9f);
        light.shadows = LightShadows.None;
        lightGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

        new GameObject("Game", typeof(GameBootstrap));

        // 霧を使うことを保存しておく（ビルド時に霧用の描画機能が削られないように）
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = cam.backgroundColor;
        RenderSettings.fogStartDistance = 250f;
        RenderSettings.fogEndDistance = 1500f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.4f, 0.42f, 0.55f);
        RenderSettings.skybox = null;

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    [MenuItem("RaceGame/Build WebGL (docs)")]
    public static void BuildWebGL()
    {
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = BuildDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        // GitHub Pages の Jekyll 処理を止める（_ で始まるファイルが消えないように）
        File.WriteAllText(Path.Combine(BuildDir, ".nojekyll"), "");
        PatchIndexHtml(report.summary.guid.ToString());
        Debug.Log("[ProjectSetup] Build result: " + report.summary.result + " size=" + report.summary.totalSize);
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    public static void SetupAndBuild()
    {
        Setup();
        BuildWebGL();
    }

    // スマホ向けに index.html を少し調整する
    static void PatchIndexHtml(string buildId)
    {
        var path = Path.Combine(BuildDir, "index.html");
        if (!File.Exists(path)) return;
        var html = File.ReadAllText(path);
        // 入力バッファの形式が変わったときも、古い JS と新しい WASM の混在を防ぐ。
        foreach (string suffix in new[] { "loader.js", "framework.js.unityweb", "data.unityweb", "wasm.unityweb" })
        {
            string file = "/docs." + suffix;
            html = html.Replace(file + "\"", file + "?v=" + buildId + "\"");
        }
        // viewport は最初のレイアウト前に確定する。Unity標準のモバイル分岐だけを差し替える。
        int mobile = html.IndexOf("if (/iPhone|iPad|iPod|Android/i.test(navigator.userAgent))", System.StringComparison.Ordinal);
        int desktop = html.IndexOf("// Desktop style:", System.StringComparison.Ordinal);
        if (mobile < 0 || desktop <= mobile)
            throw new System.IO.InvalidDataException("UnityのWebテンプレートの端末判定を確認してください。");
        html = html.Substring(0, mobile) + File.ReadAllText("Tools/MobileViewport.js") + @"
      if (/iPhone|iPad|iPod|Android/i.test(navigator.userAgent) ||
          (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1)) {
        setupMobileViewport(canvas, config);
      } else {
        " + html.Substring(desktop);
        html = html.Replace("<head>", @"<head>
    <meta name=""viewport"" content=""width=device-width,initial-scale=1,viewport-fit=cover,user-scalable=no"">");
        // 端末上の既存の保存先を保つため、productName はそのままで表示名だけ変更する。
        string title = System.Net.WebUtility.HtmlEncode(RaceHUD.GameTitle);
        File.Copy("Assets/Resources/Title/Wordmark.png", Path.Combine(BuildDir, "TemplateData/Wordmark.png"), true);
        // タブとスマホのホーム画面には Google Play と同じ正方形の原稿を使う。
        File.Copy("Assets/Editor/SkyIcon.png", Path.Combine(BuildDir, "TemplateData/SkyIcon.png"), true);
        string icon = "TemplateData/SkyIcon.png?v=" + buildId;
        html = html.Replace("<link rel=\"shortcut icon\" href=\"TemplateData/favicon.ico\">",
            $"<link rel=\"icon\" type=\"image/png\" sizes=\"512x512\" href=\"{icon}\">\n" +
            $"    <link rel=\"apple-touch-icon\" href=\"{icon}\">");
        html = html.Replace("</head>", @"    <style>
      html,body{margin:0;overflow:hidden;overscroll-behavior:none;background:#061329;}
      #unity-container.unity-desktop{box-shadow:0 12px 64px #0009;}
      .unity-desktop #unity-footer{background:#eef6fc;height:38px;}
      #unity-build-title{font-weight:bold;font-style:italic;color:#09264b;}
      #unity-canvas{touch-action:none;display:block;background:#061329;}
      #unity-logo{position:relative;width:min(68vw,320px);height:min(34vw,160px);background:none;}
      #unity-logo::before,#unity-logo::after{content:'';position:absolute;inset:0 0 auto;height:66.667%;background:url('TemplateData/Wordmark.png?v=" + buildId + @"') no-repeat top/100% 200%;}
      #unity-logo::after{top:auto;bottom:0;background-position:bottom;}
      #unity-progress-bar-empty{margin:14px auto 0;}
      #unity-container.unity-mobile{
        position:absolute;transform-origin:0 0;overflow:hidden;touch-action:none;-webkit-user-select:none;user-select:none;
        --safe-left:env(safe-area-inset-left,0px);--safe-right:env(safe-area-inset-right,0px);
        --safe-top:env(safe-area-inset-top,0px);--safe-bottom:env(safe-area-inset-bottom,0px);
      }
    </style>
  </head>");
        html = html.Replace("<title>Unity Web Player | RaceGame</title>", "<title>" + title + "</title>")
            .Replace("id=\"unity-build-title\">RaceGame<", "id=\"unity-build-title\">" + title + "<");
        File.WriteAllText(path, html);
    }
}

// 効果音ラボの素材はローカルで合成し、ゲーム内だけで配信する。
sealed class RivalHitBuildCheck : UnityEditor.Build.IPreprocessBuildWithReport
{
    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report)
    {
        for (int i = 1; i <= 5; i++)
        for (int j = i + 1; j <= 6; j++)
        {
            string path = $"Assets/Resources/RaceAudio/RivalHits/Pair{i}{j}.wav";
            if (!AssetDatabase.LoadAssetAtPath<AudioClip>(path))
                throw new UnityEditor.Build.BuildFailedException($"Missing {path}. See Tools/AudioSources/README.md (S27).");
        }
    }
}
