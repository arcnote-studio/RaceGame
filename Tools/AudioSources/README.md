# 効果音の素材

## 追加の効果音素材

次の5点は各配布ページで [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/deed.ja) と確認した素材です。2026年12月16日に入手しました。

| 配布ページ | 作者 | 使用したファイル |
| --- | --- | --- |
| [Glass Break](https://opengameart.org/content/glass-break) | Till Behrend | glass_breaking.wav |
| [Mechanical Explosion](https://opengameart.org/content/mechanical-explosion) | Spring Spring | mechanical_explosion.wav |
| [Mechanical Sounds](https://opengameart.org/content/mechanical-sounds) | Brian MacIntosh | clank1.wav、mechanical1.wav、rattle1.wav |

元のWAVを `ffmpeg -i 入力.wav -ac 1 -ar 48000 -c:a pcm_s16le -map_metadata -1 出力.wav` で変換し、元と同名で収録。ゲームに使うのは残響や音程、減衰を調整して合成した音です。

試聴用の48.5秒分は、プロジェクト直下で再生成のあとに `python -c "from Tools.FlightEffects import audition; audition('Logs/SGRFxPreview.wav')"` で作れます。MP3への変換は48 kHz、モノラル、192 kbpsです。

Kenney の各パッケージに同梱された License.txt で CC0 1.0、商用利用可、クレジット任意と確認しています。

| 配布元 | パッケージ内の Audio フォルダから使用した素材 |
| --- | --- |
| [Sci-Fi Sounds](https://kenney.nl/assets/sci-fi-sounds) | explosionCrunch_000.ogg、explosionCrunch_002.ogg、lowFrequency_explosion_000.ogg、thrusterFire_002.ogg、impactMetal_003.ogg |
| [Impact Sounds](https://kenney.nl/assets/impact-sounds) | impactPlate_heavy_002.ogg、impactPlate_medium_001.ogg |

配布元の Ogg ファイルを同名の 48 kHz・16 bit・モノラル WAV に変換しました。再変換する場合は各素材に `ffmpeg -i 入力.ogg -ac 1 -ar 48000 -c:a pcm_s16le -map_metadata -1 出力.wav` を使います。

プロジェクト直下で `python Tools/FlightEffects.py` を実行すると48 kHzモノラルの収録WAVを出力します。Python 3.12、NumPy 2.3.5、SciPy 1.17.0、SoundFile 0.13.1で検証しました。レース中の音量制御と再生条件は `Assets/Scripts/SoundFx.cs` にあります。

## 2026年12月30日　武器別の命中音と被弾音

| 発射側の武器 | 敵機に命中 | 自機に被弾 |
| --- | --- | --- |
| 機関銃、拡散弾、爆発弾、レール砲、高威力弾 | S27 `RivalHits/Pair*` | S28 `HullHit` |
| 長距離・広角ミサイル | S37 `MissileHit` | S38 `HullMissile` |
| ビーム | S39 `BeamHit` | S40 `HullBeam` |

- S27は次項の手順で生成します。WebGLの圧縮で打撃の頭が弱くなるのを避けるため、主音の立ち上がりを先頭から14 msに移し、最初の80 msを基準に合成音の音量を引き上げました。
- S27では、94 Hz以下の低域を整理して金属の響きを残し、発音ごとに2音を20 msずらしています。機銃が50 ms間隔で当たるときは2発目以降を初弾の30%にしています。爆発が始まったら鳴り終わっていない金属音だけを30%まで下げ、最後の120 msで元の音量に戻します。
- 残り5点は `python -c "from Tools.FlightEffects import weapon_impacts; weapon_impacts()"` で生成します。射撃の被弾には impactPlate_medium_001、impactMetal_003、rattle1 と合成音を使用。ビームは音程を急降下させた合成音とノイズで放電を表現し、自機側に低い振動を加えました。
- ミサイルは既存の撃墜音 `Blast.wav`（2.135秒）を23 msから読み、低中域の衝撃を強めて余韻を短くします。敵機と的には1.08倍速で explosionCrunch_002 を加えた676 msの音、自機には0.91倍速で impactPlate_heavy_002 と rattle1 を加えた748 msの音を使います。全体の再生成では同じスクリプトが先に Blast を作ります。元の撃墜音に変更はありません。
- 長距離・広角ミサイルが的を一発で壊しても着弾音は1回だけ鳴ります。ライバルを撃墜した場合と自機が墜落した場合は長い撃墜音に切り替えます。ロールで避けた爆風は小さく再生します。NIGHT RAIDの対空砲は射撃、迎撃弾はミサイルの被弾音です。ほかの武器で的を撃ったときと壁に当たったときの音は従来どおりです。

## 2026年12月29日　敵機への命中音（S27）

[効果音ラボ「機械・乗り物」](https://soundeffect-lab.info/sound/machine/) の「ロボット・メカ」から、下記の6音を使用。[利用規約](https://soundeffect-lab.info/agreement/)に従い、原音と合成した単体素材は公開リポジトリに置かず、ゲームに組み込んで配信します。

| 番号 | 素材名 | 生成時のファイル名 | SHA-256先頭16桁 |
| --- | --- | --- | --- |
| 1 | ロボットを殴る1 | `machine-hit1.mp3` | `5db2ca4d6acffb1f` |
| 2 | ロボットを殴る2 | `machine-hit2.mp3` | `f805c6d5a2107dc7` |
| 3 | ロボットを殴る3 | `machine-hit3.mp3` | `8774eca27e1f6872` |
| 4 | ロボットを強く殴る1 | `machine-hard-hit1.mp3` | `948a464be861c7b0` |
| 5 | ロボットを強く殴る2 | `machine-hard-hit2.mp3` | `82ec7733da9e534c` |
| 6 | ロボットを強く殴る3 | `machine-hard-hit3.mp3` | `2afeedc91f4b5462` |

### 再生成

6音を表のファイル名で同じフォルダに置き、プロジェクト直下で次を実行します。生成した15点のいずれかが欠けている場合はビルド前検査で止まります。

```sh
python -c "from Tools.FlightEffects import save_rival_impact; save_rival_impact('元音源のフォルダ')"
```

- モノラル48 kHzにそろえ、異なる2音を全組み合わせで合成します。`Assets/Resources/RaceAudio/RivalHits/Pair25.wav` は番号2と5の組み合わせです。
- 先に鳴る音と20 ms後に重ねる音の比率は、最初の80 msの実効値をそろえてから100対84。117 msから余韻を絞り、536 msで終わります。音程と速度は原音どおりです。
- 再生時はゲーム進行と独立した乱数で最初は15通り、次からは直前と異なる14通りから等確率で選びます。反射音も同じ合成音を使用。連続命中と撃墜時の音量は上の12月30日分を参照してください。
- 旧S27の2音は更新前のGit履歴とローカルの試聴ページに残しています。12月29日時点では夜間の対空砲に使う `ContactBurst.wav`、的、自機の被弾音を変更していません。

## 2026年12月26日　旧S27の素材記録

- `Freesound/ArmourCB.wav` は試聴で選んだ重装甲の衝突（C）に車体のへこみ（B）を振幅比100対25で重ね、C単体の信号エネルギーにそろえた331 msの素材です。48 kHz・16 bit・モノラル、SHA-256先頭16桁は `83c21e1efa486026` です。
- `Contact.wav` の旧版ではこの素材に従来の金属音を振幅20%で重ねました。両方とも冒頭に14 msの無音があるため追加の遅延はありません。全長は652 msです。
- `ContactBurst.wav` は従来の小爆発を振幅20%で収録します。当時は通常命中時だけ同時に鳴らしていました。

使用した録音と効果音は配布ページで [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) の表示を確認しました。ハッシュは入手した高音質プレビュー音源のSHA-256先頭16桁です。

| Freesound 作者と音源番号 | 使用した音 | ハッシュ |
| --- | --- | --- |
| [Lunardrive / 48980](https://freesound.org/people/Lunardrive/sounds/48980/) | 工業用金属扉が閉まる音 | 7a798e55207d20dd |
| [Unstableuranium / 98867](https://freesound.org/people/Unstableuranium/sounds/98867/) | 重い金属が落ちる音 | 68b9ca2cdb3f24d0 |
| [newagesoup / 335976](https://freesound.org/people/newagesoup/sounds/335976/) | 金属製の門と支柱の衝突 | 711ee4a606a7e593 |
| [SamsterBirdies / 587443](https://freesound.org/people/SamsterBirdies/sounds/587443/) | 落下した金属片 | 81f7685390fe1e17 |
| [grizzlypwn / 347949](https://freesound.org/people/grizzlypwn/sounds/347949/) | 金属扉の衝突 | ef3f362edc6daebe |
| [dbspin / 396686](https://freesound.org/people/dbspin/sounds/396686/) | 車体を叩く音 | 54990392b8af1714 |
| [squareal / 237375](https://freesound.org/people/squareal/sounds/237375/) | 金属製キャビネットと破片の衝突を組み合わせた効果音 | 6587ffc83281ecea |
| [vumseplutten1709 / 372185](https://freesound.org/people/vumseplutten1709/sounds/372185/) | 鋼板への着弾 | 97b348a894dd7193 |

## 2026年12月20日　的の命中音と敵機の旧命中音

S25（的・Tag.wav）には bart の録音を使用しています。各配布ページで [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/deed.ja) を確認しました。保管場所は `OpenGameArt` です。鉄板と鋳鉄は使用箇所を含む先頭400 msのみを原音のサンプルレートと精度で保存しています。ハッシュは配布ファイルの展開後、切り出し前のSHA-256先頭16桁です。

| 配布元 | 録音 | ハッシュ | 保存名 |
| --- | --- | --- | --- |
| [Metal clang sounds](https://opengameart.org/content/metal-clang-sounds) | clang - Marker #3.wav | a79a0f929587c8b1 | clang03.wav |
| [33 metal clang sounds from cast iron pans](https://opengameart.org/content/33-metal-clang-sounds-cast-iron-pans) | cast iron clangs - Marker #11.wav | 19d6b9dd9fafe8dc | iron11.wav |
| 同上 | cast iron clangs - Marker #15.wav | 0027ddf1b4d3e2c3 | iron15.wav |

旧S27の金属音部分には下記のCC0音源を使用しました。SoundFileで各チャンネルの平均を取り、SciPyの `resample_poly` で48 kHzに変換。表の区間を原速の24 bitモノラルで `OpenGameArt` に保存しました。ハッシュは配布ファイルの展開後、切り出し前のSHA-256先頭16桁です。

| 作者と配布元 | 録音 | 開始位置と長さ | ハッシュ | 保存名 |
| --- | --- | --- | --- | --- |
| [bart / Metal clang sounds](https://opengameart.org/content/metal-clang-sounds) | clang - Marker #6.wav | 59 msから638 ms | d600a5e3c93b0ea8 | clang06.wav |
| [rubberduck / 75 CC0 breaking, falling, hit sfx](https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx) | bfh1_metal_falling_01.ogg | 170 msから635 ms | 7071a56807c7ccf3 | metal_falling_01.wav |
| [Black Lodge Games / 27 Metal Audio Samples](https://opengameart.org/content/27-metal-audio-samples-sfx) | rapid_clangs_01_44k_32bit_stereo.wav | 143 msから350 ms | ed822a8a1ee7a257 | rapid_clangs_01.wav |

- S25（的・Tag.wav）は鉄の打音に鋳鉄の衝突を重ね、68 ms後に短い跳ね返りを入れた229 msの音です。
- 旧S27の金属音は低い打撃に3 ms後から金属の跳ね返りを重ね、56 ms後から連続する金属の響きを60％の速さで再生します。各録音の先頭0.75 msをフェードインし、最後の100 msで音量を下げます。全長は652 msです。自機が敵機に連続して命中させた場合、直前の命中から250 ms以内は間隔に応じて次の命中音を抑えます。
- `ContactBurst.wav` はKenneyの `explosionCrunch_000.wav` とSpring Springの `mechanical_explosion.wav` を使い、先頭14 msの保護区間と108 msの遅れを経て305 msの小爆発を鳴らします。処理は `FlightEffects.py` の `save_flak_report` に残しています。
- S25の音量やフェードの長さは `impacts` と `metal_impact` で指定しています。

## 2026年12月20日　NOVA-A 機関砲の連射

[Patrick Dionne / Green Bay fires MK-46 30mm gun](https://www.dvidshub.net/video/480034/green-bay-fires-mk-46-30mm-gun) の7.324〜9.780秒に含まれる7発とその余韻を使用しています。DVIDSの PUBLIC DOMAIN 表記と[配布条件](https://www.dvidshub.net/about/copyright)を確認し、[配布用の音源クレジット](../../Assets/StreamingAssets/AudioCredits.txt)に掲載しました。

DOD_103592374の1024×576、1769k版の第1音声を先頭からFFmpegで48 kHzモノラル16 bit PCMに変換し、351552〜469440サンプル（末尾を含まない）を `DVIDS/MK46_480034.wav` として保存しました。SHA-256先頭16桁は `e79e8c56e34b099c` です。

| 番号 | ファイル | 動画の区間 | ゲーム内での再生 |
| --- | --- | --- | --- |
| S14 | ShotRAPID.wav | 7.324〜7.644秒 | 初弾。短押しではこの1発を再生 |
| S15 | RapidB.wav | 7.644〜9.470秒 | 長押しで続く6発。この区間だけを繰り返す |
| S16 | RapidC.wav | 9.470〜9.780秒 | 連射を終えたときの余韻 |

`Tools/FlightEffects.py` の `rapid_fire` で3区間を切り出し、冒頭3 msと末尾6 ms（S16のみ125 ms）をフェードします。速度・音程・音の間隔は原音を維持しています。`rapid_preview` で長押しを再現できます。

`Assets/Scripts/SoundFx.cs` は発射が成立したときに初弾を鳴らし、その後は長押しと発射継続を確認して録音を再生します。弾の発射判定は従来どおり50 ms間隔です。射撃音の音量は効果音チャンネルの0.32倍を基本とし、ほかの音と重なる場面ではゲーム内の音量制御が適用されます。

## 2026年12月26日　警告・通知の6点

試聴時の波形をそのまま採用しました。再生成はプロジェクト直下で `python -c "from Tools.FlightEffects import save_cockpit; save_cockpit()"` を実行します。48 kHz・16 bit・モノラルで、長さにはWebGL用の先頭14 msの無音を含みます。下記の録音は冒頭に記載したCC0素材です。

| 番号 | ファイル | 長さ | 合成音と使用録音 |
| --- | --- | ---: | --- |
| S12 | Ready.wav | 345 ms | 上昇音と mechanical1.wav |
| S32 | Dry.wav | 286 ms | 2回のクリックと mechanical1.wav、rattle1.wav |
| S33 | RearAlert.wav | 420 ms | 敵弾接近を知らせる4連の電子音 |
| S34 | HullLow.wav | 745 ms | HP低下を知らせる低いブザー2回 |
| S35 | GunHot.wav | 446 ms | 短いブザー2回と冷却音、mechanical1.wav |
| S36 | Vent.wav | 779 ms | 回転低下と排気音、thrusterFire_002.wav、mechanical1.wav |

## 単独の素材を使用する5点

次の5点は配布ページで [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/deed.ja) を確認した素材です。KenneyのSci-fi Soundsは同梱のLicense.txtでも確認しました。原音を配布元別のフォルダに保存しています。ハッシュは原音のSHA-256の先頭16桁です。

| 番号 | 用途 | 出典 | ファイル名 | ハッシュ | 先頭カット | 収録時間 | 収録先 |
| --- | --- | --- | --- | --- | ---: | ---: | --- |
| S08 | 滝の水しぶき | [Joseph SARDIN / BigSoundBank, Splash, Big #3](https://bigsoundbank.com/splash-big-3-s1521.html) | BigSoundBank/1521.flac | f73dbea09e51d713 | 407 ms | 1,066 ms | Spray.wav |
| S20 | 拡散弾 | [Kenney / sci-fi-sounds](https://kenney.nl/assets/sci-fi-sounds) | laserSmall_003.ogg | cfa4391ca280933f | 0 ms | 302 ms | ShotWIDE.wav |
| S21 | ビーム起動 | [Kenney / sci-fi-sounds](https://kenney.nl/assets/sci-fi-sounds) | laserRetro_002.ogg | df6112dc4eba5444 | 0 ms | 269 ms | BeamStart.wav |
| S24 | 高威力弾 | [Kenney / sci-fi-sounds](https://kenney.nl/assets/sci-fi-sounds) | laserLarge_001.ogg | e678aca631495b7d | 0 ms | 310 ms | ShotSURGE.wav |
| S28 | 自機の被弾 | [rubberduck / 75 CC0 breaking, falling, hit sfx](https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx) | bfh1_metal_falling_02.ogg | e40e73a05a9b1ae7 | 18 ms | 588 ms | HullHit.wav |

`Tools/FlightEffects.py` の `use_recording` でS08以外の4点をモノラル化し、音程と再生速度を保って48 kHz・16 bitに変換します。WebGL版で冒頭の約12 msが弱くなるため、収録時間には先頭の無音14 msを含めています。使用箇所の音量を調整し、末尾10 msをフェードします。別の音を合成したり重ねたりする処理はありません。

- S08は同じスクリプトの waterfall() で再生成できます。[原音](https://bigsoundbank.com/UPLOAD/flac/1521.flac) は48 kHz・24 bitモノラルのCC0録音です。水に物が当たる最初の衝撃を外し、155 Hzのハイパスフィルターと音量調整で水流から余韻までをつなぎました。音程・速度は原音のままです。ゲーム内では効果音の設定に0.66を掛け、1周につき1回再生します。
- S21の起動音に続くS22の照射ループは変更していません。
- S28は金属が落ちて何度もぶつかる音です。rubberduckの `sfx_breaking_and_falling.zip` に収録されています。
- 旧S32用に保管した [SpringySpringo / Gun reload sounds](https://opengameart.org/content/gun-reload-sounds) の `shotguncock_0.wav`（CC0、ハッシュ先頭16桁 `33e007321ba83301`）は現在の空撃ちには使用していません。
