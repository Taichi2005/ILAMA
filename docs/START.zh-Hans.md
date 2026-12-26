# ILAMA — 简体中文快速入门

[日本語](../README.md) · [English](README.en.md) · **简体中文** · [繁體中文](START.zh-Hant.md) · [한국어](START.ko.md)

ILAMA 是一款非官方的 Windows 媒体库应用，用于整理 Iwara 的点赞、播放列表，以及 Fantia 和 pixivFANBOX 的关注与赞助创作者投稿。16.5 支持五种应用界面语言。

**[下载 Windows x64 版 16.5（ZIP）](https://github.com/Taichi2005/ILAMA/releases/download/v16.5/ILAMA-16.5-Windows-x64.zip)** · [发布说明](https://github.com/Taichi2005/ILAMA/releases/tag/v16.5) · [SHA-256 校验值](https://github.com/Taichi2005/ILAMA/releases/download/v16.5/SHA256SUMS.txt)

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

16.5 的语言与界面验证使用隔离的合成数据，未重新测试真实服务的登录、同步或播放。ILAMA 不从属于这些服务，其本体许可证尚未指定。

[五种语言的界面](SCREENS.md#language) · [语言设置](I18N.md) · [隐私说明](PRIVACY.md) · [操作指南](GUIDE.md) · [第三方组件](THIRD_PARTY.md)
