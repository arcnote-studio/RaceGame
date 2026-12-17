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

2026年12月17日に Sci-Fi Sounds 1.0 から警告音用の4点を追加し、同梱の License.txt を確認しました。`Tools/FlightEffects.py` の `warnings()` で各素材と合成音を重ねています。

| ゲーム内の警告 | 収録素材 | 長さ |
| --- | --- | --- |
| 後方接近（RearAlert） | engineCircular_002 | 432ms |
| 耐久低下（HullLow） | impactMetal_003、spaceEngineLow_001 | 815ms |
| 射撃過熱（GunHot） | mechanical1、clank1、impactPlate_medium_001 | 415ms |
| エネルギー過熱（Vent） | mechanical1、spaceEngineLarge_003 | 664ms |

プロジェクトのルートで `python Tools/FlightEffects.py` を実行すると、上の WAV と合成音を混ぜた効果音が `Assets/Resources/RaceAudio/` に出力されます。制作環境は Python 3.12 と NumPy 2.3.5 です。配信データに入るのはミックス後の音です。
