# 배포하는 방법

1. `Directory.Build.props`와 `packaging/msix/AppxManifest.xml`의 버전을 올리고 `CHANGELOG.md`에 그 버전의 내용을 적습니다.
2. PR을 합친 뒤 Actions의 **Release**를 `main`에서 직접 실행해 봅니다. 배포를 만들지 않고 나머지 과정을 시험합니다.
3. 합쳐진 커밋에 `v버전` 태그를 올립니다. 빌드, 확인, 해시, 빌드 출처 증명이 끝나면 배포 초안이 만들어집니다.
4. 초안의 파일을 Windows PC에서 실행해 보고 **Publish release**를 누릅니다. 이때부터 누구나 내려받을 수 있습니다.

패키지를 추가하면 `tools/make_notices.py`가 라이선스 원문을 찾습니다. 패키지 안에 없으면 `packaging/licenses`에 넣어야 빌드가 통과합니다. `bblanchon.PDFium`은 버전을 올릴 때마다 원문을 새로 받아야 합니다.
