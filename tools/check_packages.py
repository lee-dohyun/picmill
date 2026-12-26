"""복원된 NuGet 패키지의 라이선스와 SkiaSharp 버전을 검사한다. `dotnet restore` 뒤에 실행한다.

허용 목록에 없는 라이선스는 모두 실패한다. 라이선스를 파일이나 주소로만 적은 패키지는
내용을 직접 읽은 뒤 REVIEWED에 추가한다.
"""
import hashlib
import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ALLOWED = {"MIT", "Apache-2.0", "BSD-2-Clause", "BSD-3-Clause", "ISC", "Zlib", "MS-PL", "0BSD", "Unlicense"}

# 패키지 이름(소문자): (직접 확인한 라이선스, 라이선스 파일의 SHA-256). 내용이 바뀌면 다시 확인하게 실패한다.
REVIEWED = {
    "avalonia.angle.windows.natives": ("BSD-3-Clause", "bf4da21bd20bcfb5b60b7ecc67fa864a79be049e21d6178076887f178dd6c71a"),
    "clipper2": ("BSL-1.0", "8d8291caf1cee26d23acf3eb67c9f9a2d58f1c681b16a4fbe8cbfb9e3c0b5a9b"),
    "microsoft.ml.onnxruntime": ("MIT", "2f07c72751aed99790b8a4869cf2311df85a860b22ded05fa22803587a48922c"),
    "microsoft.ml.onnxruntime.managed": ("MIT", "2f07c72751aed99790b8a4869cf2311df85a860b22ded05fa22803587a48922c"),
}

# 패키지 안에 라이선스 파일이 없고 주소만 적힌 경우: (이름, 버전)마다 그 주소의 내용을 직접 읽고 추가한다.
REVIEWED_URL = {
    ("bitmiracle.libtiff.net", "2.4.660"): "BSD-3-Clause",
}


def allowed(expression: str) -> bool:
    """SPDX 표현식을 판단한다. OR은 하나만, AND는 모두 허용 목록에 있어야 한다."""
    expression = expression.replace("(", " ").replace(")", " ")
    return any(
        all(part.strip() in ALLOWED for part in re.split(r"\s+AND\s+", choice))
        for choice in re.split(r"\s+OR\s+", expression)
    )


def license_of(nuspec: Path) -> tuple[str, str]:
    metadata = next(e for e in ET.parse(nuspec).getroot() if e.tag.endswith("metadata"))
    values = {e.tag.split("}")[-1]: e for e in metadata}
    if "license" in values:
        return values["license"].get("type", ""), (values["license"].text or "").strip()
    if "licenseUrl" in values:
        return "url", (values["licenseUrl"].text or "").strip()
    return "none", ""


def file_hash(path: Path) -> str:
    return hashlib.sha256(path.read_bytes().replace(b"\r\n", b"\n")).hexdigest()


def main(root: Path) -> int:
    assets = sorted(p for d in ("src", "tests") for p in root.glob(f"{d}/*/obj/project.assets.json"))
    projects = list(root.glob("src/*/*.csproj")) + list(root.glob("tests/*/*.csproj"))
    if not assets or len(assets) != len(projects):
        print(f"복원 결과가 부족합니다({len(assets)}/{len(projects)}). dotnet restore를 먼저 실행하세요.")
        return 2

    packages: dict[tuple[str, str], Path] = {}
    for file in assets:
        data = json.loads(file.read_text(encoding="utf-8-sig"))
        for key, library in data["libraries"].items():
            if library["type"] != "package":
                continue
            name, version = key.split("/")
            folder = next(Path(f) / library["path"] for f in data["packageFolders"] if (Path(f) / library["path"]).exists())
            packages[name, version] = folder

    errors = []
    for (name, version), folder in sorted(packages.items()):
        kind, value = license_of(next(folder.glob("*.nuspec")))
        if kind == "expression":
            if not allowed(value):
                errors.append(f"{name} {version}: 허용하지 않는 라이선스 {value}")
        elif kind == "url" and (name.lower(), version) in REVIEWED_URL:
            continue
        elif kind != "file" or REVIEWED.get(name.lower(), ("", ""))[1] != file_hash(folder / value.replace("\\", "/")):
            errors.append(f"{name} {version}: 라이선스를 직접 확인해야 함 ({kind}: {value or '없음'})")

    skia = {version for name, version in packages if name == "SkiaSharp" or name.startswith("SkiaSharp.NativeAssets.")}
    if len(skia) != 1:
        errors.append(f"SkiaSharp 관련 패키지 버전이 서로 다름: {sorted(skia)}")

    for error in errors:
        print(f"실패: {error}")
    print(f"패키지 {len(packages)}개 검사, 문제 {len(errors)}개, SkiaSharp {', '.join(sorted(skia))}")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(Path(__file__).resolve().parent.parent))
