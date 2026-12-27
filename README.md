<img src="packaging/icon/icon.svg" width="96" alt="">

# PicMill

[English](README.en.md)

여러 PDF와 이미지를 한 번에 변환하고, 크기를 맞추고, 자르고, 글자를 뽑아내는 Windows용 무료 오픈소스 앱입니다.

> **상태: 개발 중.** v0.1.0 공개를 준비하고 있습니다. 진행 상황은 [마일스톤](https://github.com/lee-dohyun/picmill/milestones)에서 볼 수 있습니다.

## 만들려는 기능

| 기능 | 버전 |
|---|---|
| PDF를 PNG·JPG·WebP로 변환, 이미지 형식 일괄 변환 | v0.1 |
| 이미지 크기 일괄 조정, 일괄 자르기 | v0.2 |
| 이미지·PDF에서 한국어·영어 글자 추출(OCR) | v0.3 |
| Microsoft Store 등록 | v1.0 |

그다음에 검토할 기능은 [`idea` 라벨](https://github.com/lee-dohyun/picmill/issues?q=is%3Aissue+is%3Aopen+label%3Aidea)에 모아 둡니다.

## 지금 할 수 있는 일

- PDF, PNG, JPG, WebP, BMP, GIF, TIFF를 PNG, JPG, WebP로 한꺼번에 바꿉니다. 폴더째 넣을 수도 있습니다.
- PDF는 쪽 범위와 해상도를 고를 수 있고, 암호가 걸린 파일도 열 수 있습니다.
- 휴대폰 사진의 방향과 색을 바로잡아 저장합니다. 촬영 위치 같은 사진 정보는 결과 파일에 남지 않습니다.
- 저장할 폴더와 파일 이름을 정할 수 있습니다. 같은 이름이 있으면 번호를 붙이거나 건너뜁니다.

움직이는 GIF와 WebP는 첫 장면만 저장합니다.

## 원칙

- **파일은 PC 밖으로 나가지 않습니다.** 기본 기능은 모두 인터넷 연결 없이 동작합니다.
- **원본을 덮어쓰지 않습니다.** 결과는 항상 새 파일로 저장합니다.
- **무료이고 광고가 없습니다.**

## 설치

Windows 10·11(x64)에서 씁니다. [배포 페이지](https://github.com/lee-dohyun/picmill/releases)에서 압축 파일을 내려받아 풀고 `PicMill.exe`를 실행하세요. 아직 서명이 없어 Windows 경고가 뜹니다. 이유와 파일 확인 방법은 [설치 안내](docs/INSTALL.md)에 있습니다.

## 직접 빌드하기

[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)가 필요합니다. Windows와 Linux에서 빌드됩니다.

```
dotnet test
dotnet run --project src/PicMill.App
```

`dotnet run --project src/PicMill.App -- --self-test result`를 실행하면 변환, 글자 추출, 화면이 이 PC에서 동작하는지 확인하고 `result/report.json`에 결과를 남깁니다.

## 문서

- [설치 안내](docs/INSTALL.md)
- [변경 내역](CHANGELOG.md)
- [작업 계획](docs/PLAN.md)
- [배포하는 방법](docs/RELEASING.md)
- [기술 선택과 이유](docs/adr/0001-tech-stack.md)

의견과 기능 제안은 [이슈](https://github.com/lee-dohyun/picmill/issues)로 남겨 주세요. 한국어와 영어 모두 괜찮습니다.

## 만든 사람

이도현 ([@lee-dohyun](https://github.com/lee-dohyun))

## 라이선스

[Apache License 2.0](LICENSE). 포함한 외부 구성 요소의 라이선스는 배포 파일의 `THIRD-PARTY-NOTICES.txt`에 있습니다.
