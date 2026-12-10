# Tools（グラフィック制作用。Unity は読み込みません）

## Blender/ — 3Dモデルをコードで作る
- `bpy_kit.py` : 補助ライブラリ（断面からの胴体生成 `loft`、左右対称 `mirror_x`、名前付きマテリアル、
  三角形数レポート、6方向の確認レンダー＋一覧画像 `sheet.png`、Unity向けFBX書き出し）
- `build_racer_nova.py` : サンプル（低ポリのホバー機体、約850三角形）

```bash
blender -b -P Tools/Blender/build_racer_nova.py -- --out /tmp/nova
# -> /tmp/nova/review/sheet.png（確認画像）, racer_nova.fbx, racer_nova.blend
```
向きの約束: Blender上は 前=+Y・上=+Z・1単位=1m。FBXはUnityで 前=+Z、回転0・スケール1 になる設定で書き出す。

## Graphics2D/ — アイコン・UIをコードで描く
- `render.js` : SVG または HTML(Canvas可) を透過PNGに変換（Playwright/Chromium使用）

```bash
node Tools/Graphics2D/render.js Tools/Graphics2D/samples/icon_boost.svg /tmp/icon.png 256 256 2
```
