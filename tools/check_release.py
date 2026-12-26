"""버전 표기가 서로 맞는지 확인한다.

사용법: python tools/check_release.py [--tag v1.2.3] [--notes 저장할 파일]

--tag를 주면 태그가 앱 버전과 같은지, CHANGELOG.md에 그 버전의 내용이 있는지도 본다.
"""
import argparse
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def find(pattern: str, file: str) -> str:
    match = re.search(pattern, (ROOT / file).read_text(encoding="utf-8"))
    if not match:
        sys.exit(f"실패: {file}에서 버전을 찾지 못함")
    return match.group(1)


def notes_for(version: str) -> str | None:
    text = (ROOT / "CHANGELOG.md").read_text(encoding="utf-8")
    match = re.search(rf"^## {re.escape(version)}\b[^\n]*\n(.*?)(?=^## |\Z)", text, re.MULTILINE | re.DOTALL)
    return match.group(1).strip() if match else None


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--tag")
    parser.add_argument("--notes", type=Path)
    args = parser.parse_args()

    version = find(r"<Version>([^<]+)</Version>", "Directory.Build.props")
    package = find(r'<Identity [^>]*\bVersion="([^"]+)"', "packaging/msix/AppxManifest.xml")
    if package != f"{version}.0":
        sys.exit(f"실패: MSIX 버전 {package}이 앱 버전 {version}과 다름")
    if args.tag and args.tag != f"v{version}":
        sys.exit(f"실패: 태그 {args.tag}가 앱 버전 {version}과 다름")
    notes = notes_for(version)
    if (args.tag or args.notes) and not notes:
        sys.exit(f"실패: CHANGELOG.md에 {version}의 내용이 없음")
    if args.notes:
        install = "https://github.com/lee-dohyun/picmill/blob/main/docs/INSTALL.md"
        args.notes.write_text(
            f"{notes}\n\n## 설치\n\n`PicMill-{version}-win-x64.zip`을 내려받아 압축을 풀고 `PicMill.exe`를 실행하세요. "
            f"아직 서명이 없어 Windows 경고가 뜹니다. [설치 안내와 파일 확인 방법]({install})을 먼저 읽어 주세요.\n",
            encoding="utf-8")
    print(f"버전 {version} 확인")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
