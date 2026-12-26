# ILAMA — 繁體中文快速入門

[日本語](../README.md) · [English](README.en.md) · [简体中文](START.zh-Hans.md) · **繁體中文** · [한국어](START.ko.md)

ILAMA 是一款非官方的 Windows 媒體庫應用程式，用來整理 Iwara 的按讚、播放清單，以及 Fantia 和 pixivFANBOX 的追蹤與贊助創作者投稿。自 16.5 起支援五種應用程式介面語言。16.6 修正了背景同步期間網頁內容透過頂部原生分頁列與工具列顯示的問題，同步處理和資料儲存格式不變。[修正與驗證](OVERLAY-FIX.md)（日語）。

**[下載 Windows x64 版 16.8（ZIP）](https://github.com/Taichi2005/ILAMA/releases/download/v16.8/ILAMA-16.8-Windows-x64.zip)** · [發行說明](https://github.com/Taichi2005/ILAMA/releases/tag/v16.8) · [SHA-256 檢查碼](https://github.com/Taichi2005/ILAMA/releases/download/v16.8/SHA256SUMS.txt)

> **16.8 新功能：** 在 **設定 → 切換至透過右鍵開啟的新分頁**（預設開啟）中關閉此選項後，透過支援的 WebView2 右鍵選單「在新視窗中開啟連結」開啟的 ILAMA 新分頁將在背景載入，目前分頁的選取狀態、焦點與捲動位置維持不變。變更立即儲存，無須重新啟動；一般彈出式視窗、登入和確認畫面不受影響。[設定與驗證](NEW-TAB-FOCUS.md)（日語）。16.8 亦包含 16.7 開發的精簡分頁列：縮小分頁高度、寬度與間距，標題字級不變，關閉按鈕的點擊區域涵蓋分頁內側的完整高度。[分頁列設計](TAB-DESIGN.md)（日語）。

執行環境：Windows x64、.NET Framework 4.8 和 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。Windows 版未進行程式碼簽章。僅匯出影片片段或音訊時需要 FFmpeg。

> 連線的網站可能包含成人內容，部分年齡確認頁面可能自動繼續。請遵守各服務的年齡、地區和使用條件，僅存取您有權瀏覽的內容；能夠瀏覽不代表有權儲存。

![ILAMA 16.5 繁體中文媒體庫，使用合成測試資料](screens/i18n/zh-Hant-library.png)

*畫面僅使用虛構測試資料，未連線至實際服務。*

## 開始使用

1. 解壓縮 Windows x64 ZIP，在解壓縮後的 `ILAMA` 資料夾中執行 `ILAMA.exe`，保留 DLL 和 `ui` 資料夾。
2. 開啟「設定」→「顯示語言（重新啟動後生效）」（表示言語（再起動後に反映）），選擇繁體中文，確認儲存後完全結束 ILAMA（包含通知區域中的圖示）並重新啟動。
3. 若要查看 Iwara 的按讚項目，先在「官網按讚紀錄」中登入，再回到「媒體庫」，選擇「匯入按讚紀錄」。之後使用「更新按讚紀錄」。
4. 若要查看 Fantia 或 FANBOX 投稿，開啟「贊助與追蹤的影片」，登入對應服務後選擇「增量更新」。

首次啟動：新的本機資料夾預設使用支援的 Windows 顯示語言，不支援的語言會切換至英語；已有舊資料但尚未設定語言時使用日語。切換語言不會改變作品、作者、標籤、個人筆記或既有紀錄。網頁及部分系統對話方塊仍使用原本的語言，未翻譯的應用程式文字會回到日語。

## 資料與驗證

媒體庫、筆記、播放位置和內建瀏覽器資料儲存在 `%LOCALAPPDATA%\LumaDesktop`。推薦排序在本機處理；登入、同步、搜尋、縮圖及篩選規則更新可能與外部連線。投稿清單同步不等於下載影片。請勿在公開問題中上傳帳戶資訊、Cookie、私人連結或瀏覽器資料。

16.8 使用隔離的合成頁面驗證了背景分頁載入、設定儲存與重新啟動、精簡分頁列，以及 16.6 顯示修正的回歸。最終右鍵選單驗證使用 CDP 合成輸入觸發的實際 WebView2 事件與命令選取，並非實體滑鼠點擊測試。未重新測試實際服務的登入、同步或播放。ILAMA 不隸屬於這些服務，其本體授權尚未指定。

[五種語言的介面](SCREENS.md#language) · [語言設定](I18N.md) · [隱私說明](PRIVACY.md) · [操作指南](GUIDE.md) · [第三方元件](THIRD_PARTY.md)
