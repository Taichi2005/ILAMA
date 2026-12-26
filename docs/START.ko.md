# ILAMA — 한국어 빠른 시작

[日本語](../README.md) · [English](README.en.md) · [简体中文](START.zh-Hans.md) · [繁體中文](START.zh-Hant.md) · **한국어**

ILAMA는 Iwara의 좋아요와 재생목록, Fantia 및 pixivFANBOX에서 팔로우하거나 후원하는 크리에이터의 게시물을 정리하는 비공식 Windows 미디어 라이브러리입니다. 16.5부터 앱 표시 언어 5종을 지원합니다.

**[Windows x64 16.5 다운로드 (ZIP)](https://github.com/Taichi2005/ILAMA/releases/download/v16.5/ILAMA-16.5-Windows-x64.zip)** · [릴리스 정보](https://github.com/Taichi2005/ILAMA/releases/tag/v16.5) · [SHA-256 확인값](https://github.com/Taichi2005/ILAMA/releases/download/v16.5/SHA256SUMS.txt)

필요 환경: Windows x64, .NET Framework 4.8, [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Windows 앱은 코드 서명되지 않았습니다. FFmpeg는 동영상 구간 또는 음성 내보내기에만 필요합니다.

> 연결되는 사이트에는 성인 콘텐츠가 있을 수 있으며, 일부 연령 확인 화면이 자동으로 진행될 수 있습니다. 각 서비스의 연령, 지역 및 이용 조건을 준수하고 열람 권한이 있는 콘텐츠만 이용하세요. 열람 권한이 저장 권한을 의미하지는 않습니다.

![합성 테스트 데이터를 사용한 ILAMA 16.5 한국어 라이브러리 화면](screens/i18n/ko-library.png)

*실제 서비스에 접속하지 않고 가상의 테스트 데이터만 사용한 화면입니다.*

## 시작하기

1. Windows x64 ZIP 파일의 압축을 풀고 `ILAMA` 폴더에서 `ILAMA.exe`를 실행합니다. DLL과 `ui` 폴더는 함께 유지하세요.
2. **설정** (設定) → **표시 언어(재시작 후 적용)** (表示言語（再起動後に反映）)에서 한국어를 선택합니다. 저장 확인 후 알림 영역의 아이콘까지 ILAMA를 완전히 종료한 다음 다시 실행합니다.
3. Iwara 좋아요는 **공식 좋아요**에서 로그인한 뒤 **라이브러리**로 돌아가 **좋아요 가져오기**를 선택합니다. 다음부터는 **좋아요 업데이트**를 사용합니다.
4. Fantia 또는 FANBOX 게시물은 **후원·팔로우 동영상**을 열고 해당 서비스에 로그인한 후 **변경 사항 업데이트**를 선택합니다.

새로운 환경에서는 지원되는 Windows 표시 언어를 기본값으로 사용하며, 지원되지 않는 언어는 영어로 표시됩니다. 기존 데이터가 있고 언어 설정이 없다면 일본어를 사용합니다. 언어를 바꿔도 작품명·크리에이터·태그·개인 메모·이전 기록은 원문 그대로입니다. 외부 웹페이지와 일부 Windows 대화상자는 원래 언어 또는 OS 언어를 사용하며 번역이 없는 앱 문구는 일본어로 표시됩니다.

## 데이터 및 검증

라이브러리, 메모, 재생 위치 및 내장 브라우저 프로필은 `%LOCALAPPDATA%\LumaDesktop`에 저장됩니다. 추천 순위는 PC에서 계산하지만 로그인·동기화·검색·썸네일·필터 갱신에는 외부 통신이 발생할 수 있습니다. 게시물 목록 동기화는 동영상 자체 저장을 뜻하지 않습니다. 공개 이슈에 계정 정보, 쿠키, 비공개 URL 또는 브라우저 프로필을 올리지 마세요.

16.5의 언어와 화면 검증은 격리된 합성 데이터로 수행했으며 실제 서비스의 로그인·동기화·재생을 다시 테스트하지 않았습니다. ILAMA는 해당 서비스의 공식 앱이 아니며 ILAMA 자체의 라이선스는 명시되지 않았습니다.

[5개 언어 화면](SCREENS.md#language) · [언어 설정](I18N.md) · [개인정보 및 데이터](PRIVACY.md) · [사용 안내](GUIDE.md) · [외부 구성요소](THIRD_PARTY.md)
