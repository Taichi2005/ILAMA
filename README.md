<p align="center"><img src="docs/ilama.png" width="72" height="72" alt=""></p>
<h1 align="center">ILAMA</h1>
<p align="center"><strong>Find a work again, even when you can’t remember its title.</strong><br>
An unofficial Windows desktop media library for Iwara likes and playlists, plus posts from creators you follow or support on Fantia and pixivFANBOX.</p>

<p align="center">
  <strong>English</strong> · <a href="docs/README.ja.md" lang="ja">日本語</a> · <a href="docs/START.zh-Hans.md" lang="zh-Hans">简体中文</a> · <a href="docs/START.zh-Hant.md" lang="zh-Hant">繁體中文</a> · <a href="docs/START.ko.md" lang="ko">한국어</a>
</p>

<p align="center">
  <a href="https://github.com/Taichi2005/ILAMA/releases/download/v16.9/ILAMA-16.9-Windows-x64.zip"><strong>↓ Download ILAMA 16.9 for Windows x64 (ZIP)</strong></a><br>
  <a href="https://github.com/Taichi2005/ILAMA/releases/tag/v16.9">Release notes</a> · <a href="https://github.com/Taichi2005/ILAMA/releases/download/v16.9/SHA256SUMS.txt">SHA-256 checksums</a> · <a href="#start">Get started</a> · <a href="docs/SCREENS.md">Screenshots</a> · <a href="docs/GUIDE.md">User guide</a>
</p>

Find works by creator, tag or a note you wrote, and pick up supported videos where you left off. ILAMA’s interface is available in five languages.

> **New in 16.9 — Saved tabs:** Click **Save tabs** to automatically save the URLs and titles of eligible open tabs in a new dated list and close them, without waiting for pages to finish loading or unrelated background sync. No names or save options are needed. Open **Saved tabs** to restore an entire list or individual tabs. The history remains after restoring, and saving tabs again creates a new dated list. Page state and form input are not saved. Ineligible tabs and tabs that could not be saved remain open. [Saved tabs guide](docs/TAB-STASH.md) (Japanese).

> **Since 16.8:** In **Settings → Switch to new tabs opened via right-click**, the option is on by default. Turn it off to load an eligible new ILAMA tab in the background while retaining the current tab, focus and scroll position. This applies to the supported WebView2 context-menu command **Open link in new window**, not to ordinary pop-ups, sign-in or confirmation screens. Changes are saved immediately without a restart. [Setting and verification](docs/NEW-TAB-FOCUS.md) (Japanese).
>
> **More compact tabs:** 16.8 also includes the tab strip design developed in 16.7, with reduced height, widths and spacing. Titles retain their font size, and the close button's hit area spans the full inner height of the tab. [Design and verification](docs/TAB-DESIGN.md) (Japanese).

> **Fixed in 16.6:** A background-sync page could show through the native tab strip and toolbar until sync finished. Background readers and the native controls now have separate visual layers. Sync operations, timing and saved data formats are unchanged. [Reproduction and verification](docs/OVERLAY-FIX.md) (Japanese).

**Interface languages (since 16.5):** ILAMA’s interface supports Japanese, English, Simplified Chinese, Traditional Chinese and Korean. See [Interface language](docs/I18N.md). You’ll need Windows x64, .NET Framework 4.8 and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). The Windows app is not code-signed. FFmpeg is optional and used for clip or audio exports.

> Connected sites may display adult content, and some age-confirmation prompts can advance automatically. Use a service only if you meet its age, regional and other eligibility requirements, and follow its terms. View only material you are authorized to access. Permission to view a work does not by itself mean you may save it.

![English library interface in ILAMA 16.5, shown with synthetic test data](docs/screens/i18n/en-library.png)

