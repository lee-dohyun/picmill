"""게시한 앱 폴더에 LICENSE.txt와 THIRD-PARTY-NOTICES.txt를 만든다.

사용법: python tools/make_notices.py <게시한 앱 폴더>

실제로 배포되는 패키지는 게시 결과인 PicMill.deps.json에서 읽는다. 라이선스 원문은 패키지 안의 파일을 쓰고,
없으면 packaging/licenses에 넣어 둔 것을 쓴다. 둘 다 없으면 실패하므로, 패키지를 추가하면 원문도 넣어야 한다.
"""
import json
import re
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
LICENSES = ROOT / "packaging" / "licenses"
LICENSE_FILE = re.compile(r"^(licen[sc]e|third-?party-?notices)(\.(txt|md))?$", re.IGNORECASE)


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8-sig", errors="replace").replace("\r\n", "\n").strip()


def package_folder(name: str, version: str) -> Path | None:
    assets = json.loads((ROOT / "src/PicMill.App/obj/project.assets.json").read_text(encoding="utf-8-sig"))
    for folder in assets["packageFolders"]:
        path = Path(folder) / name.lower() / version.lower()
        if path.exists():
            return path
    return None


def text_of(name: str, version: str) -> str | None:
    folder = package_folder(name, version)
    found = sorted(p for p in folder.iterdir() if p.is_file() and LICENSE_FILE.match(p.name)) if folder else []
    if found:
        # 고지 파일만 있고 라이선스 본문이 없는 패키지는 아래 모음에서 본문을 더한다
        texts = [read(p) for p in found]
        if any(p.name.lower().startswith("licen") for p in found):
            return "\n\n".join(texts)
        extra = LICENSES / f"{name.lower()}.txt"
        return "\n\n".join([read(extra), *texts]) if extra.exists() else None
    family = "avalonia" if name.lower().startswith("avalonia.") else name.lower()
    # 여러 라이브러리를 품은 패키지는 버전마다 내용이 달라 파일 이름에 버전을 넣는다
    for candidate in (f"{name.lower()}.{version}.txt", f"{family}.txt"):
        if (LICENSES / candidate).exists():
            return read(LICENSES / candidate)
    return None


def main(app: Path) -> int:
    deps = json.loads((app / "PicMill.deps.json").read_text(encoding="utf-8-sig"))
    target = deps["targets"][deps["runtimeTarget"]["name"]]
    groups: dict[str, list[str]] = {}
    missing = []
    for key, value in target.items():
        name, version = key.split("/")
        if name.startswith("PicMill") or not (value.get("runtime") or value.get("native")):
            continue
        name = name.removeprefix("runtimepack.")
        text = text_of(name, version)
        if text is None:
            missing.append(key)
        else:
            groups.setdefault(text, []).append(f"{name} {version}")

    models = sorted(p.name for p in (app / "models").rglob("*") if p.is_file())
    if models:
        groups[read(LICENSES / "models.txt")] = [f"{m} (PaddleOCR / RapidOCR)" for m in models]

    if missing:
        print(f"실패: 라이선스 원문이 없음: {', '.join(missing)}. packaging/licenses에 추가하세요.")
        return 1

    line = "=" * 80
    parts = ["PicMill includes the following third-party components.\n"
             "PicMill에는 아래 외부 구성 요소가 들어 있습니다.\n",
             "\n".join(sorted(f"- {n}" for names in groups.values() for n in names))]
    parts += [f"{line}\n" + "\n".join(names) + f"\n{line}\n\n{text}" for text, names in groups.items()]
    # 메모장에서도 줄이 바뀌게 CRLF로, 한글이 깨지지 않게 BOM을 넣어 저장한다
    (app / "THIRD-PARTY-NOTICES.txt").write_text("\n\n".join(parts) + "\n", encoding="utf-8-sig", newline="\r\n")
    shutil.copyfile(ROOT / "LICENSE", app / "LICENSE.txt")
    print(f"구성 요소 {sum(map(len, groups.values()))}개의 라이선스를 적음")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    sys.exit(main(Path(sys.argv[1])))
