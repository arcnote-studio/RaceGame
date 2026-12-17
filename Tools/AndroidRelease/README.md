# Android版の広告と買い切り

実機確認用APKではAdMobのテスト広告を有効にする。Web試遊版とUnityエディターには広告SDK、同意画面、購入ボタンを入れない。配布物の更新には毎回ビルド依頼が必要。

## 広告のタイミング

- 通常レース、連戦の各戦、1周練習が対象。自機が完走してリザルトを表示した後、メニュー、再戦、次戦へ移る時に最大1回だけ全画面広告を表示する。
- 未完走、中断、ポーズからのやり直し、ゴール演出、リザルトの再描画、ラップ確認では表示しない。未読込、同意条件を満たさない場合、表示失敗の際は、そのまま次に進む。遅れて届いた広告が走行を中断することはない。
- `Assets/Scripts/ResultExit.cs` が1レース1回の判定を行う。`AndroidRaceAds.cs` から `RaceAds.java` を呼ぶ。UMPの同意確認はメニューで行い、レース開始時に広告を先読みする。設定の「プライバシー」からプライバシーポリシーを開ける。同意の変更に対応する地域には「データの設定」も表示する。公開文面は `docs/privacy/index.html` にある。

## Android配布物

Unity 6000.3.25f1のAndroidモジュールで、プロジェクト直下から `unity run . --timeout 2400 -- -buildTarget Android -executeMethod SkyAndroidBuild.Build` を実行する。ビルド専用の環境変数を設定する。ARM64、IL2CPP、min SDK 25、target SDK 36。Google Mobile Ads 25.5.0とUMP 4.0.0はAndroid用Gradleプロジェクトにだけ追加する。

|環境変数|設定|
|---|---|
|`SGR_FORMAT`、`SGR_OUTPUT`|`apk` または `aab` と、拡張子が対応する絶対パス|
|`SGR_TREATMENT`|対象に合わせて `CHILD`、`TEEN`、`UNSPECIFIED` のいずれか。広告の上限はG|
|`SGR_ADMOB_APP`、`SGR_ADMOB_UNIT`|省略するとGoogleのAndroid用サンプルアプリとデモ広告枠を使う。自分のアプリと枠を使う場合は必ず同じアプリの組み合わせを渡す|
|`SGR_TEST_VERSION`|自分の広告枠を使用する際に、AdMobで該当バージョンのテストモードが有効なことを確認してからバージョン名を設定する。設定値だけではテストモードにならない|
|`SGR_STORE_FILE`、`SGR_STORE_PASS`|提出用AABにはアップロード鍵とパスワードが必須。別名は `upload`。秘密情報はビルド時だけ渡し、リポジトリ、コマンドライン、ログに保存しない|

APKは署名、マニフェスト、16KB境界と起動を確認する。AABはアップロード鍵の署名とbundletoolの検証を行う。Play Consoleの広告の有無、広告ID、データセーフティ、対象年齢、プライバシーポリシーを実装に合わせる。テスト期間中に実広告のクリックやインプレッションを発生させない。本番公開時にはデモIDを使わず、AdMob側の設定とビルド設定を見直す。

## 広告非表示の購入はGO待ち

`Runtime` と `after-go.patch` はUnityのインポート対象外で、現在のAndroidビルドに課金は含まれない。商品登録、実決済、購入表示も未接続。

- Google Playの非消費型商品 `remove_ads` で広告を非表示にする。日本の価格は550円。起動時と「購入を復元」で履歴を照会し、確認中、保留中、確認失敗、購入済みの場合は広告を出さない。
- 接続時はPlay Consoleで商品と価格を設定し、購入の検証、付与、確認通知、再照会を実装する。Unity IAPを使用する場合は5系の対応APIと検証用公開鍵を確認する。既存のAndroid広告処理はそのまま使用する。
- `git apply --check Tools/AndroidRelease/after-go.patch` で購入処理の差分を点検する。接続後に購入画面の文字をフォントに追加する。ライセンステスターとテスト用決済で、購入、取消、保留、再起動、再インストール、復元、返金、オフラインを検証する。

## 検査と参照先

`python Tools/AndroidRelease/check.py --fonts` は一時フォルダで広告条件と将来の購入状態、画面の文字を検査する。Unity付属のMonoとfontTools、保存済みフォント原本を使用する。実際の広告表示、Google Playの決済は別途Androidで確認する。

[テスト広告](https://developers.google.com/admob/android/test-ads?hl=ja) ・ [インタースティシャル](https://developers.google.com/admob/android/interstitial?hl=ja) ・ [同意管理](https://developers.google.com/admob/android/privacy?hl=ja) ・ [データ開示](https://developers.google.com/admob/android/privacy/play-data-disclosure?hl=ja) ・ [Google Play課金のテスト](https://developer.android.com/google/play/billing/test?hl=ja)