*Synthetic data only; no live external service was contacted for this screenshot.* [See all five language interfaces](docs/SCREENS.md#language).

<a name="start"></a>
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

<details>
<summary>Verify the downloaded ZIP (SHA-256)</summary>

In PowerShell, run the following command in the download folder. Compare the resulting hash with the Windows ZIP entry in [SHA256SUMS.txt](https://github.com/Taichi2005/ILAMA/releases/download/v16.9/SHA256SUMS.txt). A matching hash confirms that the ZIP matches the publisher’s recorded hash; it is not a code signature.

```powershell
Get-FileHash .\ILAMA-16.9-Windows-x64.zip -Algorithm SHA256
```

</details>

## Save and restore tabs

1. **Save tabs:** Choose **Save tabs** in the tab strip or on the **Saved tabs** page. After a successful bulk save, **Saved tabs** opens automatically. For a single tab, right-click it and choose **Save this tab**.
2. **View history:** Open **Saved tabs** in the library. Every successful save creates a separate list with its date, time and tab count. Viewing the history alone does not close tabs. Search by title or URL.
3. **Restore:** Select **Restore all** for a list, or select a title to reopen an individual tab. Saved entries remain after restoring or restarting. If the same saved entry is already open, ILAMA selects its existing tab; separate tabs with the same URL, or the same URL in different saved lists, remain independent.
4. **Manage history:** Remove an entry or a whole list with confirmation, without closing open tabs. Existing named groups remain available through the secondary list menu.

For each saved tab, ILAMA stores its URL and title alongside list metadata on this PC. Page state, browsing history, scroll position and form input are not saved; save important input first. Authentication screens, URLs identified as containing sensitive information, and views without an eligible reopening URL are excluded. If history cannot be saved, tabs remain open. [How saved tabs work and how they were tested](docs/TAB-STASH.md) (Japanese).

## Find and organize your works

| Control | What it does |
| --- | --- |
| **Watch later** / **My tags & notes** | Select ☆ on a work to add it to Watch Later. Open **•••** to add your own tags or notes. A star on a **creator** card pins that creator instead. |
| **In progress** | Find works you started watching; supported players can resume from the recorded position. |
| **Saved tabs** | Save eligible open tabs into dated lists, find them again by title or URL, and restore individual tabs or a list. |
| **Video detected** / **Estimated** | A supported video attachment or embed was detected, or the post is only a *likely* match. Neither status grants access to the post. **All posts** shows all fetched post types, including non-video posts. |
| **List only** | Fetch the list without automatically checking individual post details. List and thumbnail requests can still occur. |
| **Recommendations** | See recommendations and the reasons behind them, calculated on this PC. |
| **Cross-site search** | Sends your query to the selected external search sources, rather than searching only local data. |

Scroll down in **Support & following** or **Following** to see more of the records already fetched. It does not expand the sync range. For Fantia and FANBOX the default list range is all posts; automated video checks default to the most recent 30 days.

## Where your data goes

- **On this PC:** Library data, notes, playback positions and the built-in browser profile are stored under `%LOCALAPPDATA%\LumaDesktop`. Recommendation ranking runs on this PC.
- **Saved tabs:** The history is stored under `%LOCALAPPDATA%\LumaDesktop\tab-stash.json`; the previous backup may also remain. Removing an entry from the history does not securely erase browser history or backup copies.
- **Outside this PC:** Sign-in, sync, browsing, thumbnails and filter updates can contact external services. Cross-site search sends your query to the sources you select. If a service rate-limits requests (HTTP 429), wait until the displayed retry time.
- **On a shared PC:** Iwara records from different accounts may mix under one Windows user. Clearing the library does not sign you out, clear the browser cache or delete exported files. Don’t post your browser profile, cookies, private URLs or account details in a public issue.
- **Media files:** Syncing a post list saves information about posts, not the videos themselves. ILAMA does not unlock restricted posts or pay for access. Export only where the applicable rights and service rules permit it. FFmpeg is optional and needed for clip or audio exports.

## Documentation and verification

16.9 passed 106 conditions using the real WPF / WebView2 app in an isolated synthetic test profile: 53 for saved tabs and 52 regression conditions for earlier features in the main suite, plus one additional re-save case using the same app code in a separate isolated harness. The synthetic Home UI also passed 20 language / viewport / DPR combinations. Background operation tests use simulated busy flags, not live service sync. Live service sign-in, sync, playback, real media file saves and physical OS DPI changes were not re-tested. Final context-menu verification used real events triggered by synthetic CDP input rather than physical mouse clicks. [Scope and results](docs/VERIFICATION.md) (Japanese).

16.8 was verified using isolated synthetic pages in WebView2, including background tab loading, saved settings across restarts, the compact tab strip and the 16.6 toolbar bleed-through fix. Final context-menu verification used real WebView2 events and command selection triggered by synthetic CDP input, rather than physical mouse clicks. Live service sign-in, sync and playback were not re-tested. Compatibility with those services may change independently of ILAMA.

**More documentation (mostly Japanese):** [Interface language](docs/I18N.md) · [Verification](docs/VERIFICATION.md) · [User guide](docs/GUIDE.md) · [Screenshots](docs/SCREENS.md) · [Data and privacy](docs/PRIVACY.md) · [Release archive](docs/RELEASES.md) · [Architecture](docs/ARCHITECTURE.md) · [Build and test](docs/BUILD.md) · [Changelog](docs/CHANGELOG.md) · [Report a problem](docs/CONTRIBUTING.md).

ILAMA is not affiliated with the services it supports. The project does not specify a license for ILAMA itself. See the [third-party notices](docs/THIRD_PARTY.md) for its dependencies.
