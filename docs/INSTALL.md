# 설치 안내

64비트(x64) Windows 10 버전 2004 이상 또는 Windows 11에서 쓰도록 만들었습니다. 다른 프로그램을 먼저 설치할 필요는 없습니다.

## 설치

1. [배포 페이지](https://github.com/lee-dohyun/picmill/releases)에서 `PicMill-버전-win-x64.zip`을 내려받습니다.
2. 파일을 마우스 오른쪽 버튼으로 누르고 **압축 풀기**를 고릅니다. 압축을 풀지 않고 바로 실행하면 동작하지 않습니다.
3. 푼 폴더에서 `PicMill.exe`를 실행합니다.

지울 때는 이 폴더를 지우면 됩니다. 새 버전은 새 폴더에 풀어 쓰세요. 변환한 파일은 기본으로 `사진\PicMill` 폴더에 저장되며, 앱을 지워도 남습니다.

## Windows 경고가 뜨는 이유

아직 코드 서명이 없어 Windows가 만든 곳을 확인할 수 없습니다.

- **"Windows의 PC 보호" 창:** 아래 방법으로 파일을 확인한 뒤 **추가 정보 → 실행**을 누르면 열립니다.
- **스마트 앱 컨트롤이 막는 경우:** 이 기능에는 앱 하나만 허용하는 방법이 없습니다. PicMill 때문에 끄지는 마세요. 서명된 Store 버전을 [준비하고 있습니다](https://github.com/lee-dohyun/picmill/issues/27).
- **회사나 학교 PC:** 관리자가 막아 두었을 수 있습니다. 관리자에게 문의하세요.

## 내려받은 파일 확인하기

배포 페이지의 `SHA256SUMS.txt`에 적힌 값과 아래 명령의 결과가 같으면 파일이 중간에 바뀌지 않은 것입니다. PowerShell에서 실행합니다.

```powershell
Get-FileHash .\PicMill-0.1.0-win-x64.zip
```

[GitHub CLI](https://cli.github.com)가 있으면 이 저장소의 자동 빌드가 만든 파일인지도 확인할 수 있습니다.

```powershell
gh attestation verify .\PicMill-0.1.0-win-x64.zip --repo lee-dohyun/picmill
```

## 문제가 생기면

[이슈](https://github.com/lee-dohyun/picmill/issues)에 창 제목의 버전, Windows 버전, 실패한 이유를 적어 주세요. 이슈는 누구나 볼 수 있으니 개인정보가 담긴 파일은 올리지 마세요.
