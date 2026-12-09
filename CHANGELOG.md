# CHANGELOG

## v0.34.1（2026-12-09）


- **KB7・KP7：キー入力が5秒以上止まったときに更新。マウス操作では待機しません。**
- **MC7：マウス操作が5秒以上止まったときに更新。キー入力では待機しません。**
- 天気・カレンダー・情報表示の画像転送と、使用率・温度の自動送信に適用します。画像の保留は約10秒間隔、使用率・温度は約5秒間隔で再確認します。
- 変更した枠だけの更新、同じ画像の転送省略、既存の自動更新オン／オフ設定は維持します。
- 待機理由を入力の種類に合わせて表示。追加の説明も9言語に対応しています。
- スリープ中は保留し、復帰後は5秒間待ちます。入力通知の登録失敗時は該当する種類の更新を保留します。
- Windowsの入力通知のヘッダーから種類と最終時刻だけを判定。キーの文字、マウスの座標、操作履歴は読み取り・保存せず、キーフックや高速ポーリングも使いません。

## ダウンロード

- `DisplayDesk-v0.34.1-windows-x64.zip`：すべて展開して `DisplayDesk/DisplayDesk.exe` を起動。
- `DisplayDesk-v0.34.1-source.zip`：対応するソース、ビルド入力、第三者ライセンス。
- `SHA256SUMS.txt`：ZIPのSHA-256。

旧版をタスクトレイから終了してから新版を起動してください。EXEと同梱DLLは同じ構成で使ってください。更新前の個人設定は手元に保持してください。配布ZIPには個人設定・APIキー・WebView2のユーザーデータを含めていません。

## 確認状況

ネイティブ検査61件、種類別の待機表示、9言語の表示・翻訳検査、6モジュールのビルド構成検査が通過しています。Windowsの入力通知登録も確認しました。テスト中に本体への画像・設定の書き込みやキー送信は行っていません。実機の入力遅延や電力削減率を測定したものではありません。

非公式・開発中のWindows x64向けユーティリティーです。Swarm IIの全機能を代替するものではなく、すべての機器・FWでの動作を保証しません。ヘッドセットの音声編集アプリとは別のリポジトリです。

## English

Automatic display updates now wait only for the relevant input category: keyboard displays require five seconds without keyboard input; mouse displays require five seconds without mouse activity. Activity from the other category does not postpone an update. This applies to managed image transfers and CPU/RAM/GPU metric delivery. Pending images are rechecked about every ten seconds; metrics about every five seconds. Startup/resume grace and fail-closed registration handling are retained. Only input-header categories and timestamps are used; no key contents, pointer coordinates, input history, hooks or high-frequency polling.

Experimental Windows x64 release. Includes source and third-party notices. No personal configuration or API credentials are distributed.



## v0.34.0（2026-11-27）

Turtle Beach 非公式ディスプレイエディターのWindows向け開発版です。プレリリースとしての公開を想定しています。

## v0.28.0からの主な変更

- 「自動更新・常駐」で保存済みの天気・カレンダー・為替・株価・ニュース・許可済みモジュール・時計・使用率送信を一括で有効化／停止。
- 情報更新の開始をずらして同時処理を抑制。保存済みの地域、画像の見た目、表示先は保持。
- 本体風プレビューからの枠選択と、拡大表示から編集への移動を改善。実アプリの保護ポリシーでクリック領域が無効になる問題を修正。
- 背景設定とボリュームミキサーを独立した画面へ分離。ダークモードの選択メニューの視認性を修正。
- 為替枠のタッチで、本体へ反映済みのレートをコピーし、換算電卓を開く機能を追加。
- KB7の枠ごとに時計／カウントダウンを設定。白・赤の文字色、時計の15秒単位などの外周表示、タイマーの進捗表示を追加。

## ダウンロード

- `DisplayDesk-v0.34.0-windows-x64.zip`：Windows向け実行ファイルとライブラリ。展開して `DisplayDesk/DisplayDesk.exe` を起動してください。
- `DisplayDesk-v0.34.0-source.zip`：対応するソース一式、ビルド入力、ライセンス、README。
- `SHA256SUMS.txt`：上記2ファイルのSHA-256。

旧版はタスクトレイから終了してから新版を起動してください。EXE単体ではなく、同梱DLLなどを同じ構成で使ってください。更新前の個人設定は手元に保持してください。配布物には個人設定やAPIキーを含めていません。

## 確認状況と制約

ネイティブ検査61件、画面・構成検査48件、ローカルHTTP検査、換算電卓の画面検査が通過しています。テスト用データで一括操作・設定保持・未許可モジュール拒否・項目別エラー継続を確認し、ブラウザー確認用画面でも操作とダーク表示を確認しています。これらはすべての機器・FW・接続方式での実機動作を保証するものではありません。

- 開発中の非公式ソフトウェアであり、Swarm IIの全機能を代替しません。
- Windows x64向け。Linux・macOSは動作未確認です。
- MC7カスタム画像のタッチ操作には実機での未確認部分があります。
- 天気・予定などは主に画像として本体へ保存します。同じ画像は再送せず、入力が落ち着いてから変更した枠を更新しますが、入力への影響や保存領域の耐久性を保証するものではありません。
- 画像付き操作や自動更新にはアプリの常駐が必要です。情報更新の自動設定は保存しますが、時計・使用率送信・タッチ受信の有効状態はその起動中の状態です。
- GIF自動再生、FW更新・改変機能は提供していません。
- APIやモジュールには個別の設定・許可が必要です。一括操作で新しい権限は許可しません。

ソースに含むライセンスと第三者通知を保持しています。対象製品・利用するライブラリの権利は各権利者に帰属します。
