# 設計とソース案内

[README](../README.md) ・ [データの扱い](PRIVACY.md) ・ [検証](VERIFICATION.md)

ILAMA は Windows の WPF アプリです。C# がウインドウ、ブラウザ、外部通信との接点、再生、書き出しを担当し、HTML・CSS・JavaScript がライブラリ、検索、推薦、ローカル保存を担当します。起動時に Python や Node.js のサーバーを立ち上げる構成はありません。

```mermaid
flowchart TB
    App["WPF ウインドウ"] <--> Home["ローカルのライブラリ UI"]
    Home <--> DB[("IndexedDB / localStorage")]
    Home --> Rank["照合・絞り込み・推薦"]
    Rank --> Home
    App <--> Tabs["WebView2 の閲覧タブ"]
    App <--> Sync["一覧取得用 WebView2"]
    App --> Catalog["掲載サイトの検索 / curl.exe"]
    Tabs <--> Site["公式ページと配信元"]
    Sync <--> Site
    App --> Export["保存処理 / 任意の FFmpeg"]
    Export --> Disk[("利用者が保存したファイル")]
```

## フォルダーの案内

| 場所 | 内容 |
| --- | --- |
| `src/App/` | 起動、ウィンドウ、通知領域、バージョン情報 |
| `src/Browser/` | 内蔵ブラウザ、タブ、ログインとページ移動 |
| `src/Library/` | いいね、フォロー、支援先の同期と横断検索 |
| `src/Media/` | 再生、画質、映像補正、書き出しと作品リンク |
| `src/Network/` | リソースの読み込み制御、広告フィルターと更新処理 |
| `ui/` | WebView2 に表示する画面とライブラリの処理 |
| `scripts/` | ビルド、アイコンとシェーダーの生成、テストの実行 |
| `qa/` | ライブラリ、同期、スクロールのテスト |
| `docs/` | 操作ガイド、画面例、変更履歴、ビルド手順、権利表記 |

## 起動と画面の境界

- [Shell.cs](../src/App/Shell.cs) がエントリーポイントです。[Lifetime.cs](../src/App/Lifetime.cs) の多重起動防止と通知領域の処理を経て、[Main.cs](../src/App/Main.cs) が WebView2 環境を初期化します。C# 側は複数ファイルに分けた `partial class Luma` です。
- [ui/index.html](../ui/index.html) はローカルの `ui` を仮想ホストに割り当てて読み込みます。ライブラリ用の画面と、外部ページを開くタブは別の WebView です。
- [ui/app.js](../ui/app.js) が表示切り替え、作品一覧、ホストからのメッセージを処理します。各機能のスクリプトは HTML 内の順序に沿って読み込まれます。ファイル追加時は依存順序も確認します。
- 作品の種類、サービス、ID を区別します。カードの表示件数、統合後の作品数、サイト別の掲載数、通信のページ数は異なる指標です。

## 実装を探す

| 関心事 | 主な入口 | 調査時の着眼点 |
| --- | --- | --- |
| いいね | [Likes.cs](../src/Library/Likes.cs)、[ui/scan.js](../ui/scan.js)、[ui/app.js](../ui/app.js) | 取れた ID、保存された ID、表示済みカードの差 |
| サブスク、作者、リスト | [Social.cs](../src/Library/Social.cs)、[ui/social.js](../ui/social.js)、[ui/feed.js](../ui/feed.js) | 範囲、ページの重なり、中断後の保存済み一覧 |
| 公式ランキング | [ui/charts.js](../ui/charts.js) | 並び順別の条件、順位の重複と更新時刻 |
| 横断検索 | [Catalog.cs](../src/Library/Catalog.cs)、[OfficialSearch.cs](../src/Library/OfficialSearch.cs)、[ui/atlas.js](../ui/atlas.js) | 検索先、サイト別件数、配信先の識別、未解決記事 |
| おすすめ | [ui/discover.js](../ui/discover.js)、[ui/ranking.js](../ui/ranking.js)、[ui/core.js](../ui/core.js) | 基準データ、除外条件、順位、作者の分散 |
| 支援・フォロー動画 | [Circle.cs](../src/Library/Circle.cs)、[ui/circle.js](../ui/circle.js) | アカウント照合、取得範囲、判定範囲、停止と再開 |
| 通常閲覧からの判定 | [ViewedPost.cs](../src/Library/ViewedPost.cs)、[ui/circle-media.js](../ui/circle-media.js) | 表示中の投稿 ID、作者、対象ファイルと埋め込みの種類 |
| タブと記事 | [BrowserTabs.cs](../src/Browser/BrowserTabs.cs)、[DirectoryTabs.cs](../src/Browser/DirectoryTabs.cs)、[ui/reader.js](../ui/reader.js) | タブの所有関係、表示中の記事、非同期で返った判定の有効性 |
| 認証と遷移 | [BrowserPolicy.cs](../src/Browser/BrowserPolicy.cs)、[SiteLogin.cs](../src/Browser/SiteLogin.cs)、[Fantia.cs](../src/Browser/Fantia.cs) | 通常移動、認証、プラン表示、別窓、元ページへの復帰 |
| ブラウザ診断 | [BrowserDiagnostics.cs](../src/Browser/BrowserDiagnostics.cs)、[BrowserTools.cs](../src/Browser/BrowserTools.cs) | タブ単位での保留、停止、通信失敗の区別 |
| 表示とキャッシュ | [Playback.cs](../src/Media/Playback.cs)、[ui/covers.js](../ui/covers.js)、[ui/digest.js](../ui/digest.js) | カバーの再利用、プレビュー開始、デコード済みフレーム |
| 再生と補正 | [Startup.cs](../src/Media/Startup.cs)、[Quality.cs](../src/Media/Quality.cs)、[Upscale.cs](../src/Media/Upscale.cs)、[scale.hlsl](../src/Media/scale.hlsl) | 再生準備、公式画質、表示用補正の違い |
| 保存 | [Export.cs](../src/Media/Export.cs)、[ui/export.js](../ui/export.js) | 公式の保存可否、元ファイル、変換、失敗時の一時ファイル |
| フィルター | [Shield.cs](../src/Network/Shield.cs)、[RuleUpdate.cs](../src/Network/RuleUpdate.cs)、[ReaderResources.cs](../src/Network/ReaderResources.cs) | 通常のページ移動、掲載サイトの外部素材、広告ルールを分けて確認 |
| テーマ・リンク | [WindowTheme.cs](../src/App/WindowTheme.cs)、[PageTheme.cs](../src/Browser/PageTheme.cs)、[Links.cs](../src/Media/Links.cs)、[ui/credits.js](../ui/credits.js) | Windows 枠、サイト別テーマ、概要欄リンクの扱い |

