# Android版の広告と買い切りの準備

**GO待ち。未接続。** このフォルダはUnityのインポート対象外。Web試遊版、エディター、配布中のゲームには広告・同意画面・購入ボタンを入れない。GO前にパッチ適用、SDK導入、アカウント連携、商品登録、ID設定を行わない。Android配布物の生成には別途ビルド依頼が必要。

## 確定した仕様

- 通常レース、連戦の各戦、1周練習が対象。着順に関係なく、自機が完走してリザルトを表示した後、メニュー、再戦（「もう一度練習」を含む）、次戦へ移る時に最大1回だけ全画面広告を表示する。実績の閲覧、集計画面の再描画、ゴール演出では表示しない。
- 練習を含む全モードで、未完走、ポーズ中の中断・やり直し、リザルトを経由しない終了では表示しない。未読込や表示失敗ならそのまま進む。後から届いた広告が走行を中断することはない。
- Android版のGoogle Playで広告非表示を1回購入。日本価格550円。非消費型の商品ID候補は `remove_ads`。未登録。価格はPlay Consoleで設定し、取得した円価格が550円と異なる場合は販売しない。設定画面では取得価格を表示する。
- 起動時と「購入を復元」で履歴を照会。購入済み、決済保留、確認中、確認失敗の間は広告を出さない。広告を出せるのは、正しく履歴を取得して未購入と判明し、広告の同意条件を満たした場合だけ。

## GO後の作業

1. Androidの正式なアプリIDと対象年齢、配信地域を確認。Play Consoleで上記の1回限りの商品と日本の価格を設定。AdMobで対象アプリのアプリIDとインタースティシャル広告ユニットIDを確認。公開リポジトリにサービスアカウントの秘密鍵や認証情報を置かない。
2. Unity IAP 5系とGoogle Mobile Ads Unity Plugin（UMPを含む）を入れ、実際のバージョンでAPIを照合。Unity IAPの自動初期化は併用しない。Google Playの公開鍵から購入確認用の GooglePlayTangle を生成。アプリIDをプラグインに設定し、広告同意、対象年齢、プライバシー表示、データ開示を配信設定に合わせる。SDK導入後は試遊向けの自動初期化やマニフェストの混入も確認する。
3. ルートで `git apply --check Tools/AndroidRelease/after-go.patch` を確認し、適用する。Runtimeの4本だけをAssets/Scripts配下へ移す。Testsは移さない。Androidのみに `SGR_GOOGLE_PLAY` を設定。RaceSales.UnitId は空欄で出荷不可。最初はGoogleのテスト広告ユニットを使う。アプリIDと広告ユニットIDは別。
4. `python Tools/RaceFonts.py` で購入画面の文字を加えてから `python Tools/RaceFonts.py --check`。オプションの「広告」タブを横画面、左右の安全領域、戻る操作を含めて確認。試遊中のメニューには付けない。
5. 配布ビルド依頼後に実機でテスト。AdMobのテスト広告で閉じる、読み込み失敗、バックグラウンド復帰、4連戦・6連戦、進捗復元を確認。練習は完走後の「メニューへ」「もう一度練習」の両方と途中終了を確認。Google Playのテスト購入で成功、取り消し、保留からの確定、オフライン、再起動、再インストール、返金、復元を確認。署名と商品を検証してから広告停止、購入確定の順。履歴再照会により未確定の注文にも対応する。テスト中は本番広告を使わない。

## オフライン検査

Windowsのプロジェクト直下で `python Tools/AndroidRelease/check.py`。現在の3ファイルの一時コピーにだけ変更を適用し、Unity付属のMonoで結果判定と購入状態を検査する。`--fonts` を加えると、fontToolsとLibrary/RaceFontsの既存キャッシュを使い、一時フォルダで追加文字を検証する。実際のSDKやストアの動作は未検証。

- `after-go.patch` は GameBootstrap の初期化と画面移動、RaceHUD.Menus のリザルト描画、RaceHUD.Options の設定画面を変更する。シーン切替を先にロックし、実際の読込みだけを広告の終了まで待つ。
- `Runtime/ResultExit.cs` は各レースの一度きりの終了処理と購入状態。`Runtime/RaceSales.cs` はシーンをまたぐAdMobと同意処理。`Runtime/PlayRemoval.cs` は購入、照会、署名確認。`Runtime/RaceHUD.Store.cs` はメニューから開く購入と復元画面。

参照したUnity手順は implement-in-app-purchases.md、pre-check.md、path-add-iap-to-new-project.md、api-notes.md、unity-cli.md、unity-pipeline.md、build-run-test.md。SDKの導入前に[Unity IAPの初期化](https://docs.unity.com/en-us/iap/set-up-in-app-purchasing)、[商品定義](https://docs.unity.com/en-us/iap/code-catalog)、[StoreController](https://docs.unity3d.com/Packages/com.unity.purchasing@5.4/api/UnityEngine.Purchasing.StoreController.html)、[注文](https://docs.unity.com/en-us/iap/purchases)、[レシート検証](https://docs.unity.com/en-us/iap/receipt-validation)、[復元](https://docs.unity.com/en-us/iap/restore-purchases)を確認した。広告の実装は[AdMobの全画面広告](https://developers.google.com/admob/unity/interstitial)、[同意管理](https://developers.google.com/admob/unity/privacy)、[広告配置の注意点](https://support.google.com/admob/answer/6201362?hl=ja)を参照。
