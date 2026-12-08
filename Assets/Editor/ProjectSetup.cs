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
public static class ProjectSetup
{
    const string SettingsDir = "Assets/Settings";
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string BuildDir = "docs"; // GitHub Pages で公開するフォルダ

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
        // スマホ向けに軽めの設定
        pipeline.renderScale = 1f;
        pipeline.msaaSampleCount = 1;
        pipeline.supportsHDR = false;
        pipeline.shadowDistance = 40f;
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

        // --- 動作確認用の最小シーン ---
        if (!File.Exists(ScenePath))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            cam.transform.position = new Vector3(0f, 1.5f, -5f);
            cam.transform.rotation = Quaternion.Euler(10f, 0f, 0f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.07f, 0.15f);

            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "TestCube";
            cube.transform.position = new Vector3(0f, 1f, 0f);
            cube.AddComponent<Spinner>();

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";

            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        AssetDatabase.SaveAssets();
        Debug.Log("[ProjectSetup] Setup finished.");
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
        Debug.Log("[ProjectSetup] Build result: " + report.summary.result + " size=" + report.summary.totalSize);
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
