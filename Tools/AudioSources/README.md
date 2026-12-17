# 効果音の素材

## 追加の効果音素材

次の7点は各配布ページで [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/deed.ja) と確認した素材です。2026年12月16日に入手しました。

| 配布ページ | 作者 | 使用したファイル |
| --- | --- | --- |
| [Glass Break](https://opengameart.org/content/glass-break) | Till Behrend | glass_breaking.wav |
| [Mechanical Explosion](https://opengameart.org/content/mechanical-explosion) | Spring Spring | mechanical_explosion.wav |
| [Metal Impact Sounds](https://opengameart.org/content/metal-impact-sounds) | Brian MacIntosh | thud3.wav、clink2.wav |
| [Mechanical Sounds](https://opengameart.org/content/mechanical-sounds) | Brian MacIntosh | clank1.wav、mechanical1.wav、rattle1.wav |

元のWAVを `ffmpeg -i 入力.wav -ac 1 -ar 48000 -c:a pcm_s16le -map_metadata -1 出力.wav` で変換し、元と同名で収録。ゲームに使うのは残響や音程、減衰を調整して合成した音です。

試聴用の42秒分は、プロジェクト直下で再生成のあとに `python -c "from Tools.FlightEffects import audition; audition('Logs/SGRFxPreview.wav')"` で作れます。MP3への変換は48 kHz、モノラル、192 kbpsです。
Kenney の各パッケージに同梱された License.txt で CC0 1.0、商用利用可、クレジット任意と確認しています。

| 配布元 | パッケージ内の Audio フォルダから使用した素材 |
| --- | --- |
| [Sci-Fi Sounds](https://kenney.nl/assets/sci-fi-sounds) | explosionCrunch_000.ogg、explosionCrunch_002.ogg、lowFrequency_explosion_000.ogg、thrusterFire_002.ogg、engineCircular_002.ogg、impactMetal_003.ogg、spaceEngineLow_001.ogg、spaceEngineLarge_003.ogg |
| [Impact Sounds](https://kenney.nl/assets/impact-sounds) | impactPlate_heavy_002.ogg、impactPlate_medium_001.ogg |

配布元の Ogg ファイルを同名の 48 kHz・16 bit・モノラル WAV に変換しました。再変換する場合は各素材に `ffmpeg -i 入力.ogg -ac 1 -ar 48000 -c:a pcm_s16le -map_metadata -1 出力.wav` を使います。

## 2026年12月17日の音の更新

既存の素材と独自の合成音を `Tools/FlightEffects.py` で重ねています。乱数の種、各層の開始位置、音程、減衰、ピークの調整は同スクリプトに記載しています。新しい外部素材は使用していません。

| 用途 | 制作上の区別 |
| --- | --- |
| タイトル、滝、ブースト、ドリフト | ロゴの衝撃に通過音を追加。水膜と520粒の泡、回転が上がる噴射、短い2段の加速音 |
| NOVA-A、NOVA-B | 50 msごとに異なる機関銃の発射音とボルトの戻り音。ミサイルは3連の噴射 |
| BOLT-A、BOLT-B | 遠ざかる単発の噴射と、放電直後に金属が響くレール砲 |
| WISP-A、WISP-B | 5方向に広がる拡散音。ビームは起動と1.5秒周期の持続音 |
| TITAN-A、TITAN-B | 砲身が戻る重い爆発弾と、2つのパルスを重ねた高威力弾 |
| 命中、損傷、空撃ち | 的はガラス質、敵機は金属の2連打。被弾は装甲の低い響き、壁は摩擦、空撃ちは引き金の戻り |
| 後方接近、低耐久、射撃過熱、共通エネルギー過熱 | 高低2組、ゆっくり下がる2音、3段下降とラッチ、回転低下と排気の順に区別 |

プロジェクト直下で `python Tools/FlightEffects.py` を実行すると48 kHzモノラルの収録WAVを出力します。Python 3.12、NumPy 2.3.5で検証しました。レース中の音量制御と再生条件は `Assets/Scripts/SoundFx.cs` にあります。
