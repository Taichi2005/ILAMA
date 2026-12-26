<p align="center"><img src="ilama.png" width="64" height="64" alt=""></p>
<h1 align="center">ILAMA</h1>
<p align="center"><strong>Find a work again, even when you can’t remember its title.</strong></p>

[日本語](../README.md) · **English guide**

ILAMA is an unofficial Windows desktop media library for Iwara likes and playlists, plus posts from creators you follow or support on Fantia and pixivFANBOX. Search by creator, tag or a note you wrote, and pick up supported videos where you left off.

**[Download ILAMA 16.4 for Windows x64 (ZIP)](https://github.com/Taichi2005/ILAMA/releases/download/v16.4/ILAMA-16.4-Windows-x64.zip)** · [Release notes and checksums](https://github.com/Taichi2005/ILAMA/releases/tag/v16.4)

**The published 16.4 app interface is in Japanese.** The 16.5 development candidate supports five display languages; see [Interface language](I18N.md). The above link still points to published 16.4. The labels below match what you’ll see on screen. You’ll need Windows x64, .NET Framework 4.8 and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). The Windows app is not code-signed.

> Connected sites may display adult content, and some age-confirmation prompts can advance automatically. Use a service only if you meet its age, regional and other eligibility requirements. Permission to view a work does not by itself mean you may save it.

![Library cards with tag filters, watch-later stars and playback progress](screens/library.png)

*All pictured works, creators and thumbnails are fictional.* [See the five-screen tour (Japanese)](SCREENS.md).

## Open your first library

1. **Extract the Windows ZIP.** Select **Extract All**, open the extracted `ILAMA` folder and run `ILAMA.exe`. Keep the DLLs and the `ui` folder alongside it. GitHub’s **Source code** ZIP is not the Windows app.
2. **Choose a service.** Sign in using ILAMA’s built-in browser. It doesn’t share the session from your usual browser.

| To see… | Select these controls |
| --- | --- |
| **Iwara likes** | **公式のいいね** (official likes) → sign in → **ライブラリ** (library) → **いいねを読み込む** (load likes). Next time, choose **いいねを更新** (refresh likes). |
| **Fantia or FANBOX posts** | **支援・フォロー動画** (posts from creators you support or follow) → sign in to the service you use → **差分更新** (sync changes). |

**Updating?** Quit the old version, including its icon in the Windows notification area. Extract the new ZIP to a new folder. Your library and settings use the same data location for the same Windows user; you don’t need to delete or reimport them.

## Make the Japanese controls work for you

| Japanese label | What it does |
| --- | --- |
| **あとで見る** / **マイタグ・メモ** | Select ☆ on a work to add it to Watch Later. Open **•••** to add your own tags or notes. A star on a **creator** card pins that creator instead. |
| **再生途中** | Find works you started watching; supported players can resume from the recorded position. |
| **動画あり** / **推定候補** | A supported video attachment or embed was detected, or the post is only a *likely* match. Neither status grants access to the post. **全投稿** shows all fetched post types, including non-video posts. |
| **一覧のみ** | Fetch the list without automatically checking individual post details. List and thumbnail requests can still occur. |

In 16.4, scroll down in **支援・フォロー動画** (Fantia/FANBOX posts) or **フォロー中** (followed creators on Iwara) to see more of the records already fetched. It does not expand the sync range. For Fantia and FANBOX the default list range is all posts; automated video checks default to the most recent 30 days.

## Where your data goes

- **On this PC:** Library data, notes, playback positions and the built-in browser profile are stored under `%LOCALAPPDATA%\LumaDesktop`. Recommendation ranking runs on this PC.
- **Outside this PC:** Sign-in, sync, browsing, thumbnails and filter updates can contact external services. Cross-site search sends your query to the sources you select. If a service rate-limits requests (HTTP 429), wait until the displayed retry time.
- **On a shared PC:** Iwara records from different accounts may mix under one Windows user. Clearing the library does not sign you out, clear the browser cache or delete exported files. Don’t post your browser profile, cookies, private URLs or account details in a public issue.
- **Media files:** Syncing a post list saves information about posts, not the videos themselves. ILAMA does not unlock restricted posts or pay for access. Export only where the applicable rights and service rules permit it. FFmpeg is optional and needed for clip or audio exports.

**More documentation (Japanese):** [User guide](GUIDE.md) · [Data and privacy](PRIVACY.md) · [Release archive](RELEASES.md) · [Build and test](BUILD.md) · [Report a problem](CONTRIBUTING.md).

ILAMA is not affiliated with the services it supports. The project does not specify a license for ILAMA itself. See the [third-party notices](THIRD_PARTY.md) for its dependencies.
