# 07 開発環境・制作の進め方

## 環境

- Unity 6（6000.3.25f1）/ URP。スマホ向け、重い3Dは使わない。
- コード: Claude が担当。画像: ChatGPT などで生成（機体ラフは Claude がコードで描いた仮画像）。
- スマホでの確認: WebGL ビルドをブラウザで遊ぶ。

## リポジトリ

| リポジトリ | 公開 | 内容 |
|---|---|---|
| `arcnote-studio/RaceGame`（このリポジトリ） | 非公開 | 本体（Unity プロジェクト・企画書） |
| `arcnote-studio/RaceGame-Play` | 公開 | 遊べる WebGL ビルドだけ。GitHub Pages で公開 |

- `docs/` は以前 GitHub Pages 用の WebGL 出力先でした。企画書は衝突しないよう `design/` に置いています。

## 自動ビルド（準備中）

- `.github/workflows/webgl.yml`（PR #1）: main に push するとクラウドで WebGL をビルドし、RaceGame-Play に公開する。
- 必要な Secrets: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, `PLAY_DEPLOY_KEY`（ボスが登録）。
- 有料の課金設定はしない（無料枠の範囲で）。

## 試作コードの構成（`Assets/Scripts/`）

| ファイル | 役割 |
|---|---|
| `GameBootstrap.cs` | シーンを組み立て、レース進行・得点・スリップストリームを管理 |
| `Race.cs` | 1機ぶんの記録（Racer）と CPU 操縦（AIPilot） |
| `HoverShip.cs` | 機体の飛び方（速度・ブースト・ドリフト・チューブの壁張り付き） |
| `ShipSpec.cs` | 機体と武器の性能表 |
| `Weapons.cs` | メイン砲・弾・中立ターゲット |
| `Track.cs` | コースの形（開けた区間・チューブ区間） |
| `RaceHUD.cs` | 画面表示とタッチ操作 |
| `ChaseCamera.cs` / `SpeedLines.cs` / `Scenery.cs` / `SoundFx.cs` | カメラ・演出・背景・音（音はコードで合成した仮音） |

## 調整の進め方

1. 能力・点数は比率や目安で決める。
2. 仮コースで実際に走らせて、数値を調整する。
3. 決まったことはこの企画書に反映する。
