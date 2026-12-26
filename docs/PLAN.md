# 작업 계획

- 최종 수정: 2026-12-26
- 상태: M0 시작 전

이 문서는 전체 순서와 범위를 정한다. 작업별 완료 기준은 각 이슈에 있고, 진행 상황은 [마일스톤](https://github.com/lee-dohyun/picmill/milestones)에서 본다.

## 무엇을 만드나

여러 PDF와 이미지를 한 번에 변환하고, 크기를 맞추고, 자르고, 글자를 뽑아내는 Windows 앱이다. 비슷한 도구는 이미 있다. PowerToys는 크기 조정과 화면 글자 추출을 따로 제공하고, Converseen은 이미지를 일괄 변환한다. 이 앱은 **변환부터 한국어 글자 추출까지 한 화면에서, 인터넷 없이** 끝내는 데 집중한다.

## 지킬 것

- 기본 기능은 파일을 외부로 보내지 않는다.
- 원본 파일을 바꾸지 않는다.
- 일부 파일이 실패해도 나머지는 처리하고, 실패한 이유를 알려 준다.
- AGPL·GPL 라이브러리를 넣지 않는다.

기술 선택과 이유는 [ADR 0001](adr/0001-tech-stack.md)에 있다.

## 단계

### M0 기반 다지기

고른 라이브러리가 Windows에서 함께 동작하고, 변경할 때마다 자동으로 빌드와 테스트가 돈다.

- [#1](https://github.com/lee-dohyun/picmill/issues/1) 고른 라이브러리가 Windows에서 함께 동작하는지 확인
- [#2](https://github.com/lee-dohyun/picmill/issues/2) 프로젝트 뼈대 만들기
- [#3](https://github.com/lee-dohyun/picmill/issues/3) 변경할 때마다 자동으로 빌드하고 테스트하기
- [#4](https://github.com/lee-dohyun/picmill/issues/4) 테스트용 PDF와 이미지 모으기
- [#5](https://github.com/lee-dohyun/picmill/issues/5) 기여 안내와 이슈 양식 만들기
- [#6](https://github.com/lee-dohyun/picmill/issues/6) Partner Center 가입과 앱 이름 예약

### M1 변환 (v0.1)

PDF와 이미지를 여러 개 넣어 원하는 형식으로 바꾸고, 첫 버전을 GitHub에서 내려받을 수 있다.

- [#7](https://github.com/lee-dohyun/picmill/issues/7) 여러 파일을 처리하는 작업 엔진
- [#8](https://github.com/lee-dohyun/picmill/issues/8) 저장 위치와 파일 이름 규칙
- [#9](https://github.com/lee-dohyun/picmill/issues/9) PDF를 PNG·JPG·WebP로 변환
- [#10](https://github.com/lee-dohyun/picmill/issues/10) 이미지 형식 일괄 변환
- [#11](https://github.com/lee-dohyun/picmill/issues/11) 기본 화면
- [#12](https://github.com/lee-dohyun/picmill/issues/12) v0.1.0을 GitHub에서 배포

### M2 크기 조정과 자르기 (v0.2)

여러 이미지의 크기를 맞추고 같은 기준으로 자를 수 있다.

- [#13](https://github.com/lee-dohyun/picmill/issues/13) 이미지 크기 일괄 조정
- [#14](https://github.com/lee-dohyun/picmill/issues/14) 이미지 일괄 자르기
- [#15](https://github.com/lee-dohyun/picmill/issues/15) 자르기 미리보기
- [#16](https://github.com/lee-dohyun/picmill/issues/16) v0.2.0 배포

### M3 글자 추출 (v0.3)

이미지와 PDF에서 한국어와 영어 글자를 뽑아 저장할 수 있다.

- [#17](https://github.com/lee-dohyun/picmill/issues/17) 글자 추출 정확도를 재는 기준 만들기
- [#18](https://github.com/lee-dohyun/picmill/issues/18) 한국어·영어 글자 추출 엔진
- [#19](https://github.com/lee-dohyun/picmill/issues/19) 여러 파일에서 글자 뽑아 저장하기
- [#20](https://github.com/lee-dohyun/picmill/issues/20) PDF에 들어 있는 글자는 그대로 꺼내기
- [#21](https://github.com/lee-dohyun/picmill/issues/21) v0.3.0 배포

### M4 스토어 출시 (v1.0)

Microsoft Store에서 검색해 설치할 수 있다.

- [#22](https://github.com/lee-dohyun/picmill/issues/22) 한국어와 영어 화면
- [#23](https://github.com/lee-dohyun/picmill/issues/23) 키보드와 화면 낭독기로 쓸 수 있게 하기
- [#24](https://github.com/lee-dohyun/picmill/issues/24) Store용 설치 파일 만들기
- [#25](https://github.com/lee-dohyun/picmill/issues/25) 포함한 라이브러리와 모델의 라이선스 표시
- [#26](https://github.com/lee-dohyun/picmill/issues/26) 개인정보 처리방침, Store 소개, 사용 설명서
- [#27](https://github.com/lee-dohyun/picmill/issues/27) Microsoft Store에 출시
- [#28](https://github.com/lee-dohyun/picmill/issues/28) winget으로 설치할 수 있게 하기
- [#29](https://github.com/lee-dohyun/picmill/issues/29) GitHub 배포 파일에 무료 서명 받기

## 추가 기능 후보

아직 하기로 정하지 않은 기능이다. 하기로 하면 마일스톤에 넣는다.

### 먼저 검토

- [#30](https://github.com/lee-dohyun/picmill/issues/30) 이미지 여러 장을 PDF 하나로 묶기
- [#31](https://github.com/lee-dohyun/picmill/issues/31) 정한 용량 이하로 줄이기
- [#32](https://github.com/lee-dohyun/picmill/issues/32) 자주 쓰는 설정 저장
- [#33](https://github.com/lee-dohyun/picmill/issues/33) 탐색기 오른쪽 클릭 메뉴
- [#34](https://github.com/lee-dohyun/picmill/issues/34) 아이폰 사진(HEIC)과 AVIF 읽기
- [#35](https://github.com/lee-dohyun/picmill/issues/35) 사진의 위치와 촬영 정보 지우기
- [#36](https://github.com/lee-dohyun/picmill/issues/36) Claude 같은 AI 도구에서 쓸 수 있게 하기 (MCP 서버)
- [#37](https://github.com/lee-dohyun/picmill/issues/37) 명령줄 도구

### 다음에 검토

- [#38](https://github.com/lee-dohyun/picmill/issues/38) 스캔한 PDF를 검색할 수 있게 만들기
- [#39](https://github.com/lee-dohyun/picmill/issues/39) 개인정보 찾아서 가리기
- [#40](https://github.com/lee-dohyun/picmill/issues/40) 긴 이미지 나누기와 이어 붙이기
- [#41](https://github.com/lee-dohyun/picmill/issues/41) PDF 합치기, 나누기, 쪽 순서 바꾸기
- [#42](https://github.com/lee-dohyun/picmill/issues/42) 여백 자동 제거와 기울기 바로잡기
- [#43](https://github.com/lee-dohyun/picmill/issues/43) 워터마크 일괄 넣기
- [#44](https://github.com/lee-dohyun/picmill/issues/44) 표를 엑셀로 저장

### 여유가 있을 때

- [#45](https://github.com/lee-dohyun/picmill/issues/45) Claude로 글자 추출 결과 다듬기 (선택 기능)
- [#46](https://github.com/lee-dohyun/picmill/issues/46) 폴더에 넣으면 자동으로 변환
- [#47](https://github.com/lee-dohyun/picmill/issues/47) 사진 배경 지우기
- [#48](https://github.com/lee-dohyun/picmill/issues/48) ARM Windows 지원
