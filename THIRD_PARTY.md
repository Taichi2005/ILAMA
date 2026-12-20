# 外部コンポーネントと権利表記

| 名前 | 用途 | 配布時の扱い |
| --- | --- | --- |
| [Microsoft.Web.WebView2 1.0.4402.50](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50) | WPF から WebView2 を利用 | ビルドで NuGet パッケージを照合し、Core、Wpf、x64 Loader と同梱の `LICENSE.txt`、`NOTICE.txt` を Windows 版に収録 |
| [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) | Web ページの表示と再生 | 利用者の PC にインストール済みの環境を使用 |
| .NET Framework / WPF / Windows の D3DCompiler | デスクトップ UI と表示用シェーダー | Windows 側のコンポーネントを使用 |
| [FFmpeg / FFprobe](https://ffmpeg.org/download.html) | 区間・音声の変換、メディア情報の確認 | 任意。実行ファイルを同梱しない |
| [EasyList](https://easylist.to/) | 一部の広告配信ドメインを判定 | 設定に従い実行時に取得。リスト本体をソースおよび配布 ZIP に含めない |
| curl.exe | 掲載サイトの検索と記事取得 | Windows 側の実行ファイルを使用 |

ILAMA のソースに対する再配布・改変ライセンスは未指定です。Windows 版の `LICENSE.txt` と `NOTICE.txt` は WebView2 SDK の文書です。

各サービスの名称・商標・投稿はそれぞれの権利者に帰属します。ILAMA は非公式アプリです。各サイトの利用条件と閲覧・保存できる範囲を守ってください。第三者の投稿本文、サムネイル、動画、利用者のライブラリはサンプルに含めていません。
