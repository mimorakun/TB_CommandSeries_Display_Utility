# Windows版のビルド

Windows x64、.NET Framework 4.x、PowerShell 7を推奨します。`Source/vendor/` を含むソース一式を展開してください。

```powershell
./Source/build.ps1 -OutputDirectory ./Build
```

生成物は `Build/DisplayDesk.exe` と `Build/lib/` などです。EXEとDLLは一緒に配布します。実行時にはWebView2 Runtimeが必要です。

機器へ書き込まない基本検査：

```powershell
./Build/DisplayDesk.exe --all-protocol-tests ./checks
./Build/DisplayDesk.exe --http-upload-tests ./http-upload-tests.json
```

画面テストにはNode.jsを使います。例：

```powershell
node ./Source/tests/bulk-updates.cjs
node ./Source/tests/preview-csp.cjs
```

翻訳の修正方法は `Source/Languages/CONTRIBUTING.md`、第三者コードの通知は `Source/THIRD-PARTY-NOTICES.md` を参照してください。テスト出力や `LocalState/` はコミットしません。
