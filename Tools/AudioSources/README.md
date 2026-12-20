# 効果音の素材

## 追加の効果音素材

次の5点は各配布ページで [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/deed.ja) と確認した素材です。2026年12月16日に入手しました。

| 配布ページ | 作者 | 使用したファイル |
| --- | --- | --- |
| [Glass Break](https://opengameart.org/content/glass-break) | Till Behrend | glass_breaking.wav |
| [Mechanical Explosion](https://opengameart.org/content/mechanical-explosion) | Spring Spring | mechanical_explosion.wav |
| [Mechanical Sounds](https://opengameart.org/content/mechanical-sounds) | Brian MacIntosh | clank1.wav、mechanical1.wav、rattle1.wav |

元のWAVを `ffmpeg -i 入力.wav -ac 1 -ar 48000 -c:a pcm_s16le -map_metadata -1 出力.wav` で変換し、元と同名で収録。ゲームに使うのは残響や音程、減衰を調整して合成した音です。

試聴用の42秒分は、プロジェクト直下で再生成のあとに `python -c "from Tools.FlightEffects import audition; audition('Logs/SGRFxPreview.wav')"` で作れます。MP3への変換は48 kHz、モノラル、192 kbpsです。

Kenney の各パッケージに同梱された License.txt で CC0 1.0、商用利用可、クレジット任意と確認しています。

| 配布元 | パッケージ内の Audio フォルダから使用した素材 |
| --- | --- |
| [Sci-Fi Sounds](https://kenney.nl/assets/sci-fi-sounds) | explosionCrunch_000.ogg、explosionCrunch_002.ogg、lowFrequency_explosion_000.ogg、thrusterFire_002.ogg、impactMetal_003.ogg |
| [Impact Sounds](https://kenney.nl/assets/impact-sounds) | impactPlate_heavy_002.ogg、impactPlate_medium_001.ogg |

配布元の Ogg ファイルを同名の 48 kHz・16 bit・モノラル WAV に変換しました。再変換する場合は各素材に `ffmpeg -i 入力.ogg -ac 1 -ar 48000 -c:a pcm_s16le -map_metadata -1 出力.wav` を使います。

プロジェクト直下で `python Tools/FlightEffects.py` を実行すると48 kHzモノラルの収録WAVを出力します。Python 3.12、NumPy 2.3.5、SciPy 1.17.0、SoundFile 0.13.1で検証しました。レース中の音量制御と再生条件は `Assets/Scripts/SoundFx.cs` にあります。

## 2026年12月20日　的と敵機への命中音

bart の録音を使用しています。各配布ページで [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/deed.ja) を確認しました。保管場所は `OpenGameArt` です。鉄板と鋳鉄は使用箇所を含む先頭400 msのみを原音のサンプルレートと精度で保存し、工具の録音は既存の原音を共用しています。ハッシュは配布ファイルの展開後、切り出し前のSHA-256先頭16桁です。

| 配布元 | 録音 | ハッシュ | 保存名 |
| --- | --- | --- | --- |
| [Metal clang sounds](https://opengameart.org/content/metal-clang-sounds) | clang - Marker #3.wav | a79a0f929587c8b1 | clang03.wav |
| 同上 | clang - Marker #4.wav | 9291bc2454489447 | clang04.wav |
| [33 metal clang sounds from cast iron pans](https://opengameart.org/content/33-metal-clang-sounds-cast-iron-pans) | cast iron clangs - Marker #8.wav | cba3a32e42dc190e | iron08.wav |
| 同上 | cast iron clangs - Marker #11.wav | 19d6b9dd9fafe8dc | iron11.wav |
| 同上 | cast iron clangs - Marker #15.wav | 0027ddf1b4d3e2c3 | iron15.wav |
| [68 Workshop Sounds](https://opengameart.org/content/68-workshop-sounds) | workshop - metal clatter.wav | f865e07fa7df79b1 | 同名 |

- S25（的・Tag.wav）は鉄の打音に鋳鉄の衝突を重ね、68 ms後に短い跳ね返りを入れた229 msの音です。
- S27（敵機・Contact.wav）は同時に鳴る2音に、34 ms後に工具がぶつかる音、93 ms後に鋳鉄の跳ね返りを添えた344 msの音です。
- `FlightEffects.py` の `metal_impact` は原音の速度を維持し、先頭14 msをWebGL用の無音、末尾25 msをフェードにします。音量と時刻は `impacts` で指定します。

## 2026年12月20日　NOVA-A 機関銃の連射

S14〜S16には下記3点を使用しています。配布元の [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/deed.ja) 表記を確認し、SFX Freeで配布されたMP3を `Freesound` に保存しました。ハッシュは各ファイルのSHA-256先頭16桁です。

| 作者と原音 | 配布ページ | ハッシュ | 保存名 |
| --- | --- | --- | --- |
| [alienbomb / heavy.burst.wav](https://freesound.org/people/alienbomb/sounds/39071/) | [Heavy Machine Gun Burst](https://sfxfree.com/sound/fs-39071-heavy-machine-gun-burst) | 74b7e108e9d6b8d9 | HeavyBurst_39071.mp3 |
| [Sheyvan / Impact: Metal 1](https://freesound.org/people/Sheyvan/sounds/475221/) | [Heavy Metal Door Slam](https://sfxfree.com/sound/fs-475221-heavy-metal-door-slam) | 34bdc3c5ead33c55 | MetalImpact_475221.mp3 |
| [vestibule-door / Industrial Press](https://freesound.org/people/vestibule-door/sounds/668993/) | [Heavy Industrial Metal Press](https://sfxfree.com/sound/fs-668993-heavy-industrial-metal-press) | 95f5031f276b6fb5 | MetalPress_668993.mp3 |

`Tools/FlightEffects.py` の `rapid_fire` で48 kHzモノラルに変換し、重機関銃の2、116、226 ms地点から別々の発射音を取り出します。速度は0.86倍。同時に金属の衝撃音（13 ms地点）、6 ms遅れてプレスの打音（336 ms地点）を0.80倍速で重ねます。先頭14 msはWebGL用の無音、実音は42 msです。

ゲームは50 msごとに ShotRAPID、RapidB、RapidC の順で発射します。持続的な連射で3発ごとの強弱が出ないよう、各発の50 msあたりの実効値を0.171にそろえました。

## 単独の素材を使用する6点

次の6点は配布ページで [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/deed.ja) を確認した素材です。KenneyのSci-fi Soundsは同梱のLicense.txtでも確認しました。原音を配布元別のフォルダに保存しています。ハッシュは原音のSHA-256の先頭16桁です。

| 番号 | 用途 | 出典 | ファイル名 | ハッシュ | 先頭カット | 収録時間 | 収録先 |
| --- | --- | --- | --- | --- | ---: | ---: | --- |
| S08 | 滝の水しぶき | [rubberduck / 40 Water, Splash & Slime SFX](https://opengameart.org/content/40-cc0-water-splash-slime-sfx) | splash_08.ogg | fd4c9c8fbfe4ac73 | 17 ms | 680 ms | Spray.wav |
| S20 | 拡散弾 | [Kenney / sci-fi-sounds](https://kenney.nl/assets/sci-fi-sounds) | laserSmall_003.ogg | cfa4391ca280933f | 0 ms | 302 ms | ShotWIDE.wav |
| S21 | ビーム起動 | [Kenney / sci-fi-sounds](https://kenney.nl/assets/sci-fi-sounds) | laserRetro_002.ogg | df6112dc4eba5444 | 0 ms | 269 ms | BeamStart.wav |
| S24 | 高威力弾 | [Kenney / sci-fi-sounds](https://kenney.nl/assets/sci-fi-sounds) | laserLarge_001.ogg | e678aca631495b7d | 0 ms | 310 ms | ShotSURGE.wav |
| S28 | 自機の被弾 | [rubberduck / 75 CC0 breaking, falling, hit sfx](https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx) | bfh1_metal_falling_02.ogg | e40e73a05a9b1ae7 | 18 ms | 588 ms | HullHit.wav |
| S32 | 空撃ち | [SpringySpringo / Gun reload sounds](https://opengameart.org/content/gun-reload-sounds) | shotguncock_0.wav | 33e007321ba83301 | 78 ms | 304 ms | Dry.wav |

`Tools/FlightEffects.py` の `use_recording` で1点ずつモノラル化し、音程と再生速度を保って48 kHz・16 bitに変換します。WebGL版で冒頭の約12 msが弱くなるため、収録時間には先頭の無音14 msを含めています。使用箇所の音量を調整し、末尾10 msをフェードします。別の音を合成したり重ねたりする処理はありません。

- S21の起動音に続くS22の照射ループは変更していません。
- S28は金属が落ちて何度もぶつかる音です。rubberduckの `sfx_breaking_and_falling.zip` に収録されています。
- S32はSpringySpringoのエアソフトガン録音のうち、機構が動いて戻る箇所を使います。
