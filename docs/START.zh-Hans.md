# ILAMA — 简体中文快速入门

[日本語](../README.md) · [English](README.en.md) · **简体中文** · [繁體中文](START.zh-Hant.md) · [한국어](START.ko.md)

ILAMA 是一款非官方的 Windows 媒体库应用，用于整理 Iwara 的点赞、播放列表，以及 Fantia 和 pixivFANBOX 的关注与赞助创作者投稿。自 16.5 起支持五种应用界面语言。16.6 修复了后台同步期间网页内容透过顶部原生标签栏和工具栏的问题，不改变同步处理或资料保存格式。[修复与验证](OVERLAY-FIX.md)（日语）。

**[下载 Windows x64 版 16.8（ZIP）](https://github.com/Taichi2005/ILAMA/releases/download/v16.8/ILAMA-16.8-Windows-x64.zip)** · [发布说明](https://github.com/Taichi2005/ILAMA/releases/tag/v16.8) · [SHA-256 校验值](https://github.com/Taichi2005/ILAMA/releases/download/v16.8/SHA256SUMS.txt)

> **16.8 新功能：** 在 **设置 → 切换到通过右键打开的新标签页**（默认开启）中关闭此选项后，通过受支持的 WebView2 右键菜单“在新窗口中打开链接”打开的 ILAMA 新标签页将在后台加载，当前标签页的选中状态、焦点和滚动位置保持不变。更改立即保存，无需重启；普通弹出窗口、登录和确认页面不受影响。[设置与验证](NEW-TAB-FOCUS.md)（日语）。16.8 也包含 16.7 开发的紧凑标签栏：缩小标签高度、宽度和间距，标题字号不变，关闭按钮的点击区域覆盖标签内部的整个高度。[标签栏设计](TAB-DESIGN.md)（日语）。

运行环境：Windows x64、.NET Framework 4.8 和 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。Windows 版未进行代码签名。仅导出视频片段或音频时需要 FFmpeg。

> 连接的网站可能包含成人内容，部分年龄确认页面可能自动继续。请遵守各服务的年龄、地区和使用条件，仅访问您有权查看的内容；能够查看不代表有权保存。

![ILAMA 16.5 简体中文媒体库，使用合成测试数据](screens/i18n/zh-Hans-library.png)

*截图只使用虚构测试数据，未连接实际服务。*

## 开始使用

1. 解压 Windows x64 ZIP，在解压后的 `ILAMA` 文件夹中运行 `ILAMA.exe`，保留 DLL 和 `ui` 文件夹。
2. 打开「设置」（設定）→「显示语言（重启后生效）」（表示言語（再起動後に反映）），选择简体中文，确认保存后完全退出 ILAMA（包括通知区域的图标）并重新启动。
3. 要查看 Iwara 的点赞，在「官网点赞记录」中登录，然后返回「媒体库」，选择「导入点赞记录」。以后使用「更新点赞记录」。
4. 要查看 Fantia 或 FANBOX 投稿，打开「赞助与关注的视频」，登录对应服务后选择「增量更新」。

首次启动：新的本地资料夹默认跟随受支持的 Windows 显示语言，不支持的语言回退至英语；已有旧资料而未设置语言时使用日语。切换语言不会改变作品、作者、标签、个人笔记或原有记录。网页及部分系统对话框仍使用原有语言，未翻译的应用文字回退至日语。

## 数据与验证

资料库、笔记、播放位置和内置浏览器资料保存在 `%LOCALAPPDATA%\LumaDesktop`。推荐排序在本机处理；登录、同步、搜索、缩略图和筛选规则更新可能产生外部通信。投稿列表同步不等于下载视频。请勿在公开问题中上传账户信息、Cookie、私人链接或浏览器资料。

16.8 使用隔离的合成页面验证了后台标签页加载、设置保存与重启、紧凑标签栏以及 16.6 显示修复的回归。最终右键菜单验证使用 CDP 合成输入触发的实际 WebView2 事件和命令选择，并非实体鼠标点击测试。未重新测试真实服务的登录、同步或播放。ILAMA 不从属于这些服务，其本体许可证尚未指定。

[五种语言的界面](SCREENS.md#language) · [语言设置](I18N.md) · [隐私说明](PRIVACY.md) · [操作指南](GUIDE.md) · [第三方组件](THIRD_PARTY.md)
