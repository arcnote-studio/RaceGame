# RaceGame

近未来3Dホバーレース（射撃メイン・8機・スマホ向け）の試作プロジェクト。

- エンジン: Unity 6 (6000.3.25f1) / URP
- テスト: WebGL ビルドを GitHub Actions で自動作成し、公開用リポジトリ [RaceGame-Play](https://github.com/arcnote-studio/RaceGame-Play) の GitHub Pages で公開してスマホのブラウザで確認
- 試遊ページ: https://arcnote-studio.github.io/RaceGame-Play/

## 自動ビルド（PC 不要）

`main` に push すると `.github/workflows/webgl.yml` が動き、クラウド上で WebGL ビルド → RaceGame-Play へ自動公開します（15〜25分程度）。
手動で動かすときは GitHub の Actions タブ > WebGL Build & Deploy > Run workflow。

## WebGL ビルドの作り方（PC でローカル確認する場合）

Unity エディタのメニュー `RaceGame > Build WebGL (docs)`、またはコマンドラインで:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe" -batchmode -quit -projectPath D:\UnityProjects\RaceGame -buildTarget WebGL -executeMethod ProjectSetup.BuildWebGL -logFile build.log
```

ビルド結果は `docs/` に出力されます。commit して push すると GitHub Pages に反映されます。
