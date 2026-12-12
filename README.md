# RaceGame

近未来3Dホバーレース（射撃メイン・8機・スマホ向け）の試作プロジェクト。

- エンジン: Unity 6 (6000.3.25f1) / URP
- テスト: WebGL ビルドを GitHub Pages（`docs/` フォルダ）で公開し、スマホのブラウザで確認

## 空中コースの見方

- 水色の光が先へ流れるラインは、機体の前からコース中央に合流します。カーブではラインの曲がり方を、チューブの手前ではラインの先の入口を目印にしてください。左右の細い線は誘導灯を結んでいます。線から離れても自由に飛べます。
- 青い山形は進路、白い照準は機首の向きです。進路が画面外にあるときは、画面端の矢印が戻る方向を示します。
- 左のスティックで上下左右に飛行します。筒では内壁に沿って左右に移動し、カメラも機体の姿勢に連動します。出口で水平に戻ります。
- 右の照準ボタンで連射し、二重矢印でブースト、ディスクのボタンでブレーキをかけます。PCでは矢印キー、J、スペース、Shift が対応します。
- 連射間隔中のタップは次の1発分だけ受け付けます。ボタンを押したまま別のボタンの中央へ指を滑らせても切り替えられます。射撃エネルギーが切れると「COOL」に再開までの秒数が表示されます。押し続けると冷却後に連射を再開します。
- 中立ターゲットは左右一対が5組です。1個50点で、先頭が2周目・3周目に入ると補充されます。最終順位はチェックポイント順位点・的の得点・ゴールボーナスの合計で決まります。

## グラフィックの構成

雲海と操作アイコンの原画は画像生成した `Assets/Resources/CloudSea.png` と `PilotAtlas.png` です。機体は `Airframe.cs` で断面から組み立て、`AeroSurface.shader` で塗装やキャノピーに空の反射を加えます。コースの中心線および誘導灯・筒の位置は `Track.cs`、空中のラインは `FlightGuide.cs` と `FlightGuide.shader`、進路の矢印は `RaceHUD.cs` が担当します。

## WebGL ビルドの作り方

Unity エディタのメニュー `RaceGame > Build WebGL (docs)`、またはコマンドラインで:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe" -batchmode -quit -projectPath D:\UnityProjects\RaceGame -buildTarget WebGL -executeMethod ProjectSetup.BuildWebGL -logFile build.log
```

ビルド結果は `docs/` に出力されます。commit して push すると GitHub Pages に反映されます。
