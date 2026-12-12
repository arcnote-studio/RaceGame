# RaceGame

近未来3Dホバーレース（射撃メイン・8機・スマホ向け）の試作プロジェクト。

- エンジン: Unity 6 (6000.3.25f1) / URP
- テスト: WebGL ビルドを GitHub Pages（`docs/` フォルダ）で公開し、スマホのブラウザで確認

## 企画書

企画・ルール・機体設定は [`design/`](design/README.md) にまとめています。

## WebGL ビルドの作り方

Unity エディタのメニュー `RaceGame > Build WebGL (docs)`、またはコマンドラインで:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe" -batchmode -quit -projectPath D:\UnityProjects\RaceGame -buildTarget WebGL -executeMethod ProjectSetup.BuildWebGL -logFile build.log
```

ビルド結果は `docs/` に出力されます。commit して push すると GitHub Pages に反映されます。
