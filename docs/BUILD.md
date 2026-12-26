# ビルドとテスト

[README に戻る](../README.md)

このリポジトリ単体でビルドできます。旧開発環境の隣接フォルダー、アカウント、投稿データ、既存の実行ファイルは不要です。

## 必要なもの

| 用途 | 必要な環境 |
| --- | --- |
| コンパイル | Windows x64、64ビット PowerShell 7、.NET Framework 4.8 の WPF と Framework64 の C# コンパイラー |
| アイコン | `scripts/brand.ps1` が WPF を使って生成 |
| 表示用シェーダー | 64ビット Python 3 の `python` コマンド、Windows の `d3dcompiler_47.dll`。追加の Python パッケージは不要 |
| SDK | [Microsoft.Web.WebView2 1.0.4402.50](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50)。初回ビルドで NuGet から取得 |
| ローカルテスト | Node.js 24 で確認。組み込みモジュールを使用し、npm install は不要 |
| 実行 | WebView2 Runtime。掲載サイト検索は curl.exe、変換は任意の FFmpeg を使用 |

## ソースからビルド

ソースを展開し、README.md があるフォルダーで実行します。PowerShell のバージョンは `$PSVersionTable.PSVersion` で確認できます。

> 16.4 までの Release に添付されたソース ZIP では、スクリプトはルート直下にあります。その場合は ZIP 内の手順に従ってください。

```powershell
./scripts/check.ps1
./scripts/build.ps1
Get-ChildItem ./dist
```

`scripts/build.ps1` が表示する **App** がビルド直後の実行ファイル、**ZIP** が配布物です。16.9 ローカル候補の出力例は `dist/ILAMA-16.9-Windows-x64.zip` です。アプリを起動する場合は ZIP を別フォルダーに展開してから実行します。同名の配布 ZIP は次のビルドで置き換わります。

### SDK をあらかじめ用意する場合

NuGet のパッケージファイルをローカルで指定できます。

```powershell
./scripts/build.ps1 -Package 'D:\packages\microsoft.web.webview2.1.0.4402.50.nupkg'
```

取得元にかかわらず、SDK 全体の SHA-256 が次の値と合わなければビルドを停止します。

```text
CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B
```

ダウンロードしたパッケージは `.build/` にキャッシュします。検証に失敗したら取得元とバージョンを確認してください。

## ソースの構成と生成物

- `src/` 以下の C# ファイルをサブフォルダーも含めてコンパイルします。プロジェクトファイルや Visual Studio のソリューションは使用しません。
- `scripts/brand.ps1` が `ui/ilama.ico` と `ui/ilama.png` を生成します。README の `docs/ilama.png` は表示用コピーです。
- `scripts/compile_shader.py` が `src/Media/scale.hlsl` から `ui/scale.ps` を生成します。
- SDK の x64 Loader、Core、WPF、第三者表記と UI をビルドごとの新しいディレクトリに集め、ドキュメントと一緒に ZIP 化します。
- `.build/`、`dist/`、UI の生成物は Git の対象外です。動作中のフォルダーや生成物を手で編集しても次のビルドには反映されません。

## テストの内訳

| コマンド | 確認範囲 |
| --- | --- |
| `node qa/library.cjs` | ライブラリ、推薦、作者リンク、サブスクの差分、カバー画像、重複統合 |
| `node qa/circle-source.cjs` | 投稿形式、権限制限、差分、中断、アカウントの分離、推定候補、判定範囲 |
| `node qa/circle-rate.cjs` | 通信間隔、制限時の期限、再起動、閲覧優先、再試行、停止とオフ設定 |
| `pwsh ./qa/i18n-native.ps1`（16.5 以降） | C# と共通言語辞書、対応言語の検出、選択の検証と再起動後の保存反映を合成プロファイルで確認 |
| `python qa/i18n-independent.py`（16.5 以降） | 隔離した Playwright で5言語のUI、動的文言、画面幅、外部通信拒否を確認 |
| `pwsh ./qa/overlay-shell.ps1 -App <EXE>`（16.6 以降） | 非表示 WPF の上部操作帯・背景配置を合成色で確認 |
| `pwsh ./qa/overlay-native.ps1 -App <EXE>`（16.6 以降） | 隔離した実 WebView2 の背景同期と操作帯の分離、5言語、状態遷移を確認 |
| `python qa/ui-overlay.py`（16.6 以降） | 合成 Web UI の通知、進行表示、リサイズ・画面遷移を確認 |
| `pwsh ./qa/tabclose-shell.ps1 -App <EXE>`、`pwsh ./qa/tabclose-native.ps1 -App <EXE>`（16.8 以降） | コンパクトなネイティブタブ列・閉じる操作域・5言語の配置 |
| `pwsh ./qa/focus-preference-native.ps1`、`pwsh ./qa/newtab-focus-native.ps1 -App <EXE>`（16.8 以降） | 右クリック設定の保存・再起動・失敗とURL判定の検証 |
| `pwsh ./qa/newtab-eager-shell.ps1 -App <EXE>`、`pwsh ./qa/newtab-focus-webview.ps1 -App <EXE>`（16.8 以降） | 非表示 WPF の背景レイヤーと隔離 WebView2 の実背景ロード・選択・閉じる検査 |
| `python qa/newtab-focus-real-bridge.py --app <EXE>`（16.8 以降） | 実ローカルUIと設定用bridge、合成右クリックによる実WebView2イベント検査。実EXEの試験は共用の隔離用mutexを使うため直列に実行 |
| `./scripts/check.ps1` | 既存3件、`qa/i18n-catalog.cjs` の辞書整合、UI JavaScript の構文検査 |
| `python qa/circle-scroll.py`（任意） | Python 版 Playwright と Microsoft Edge を使い、支援・フォロー動画とフォロー中の自動表示を検査。外部通信は遮断し、テスト専用の一覧を使用 |

テストは合成データと仮想時刻を使用します。外部サービスにログインせずに実行できます。実サイトの DOM、再生、画質、GPU、アカウントごとの権限は [手動確認表](VERIFICATION.md) に沿って確認します。

## バージョン更新

1. `src/App/Brand.cs` のアセンブリとファイルの両方のバージョンを変更します。配布物名はファイルバージョンの先頭2要素から決まります。
2. README、変更履歴、操作ガイド、検証記録を見直します。SDK を変更する場合はパッケージとハッシュ、同梱物の表記も更新します。
3. 生成物を含まないソースからテストとビルドを実行し、展開した ZIP の構成を確認します。
4. リリース用の ZIP とその SHA-256 を用意します。ソースの ZIP と Windows 配布物を区別してください。
