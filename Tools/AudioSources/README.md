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

プロジェクト直下で `python Tools/FlightEffects.py` を実行すると48 kHzモノラルの収録WAVを出力します。Python 3.12、NumPy 2.3.5、SciPy 1.17.0、SoundFile 0.13.1で検証しました。レース中の音量制御と再生条件は `Assets/Scripts/SoundFx.cs` にあります。

## 2026年12月18日の射撃・命中・過熱音

NOVA-A は『惑星戦線 ― ブラインドフロント』で採用した Adobe Firefly のサブマシンガン音から各1発のみを使用しています。原音は同プロジェクトの `Assets/Resources/Effects` にあります。下表の区間を48 kHzのまま左右平均し、最も近い16 bit整数に丸めて保存しました。これら3点は上記のCC0素材には含まれません。

| 試聴番号 | 原音 | SHA-256の先頭16桁 | 開始位置・長さ | 切り出し素材 | 再生速度 |
| --- | --- | --- | --- | --- | --- |
| S14 | SmgBurst01.wav | 021406998a23ba27 | 56 msから81 ms分 | SmgSingle01.wav | 0.81倍 |
| S15 | SmgBurst02.wav | 48b013fa35f02cce | 44 msから57 ms分 | SmgSingle02.wav | 0.77倍 |
| S16 | SmgBurst04.wav | 7999b8b21e3836c3 | 10 msから72 ms分 | SmgSingle04.wav | 0.85倍 |

`FlightEffects.py` ではこの単発音を薄く重ね、短い破裂音と低い打音を前に出します。22〜24 ms後にボルトの戻る作動音を入れ、次の発射までに減衰させています。発射間隔は従来どおり50 msです。

- S17 は4回に分けた噴射、S19 は放電と低い衝撃です。
- S35 は同じ高さの警告音2回と蒸気、S36 は回転が落ちる発電機と停止時の作動音で区別します。

## 配布素材を単独で使う8点

S20・S21・S24は[Kenney](https://kenney.nl/)の配布素材です。各配布ページとZIPに同梱された License.txt で [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/deed.ja) を確認しました。商用ゲームに利用でき、クレジットは任意です。ZIP内の Audio フォルダから採用したOggをそのまま `Tools/AudioSources/Kenney` に保存しています。表のハッシュは原音のSHA-256の先頭16桁です。

2026年12月19日、S08・S25・S27・S28・S32に[fremaのCC0素材](https://frema.itlibra.com/en/license)を採用しました。各素材ページから取得したOggの原音を `Tools/AudioSources/frema` に保存しました。S25は短い防御音、S27は強い一撃の音、S28は低音と余韻のある爆発、S32は短いキャンセル音で区別します。

| 番号 | 用途 | 配布ページ | ファイル名 | ハッシュ | 収録先 |
| --- | --- | --- | --- | --- | --- |
| S08 | 滝の水しぶき | [frema](https://frema.itlibra.com/en/asset/se-water-splash) | se-water-splash.ogg | 77a62440f4842590 | Spray.wav |
| S20 | 拡散弾 | [Sci-fi Sounds](https://kenney.nl/assets/sci-fi-sounds) | laserSmall_003.ogg | cfa4391ca280933f | ShotWIDE.wav |
| S21 | ビーム起動 | [Digital Audio](https://kenney.nl/assets/digital-audio) | phaserUp6.ogg | 39616fbeb3cf2828 | BeamStart.wav |
| S24 | 高威力弾 | [Sci-fi Sounds](https://kenney.nl/assets/sci-fi-sounds) | laserLarge_001.ogg | e678aca631495b7d | ShotSURGE.wav |
| S25 | 的に命中 | [frema](https://frema.itlibra.com/en/asset/se-shield-block) | se-shield-block.ogg | bb5caed20e662d8c | Tag.wav |
| S27 | 敵機に命中 | [frema](https://frema.itlibra.com/en/asset/se-critical-hit) | se-critical-hit.ogg | 7e45e9b032ed788a | Contact.wav |
| S28 | 自機の被弾 | [frema](https://frema.itlibra.com/en/asset/se-explosion) | se-explosion.ogg | 7f6bdf49c4d74e5f | HullHit.wav |
| S32 | 空撃ち | [frema](https://frema.itlibra.com/en/asset/se-soft-cancel) | se-soft-cancel.ogg | 3af00e56cb4288a2 | Dry.wav |

各音は `Tools/FlightEffects.py` の `use_recording` でモノラル化し、48 kHz・16 bitで保存します。音程と再生速度を保ったままそれぞれの使用尺と音量に合わせ、末尾の10 msをフェードします。S21のみ先頭の空白を66 ms取り除いています。音の合成、別素材との重ね合わせ、残響の追加は行っていません。S22の照射ループは従来のままです。

WebGL版で先頭約12 msの音が弱くなるため、この8点は音源の前に14 msの無音を設けています。S14〜16・S35・S36は従来どおり `save_attack` で立ち上がりを14 ms後に移しています。
