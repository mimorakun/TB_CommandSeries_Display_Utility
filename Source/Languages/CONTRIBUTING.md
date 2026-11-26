# Community translations / コミュニティ翻訳

Language packs are plain UTF-8 JSON files. No compiler, API key, online translation service, or paid account is required. Copy a corrected file into the application's **Languages** folder and press **↻** beside the language selector. The source distribution contains the same files under `Source/Languages`.

## Supported locales

| File | Language |
| --- | --- |
| `ja.json` | 日本語 |
| `en.json` | English |
| `ko.json` | 한국어 |
| `zh-Hans.json` | 简体中文 |
| `zh-Hant.json` | 繁體中文 |
| `de.json` | Deutsch |
| `fr.json` | Français |
| `it.json` | Italiano |
| `es.json` | Español |

## Editing

1. Back up the file and open it in a UTF-8 text editor. Edit **values under `messages`**. Keep the Japanese keys, `locale`, and `schemaVersion` unchanged. The keys are the stable source text, not text that is written to the device.
2. Preserve placeholders exactly, including braces. Example: `"プロファイル {n}": "Profile {n}"`. Do not translate keyboard names such as `Ctrl`, `PrintScreen`, API operation IDs, program paths, or application names that should remain branded.
3. Use plain text. HTML, Markdown, scripts, images, and executable code are not interpreted. Translate a warning's full meaning, including restrictions and the need to keep the editor running. Avoid wording that claims an unverified feature works.
4. Validate from the source folder: `python Languages/check-languages.py`. To require complete translation, use `python Languages/check-languages.py --strict`. Review `coverage.json` for the shipped count; running the checker reports the actual current files.
5. Put your file in `DisplayDesk/Languages`, click ↻, and review the affected screen. Switching languages does not save device settings. A native file dialog uses the Windows display language for its operating-system controls. Tray menu text is refreshed the next time the menu opens.
6. Share the changed JSON file, or a source patch containing it and an explanation of the correction. A public repository or community upload service is **not** configured by this release. Follow the distribution's GPL-3.0 license; see the root `LICENSE`. Do not send API keys, private settings, or device backups with translations.

`source-locations.json` lists the source files associated with each extracted phrase. `language.schema.json` documents the format. Empty values are deliberately untranslated: the UI first tries English and then shows the original Japanese. Invalid or missing external files use the built-in pack. You can restore a pack by copying it from the release ZIP. You can also correct the Japanese wording in `ja.json` without recompiling.

## Current coverage

This is an initial localization release: **779 source phrases have translations in all eight non-Japanese languages**. The complete editable catalog has **1,936 extracted entries**. Main navigation, common controls, custom-image settings, volume mixer UI, and all 203 action names in the integration template list are covered. Rendered-panel tests exercise 432 language/state combinations and all 1,624 non-Japanese action options. Template descriptions, native dialogs, and diagnostic details still have untranslated text. Many detailed instructions, application-specific template descriptions, diagnostic messages, native dialogs, and text drawn inside images remain Japanese. These packs are not a claim of complete translation or native-speaker review. Empty values make those remaining tasks visible rather than silently marking Japanese text as translated. Image content and user-created labels are not automatically translated.

## 日本語の手順

アプリ横の `Languages` にある該当言語のJSONをUTF-8で開き、`messages` 内の **右側の翻訳文だけ** を直してください。左側の日本語のキー、`locale`、`schemaVersion`、`{n}` などの差し込み文字は変更しません。保存後に言語選択の横の **↻** を押すと反映されます。日本語の表現も `ja.json` で修正できます。

未翻訳の値は空欄です。画面では英語、続いて元の日本語へフォールバックします。主要779文言を8言語へ翻訳済みですが、抽出一覧1,936件の全訳ではありません。説明文・アプリ別テンプレートの詳細・診断文などには日本語が残ります。翻訳一覧・修正手順・検査ツールを同梱しています。公開リポジトリや自動投稿先はまだ作成していません。

配布時は修正したJSONだけを渡すか、ソースの差分として共有できます。個人設定・APIキー・機器のバックアップは含めないでください。機器のキー割り当てや内部コードは翻訳対象ではありません。実機の画像そのものやユーザーが付けた名前も自動翻訳しません。


0.11.2: カスタム画像の編集・背景・名前・キー設定・マクロ・API操作の項目、音量ミキサーの静的説明と状態表示、アプリ連携テンプレート203操作すべての項目名を追加しました。本体画像プレビュー・画像に描かれた文字・ユーザーが設定したアプリ名はそのまま表示します。テンプレートの個別説明文や一部の詳細な診断文などは引き続き未翻訳です。


0.11.3: 上部の音量ミキサー、左側の表示枠の標準ラベル、本体で使用中のプロファイル番号の案内を修正しました。各画面の説明を個別化し、全42画面×9言語の説明文を検査しています。表示枠の画像データとユーザーが付けた名前は保持します。


0.11.4: 提供された画面に合わせ、背景エディターの案内、照明の選択肢と説明、キー設定・製品画像の案内、保存・診断、4機種の対応状況の説明を8言語へ追加しました。取得状態、時刻、接続口数、領域数、共通フッターは差し込み文字を使って表示します。抽出一覧全体の翻訳はまだ未完了です。

0.13.0: 複数手順マクロの分類、手順プレビュー、開始条件、および追加22項目の操作・準備案内を8言語へ翻訳しました。全文翻訳は未完了です。

0.14.0: アクションRPG等9タイトル・72操作の項目名、マクロの手順と開始条件を8言語に追加しました。ゲーム名は原題表記を含みます。全体の翻訳は未完了です。

0.15.0: 保存画像の合成表示、拡大、取得元・制限、背景の読み取り状態の案内を8言語へ追加しました。
