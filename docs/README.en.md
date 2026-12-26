<p align="center"><img src="ilama.png" width="64" height="64" alt=""></p>
<h1 align="center">ILAMA</h1>
<p align="center"><strong>Find a work again, even when you can’t remember its title.</strong></p>

[日本語](../README.md) · **English** · [简体中文](START.zh-Hans.md) · [繁體中文](START.zh-Hant.md) · [한국어](START.ko.md)

ILAMA is an unofficial Windows desktop media library for Iwara likes and playlists, plus posts from creators you follow or support on Fantia and pixivFANBOX. Search by creator, tag or a note you wrote, and pick up supported videos where you left off.

**[Download ILAMA 16.8 for Windows x64 (ZIP)](https://github.com/Taichi2005/ILAMA/releases/download/v16.8/ILAMA-16.8-Windows-x64.zip)** · [Release notes and checksums](https://github.com/Taichi2005/ILAMA/releases/tag/v16.8)

> **Local candidate 16.9 — Saved tabs:** Click **Save tabs** to save eligible open tabs in a new dated list and close them immediately, even while other updates or pages are loading. No names or save options are needed. Open **Saved tabs** to see your history, restore an entire list or a single link, and search saved titles or URLs. Restoring keeps the history, and already open entries select their existing tab. Page state, history and form input are not saved. Login or secret-bearing URLs and other ineligible tabs stay open; if the archive cannot be saved, tabs stay open. Named groups are retained. [Saved tabs guide](TAB-STASH.md) (Japanese). The public download links still point to 16.8.

> **New in 16.8:** In **Settings → Switch to new tabs opened via right-click**, the option is on by default. Turn it off to load an eligible new ILAMA tab in the background while retaining the current tab, focus and scroll position. This applies to the supported WebView2 context-menu command **Open link in new window**, not to ordinary pop-ups, sign-in or confirmation screens. Changes are saved immediately without a restart. [Setting and verification](NEW-TAB-FOCUS.md) (Japanese).
>
> **More compact tabs:** 16.8 also includes the tab strip design developed in 16.7, with reduced height, widths and spacing. Titles retain their font size, and the close button's hit area spans the full inner height of the tab. [Design and verification](TAB-DESIGN.md) (Japanese).

> **Fixed in 16.6:** A background-sync page could show through the native tab strip and toolbar until sync finished. Background readers and the native controls now have separate visual layers. Sync operations, timing and saved data formats are unchanged. [Reproduction and verification](OVERLAY-FIX.md) (Japanese).

**Interface languages (since 16.5):** ILAMA’s interface supports Japanese, English, Simplified Chinese, Traditional Chinese and Korean. See [Interface language](I18N.md). You’ll need Windows x64, .NET Framework 4.8 and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). The Windows app is not code-signed. FFmpeg is optional and used for clip or audio exports.

> Connected sites may display adult content, and some age-confirmation prompts can advance automatically. Use a service only if you meet its age, regional and other eligibility requirements, and follow its terms. View only material you are authorized to access. Permission to view a work does not by itself mean you may save it.

![English library interface in ILAMA 16.5, shown with synthetic test data](screens/i18n/en-library.png)

*Synthetic data only; no live external service was contacted for this screenshot.* [See all five language interfaces](SCREENS.md#language).

## Open your first library

1. **Extract the Windows ZIP.** Select **Extract All**, open the extracted `ILAMA` folder and run `ILAMA.exe`. Keep the DLLs and the `ui` folder alongside it. GitHub’s **Source code** ZIP is not the Windows app.
2. **Choose your display language.** Open **Settings** (設定) → **Display language (applies after restart)** (表示言語（再起動後に反映）). Select a language, confirm the save, fully exit ILAMA, including its notification-area icon if present, and reopen it.
3. **Choose a service.** Sign in using ILAMA’s built-in browser. It doesn’t share the session from your usual browser.

| To see… | Select these controls (English interface) |
| --- | --- |
| **Iwara likes** | **Official likes** → sign in → **Library** → **Load likes** or **Import likes** (if shown). Next time, choose **Refresh likes**. |
| **Fantia or FANBOX posts** | **Support & following** → sign in to the service you use → **Sync changes**. |

If an existing local data folder has no saved language preference, ILAMA starts in Japanese. New profiles use a supported Windows display language, falling back to English. External websites, work and creator names, tags, personal notes and previously saved records retain their original text. Some site overlays and Windows-provided dialogs may use the original or system language. Missing interface translations fall back to Japanese.

**Updating?** Quit the old version, including its icon in the Windows notification area. Extract the new ZIP to a new folder. Your library and settings use the same data location for the same Windows user; you don’t need to delete or reimport them.

## Find and organize your works

| Control | What it does |
| --- | --- |
| **Watch later** / **My tags & notes** | Select ☆ on a work to add it to Watch Later. Open **•••** to add your own tags or notes. A star on a **creator** card pins that creator instead. |
| **In progress** | Find works you started watching; supported players can resume from the recorded position. |
| **Video detected** / **Estimated** | A supported video attachment or embed was detected, or the post is only a *likely* match. Neither status grants access to the post. **All posts** shows all fetched post types, including non-video posts. |
| **List only** | Fetch the list without automatically checking individual post details. List and thumbnail requests can still occur. |

Scroll down in **Support & following** or **Following** to see more of the records already fetched. It does not expand the sync range. For Fantia and FANBOX the default list range is all posts; automated video checks default to the most recent 30 days.

## Where your data goes

- **On this PC:** Library data, notes, playback positions and the built-in browser profile are stored under `%LOCALAPPDATA%\LumaDesktop`. Recommendation ranking runs on this PC.
- **Outside this PC:** Sign-in, sync, browsing, thumbnails and filter updates can contact external services. Cross-site search sends your query to the sources you select. If a service rate-limits requests (HTTP 429), wait until the displayed retry time.
- **On a shared PC:** Iwara records from different accounts may mix under one Windows user. Clearing the library does not sign you out, clear the browser cache or delete exported files. Don’t post your browser profile, cookies, private URLs or account details in a public issue.
- **Media files:** Syncing a post list saves information about posts, not the videos themselves. ILAMA does not unlock restricted posts or pay for access. Export only where the applicable rights and service rules permit it. FFmpeg is optional and needed for clip or audio exports.

## Documentation and verification

16.8 was verified using isolated synthetic pages in WebView2, including background tab loading, saved settings across restarts, the compact tab strip and the 16.6 toolbar bleed-through fix. Final context-menu verification used real WebView2 events and command selection triggered by synthetic CDP input, rather than physical mouse clicks. Live service sign-in, sync and playback were not re-tested. Compatibility with those services may change independently of ILAMA.

**More documentation (mostly Japanese):** [Interface language](I18N.md) · [Verification](VERIFICATION.md) · [User guide](GUIDE.md) · [Data and privacy](PRIVACY.md) · [Release archive](RELEASES.md) · [Build and test](BUILD.md) · [Report a problem](CONTRIBUTING.md).

ILAMA is not affiliated with the services it supports. The project does not specify a license for ILAMA itself. See the [third-party notices](THIRD_PARTY.md) for its dependencies.
