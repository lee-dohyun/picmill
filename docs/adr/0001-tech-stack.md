# ADR 0001. 기술 선택

- 상태: 채택 (2026-12-26). 아직 코드가 없어 지금은 바꾸는 비용이 작다.

## 결정

C# / .NET 10과 Avalonia로 만들고, MSIX로 묶어 Microsoft Store에 올린다.

| 역할 | 선택 | 라이선스 |
|---|---|---|
| 화면 | Avalonia 12 | MIT |
| PDF를 이미지로 | PDFtoImage (PDFium) | MIT |
| 이미지 처리, 이미지로 PDF 만들기 | SkiaSharp | MIT |
| TIFF 읽기 (SkiaSharp가 지원하지 않음) | BitMiracle.LibTiff.NET | BSD-3-Clause |
| 글자 추출 | RapidOcrNet + ONNX Runtime | Apache-2.0, MIT |
| 한국어 모델 | korean_PP-OCRv5_mobile_rec (약 13MB) | Apache-2.0 |
| 배포 | MSIX (Store가 무료로 서명) | - |

## 이유

- **비용 없이 배포할 수 있다.** MSIX로 Store에 올리면 Microsoft가 다시 서명한다. EXE·MSI로 올리면 인증서를 직접 사야 한다. ([서명 방법 비교](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options))
- **화면까지 Linux에서 자동으로 검사할 수 있다.** Avalonia는 모니터 없이 화면을 그려 이미지로 저장할 수 있다. Windows가 꼭 필요한 검사는 설치, Store, 탐색기 연동으로 줄어든다.
- **변환 엔진, 화면, 명령줄 도구를 한 언어로 만든다.**

## 검토한 다른 방법

| 방법 | 고르지 않은 이유 | 다시 볼 조건 |
|---|---|---|
| WinUI 3 | Windows다운 모양은 가장 낫지만 Windows에서만 빌드하고 확인할 수 있다 | Avalonia에서 접근성이나 한글 입력 문제가 풀리지 않을 때 |
| Tauri | 자체 도구가 EXE·MSI만 만든다. MSIX는 공개 미리보기 단계인 winapp CLI가 필요하다 | Tauri가 MSIX를 정식 지원할 때 |
| Electron | 브라우저를 통째로 포함해 앱이 커진다 | 웹 화면을 그대로 재사용할 필요가 생길 때 |
| PWA | 탐색기 메뉴, 명령줄 등 Windows 연동이 어렵다 | 설치 없는 웹 버전을 만들 때 |

## 확인한 결과 (2026-12-26)

앱에 `--self-test`를 넣고 GitHub Actions에서 실행했다. PDF 변환, 자르기, 크기 조정, 한국어 글자 추출, 창 표시를 차례로 확인한다. PR마다 다시 실행된다.

| 항목 | Windows, 압축 파일 | Windows, MSIX 설치 |
|---|---|---|
| 전체 확인 | 통과 | 통과 (설치, 실행, 삭제) |
| PDF 20쪽을 200DPI PNG로 | 2.0초 | 2.5초 |
| 한 쪽 글자 추출 (모델 읽기 포함) | 0.7초 | 1.2초 |
| 최대 메모리 | 368MB | 372MB |
| 파일 크기 | 76.9MB | 76.3MB |

환경은 Windows 10.0.26100(Windows Server 2025) x64, .NET 10이다. 시간은 한 번씩 잰 값이다.

- **SkiaSharp 관련 패키지는 버전을 모두 같게 고정해야 한다.** 그대로 두면 PDFtoImage가 쓰는 4.159.0과 다른 패키지가 가져오는 3.119 네이티브 파일이 섞여 실행되지 않는다. `Directory.Packages.props`에서 고정하고 `tools/check_packages.py`가 검사한다.
- **Linux에서는 `SkiaSharp.NativeAssets.Linux`를 써야 한다.** `NoDependencies` 판은 시스템 글꼴에서 한글을 찾지 못했다.
- **글자 추출 결과는 글꼴에 따라 다르다.** 같은 네 줄을 맑은 고딕(Windows)에서는 모두 읽었고 띄어쓰기 한 곳만 빠졌다. Noto Sans CJK(Linux)에서는 첫 줄이 통째로 빠졌다. 원인은 이슈 #17에서 찾는다.

아직 확인하지 않은 것: 한글 조합 입력, Windows 11 일반 PC, Store가 서명한 설치 파일.

## 쓰지 않을 것

- **PDFsharp**: 현재 저장소의 라이선스가 AGPL과 상용 중 선택이다.
- **MuPDF, Ghostscript**: AGPL이다.
- **PP-OCRv6 모델로 한국어 읽기**: 글자 사전에 한글 음절이 하나도 없다. 버전 숫자만 보고 올리면 한국어를 읽지 못한다.
