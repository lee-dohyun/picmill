# ADR 0001. 기술 선택

- 상태: 채택 (2026-12-26). 아직 코드가 없어 지금은 바꾸는 비용이 작다.

## 결정

C# / .NET 10과 Avalonia로 만들고, MSIX로 묶어 Microsoft Store에 올린다.

| 역할 | 선택 | 라이선스 |
|---|---|---|
| 화면 | Avalonia 12 | MIT |
| PDF를 이미지로 | PDFtoImage (PDFium) | MIT |
| 이미지 처리, 이미지로 PDF 만들기 | SkiaSharp | MIT |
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

## 확인한 결과 (2026-12-26, Linux x64, .NET SDK 10.0.405)

한 프로젝트에 위 라이브러리를 모두 넣고 실행했다. **Windows에서는 아직 확인하지 않았다.**

- **그대로 넣으면 실행되지 않는다.** PDFtoImage 6.1.0은 SkiaSharp 4.159.0을 쓰는데, 다른 패키지가 3.119 네이티브 파일을 가져온다. SkiaSharp 네이티브 패키지를 4.159.0으로 직접 고정하니 PDF 변환, 자르기, 크기 조정, 글자 추출, 화면 그리기가 모두 동작했다.
- PDF 20쪽을 200DPI PNG로 바꾸는 데 약 12초가 걸렸다. 다른 작업이 함께 도는 서버에서 한 번 잰 값이다. PDFium은 한 프로세스에서 한 번에 한 쪽만 처리한다.
- 글자 추출은 네 줄 중 세 줄이 정확했고 **첫 줄은 결과에서 빠졌다.** 원인은 아직 모른다.

## 쓰지 않을 것

- **PDFsharp**: 현재 저장소의 라이선스가 AGPL과 상용 중 선택이다.
- **MuPDF, Ghostscript**: AGPL이다.
- **PP-OCRv6 모델로 한국어 읽기**: 글자 사전에 한글 음절이 하나도 없다. 버전 숫자만 보고 올리면 한국어를 읽지 못한다.