## 一覧の完全性

いいねの同期では、画面上のページ番号の最大値から末尾を推測すると、途中までしか取れないことがあります。公式の応答に含まれるページ情報と ID を読み、保存完了後に照合します。削除や解除も反映する完全な双方向同期ではありません。

サブスクと支援先の更新は、新着側から保存済みの並びに合流する箇所を探します。過去の削除・古い投稿の編集まで毎回確認すると差分更新の利点が失われるため、必要に応じて再取得を選べる設計です。

横断検索では、同じ Iwara 作品の ID が複数サイトから見つかっても1候補にまとめます。ほかの配信元ではサービスの識別情報もキーに含めます。同名作品をタイトルだけで同一視しません。記事のリンクを確定できない場合は元記事に戻れる経路を残します。

## 支援先の同期と通信量

1. [ui/circle-source.js](../ui/circle-source.js) がログイン状態と参加先を確認します。Iwara のサブスクとは別の同期です。新着範囲と作者ごとの過去分では取得経路が異なります。
2. [ui/circle-sync.js](../ui/circle-sync.js) が対象アカウント、参加先、保存済みの並びを確認します。全件用と範囲指定用は別の保存領域を使います。ページの ID 順と行データを一緒に保存し、保存済みの末尾を再利用します。
3. [ui/circle-quick.js](../ui/circle-quick.js) は未判定の行から候補を選びます。タイトル、FANBOX のタグ、サイトと作者ごとの判定実績を使用します。たとえば判定済み10件以上で動画が9割以上の作者は手がかりになります。告知などの語は除外します。
4. 詳細を確認する範囲は別の判定です。「直近30日」は投稿日を使います。推定候補として選ばれなくても、期間内で確認対象なら詳細処理に進みます。
5. [ui/circle-rate.js](../ui/circle-rate.js) が FANBOX の通信可能時刻を保存します。通常閲覧を優先し、連続した制限では待機時間を延長します。次のリクエストを出す前に、判定済みや範囲変更で不要になっていないかも確認します。
6. 通常閲覧時は、そのページが取得した投稿詳細の応答から必要な判定材料を選びます。投稿先・ID・作者などが合わない応答は使いません。アプリの一覧にある未判定の行だけが対象です。

内部の `pending` と `unknown` は未判定、`video` と `embed` は対象メディア検出、`locked` は制限、`other` は対応する動画の検出なし、`removed` は一覧から除く行です。推定候補は表示時に計算し、動画確定の状態を上書きしません。

## 推薦の考え方

基準作品と候補のタグ・タイトル語を整え、広く出現する語の影響を抑えます。カテゴリの重複は同じ特徴にまとめます。作者との関係、個々の基準作品との近さ、全体の好みとの近さを組み合わせ、モードに応じて新しさ、ランキング、支援・フォローの関係、閲覧状態を加味します。作者の分散は上位の並びを調整します。

「共通点で探す」は既存の比較方法です。より複雑な方式との比較に使えます。候補の収集ミスや絞り込み条件を先に確認し、順位の問題と混同しないことが重要です。

## 表示・保存・通信

- 表示用補正は映像領域を再サンプリングし、輪郭の強調を調整します。生成 AI による復元や動画ファイルの高解像度化は行いません。
- [Delivery.cs](../src/Media/Delivery.cs) とプレイヤー関連の処理は視聴開始を優先します。ネットワークでの取得、デコード、画面上の描画を分けて検証します。
- オンライン保存では公式の利用可能な画質から選びます。区間・音声出力ではソースの取得と FFmpeg による変換を別工程として扱います。
- 広告ルールの変更でログインや再生経路を壊さないよう、通常の移動、別窓、外部フレーム、主文書やメディアの扱いを分けています。サービス側が移動を開始する場合もあるため、クリックの有無だけで正常な遷移か判断しません。
