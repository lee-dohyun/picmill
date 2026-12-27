"""packaging/icon의 SVG로 앱 아이콘과 MSIX 이미지를 만든다. 그림을 고쳤을 때만 실행한다.

사용법: python tools/make_icons.py <Chrome 또는 Chromium 실행 파일>   (Pillow 필요)
"""
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
ICON = ROOT / "packaging/icon"
ASSETS = ROOT / "packaging/msix/Assets"
ICO_SIZES = (16, 20, 24, 32, 40, 48, 64, 128, 256)
SCALES = (100, 125, 150, 200, 400)
TARGETS = (16, 24, 32, 48, 256)
TILES = {"StoreLogo": 50, "Square44x44Logo": 44, "Square150x150Logo": 150}


def render(chrome: str, folder: Path, size: int) -> Image.Image:
    # 작은 크기는 글줄을 빼고 풍차를 키운 그림을 쓴다
    source = ICON / ("icon.svg" if size >= 32 else "icon-small.svg")
    page, shot = folder / f"{size}.html", folder / f"{size}.png"
    page.write_text(f'<body style="margin:0"><img src="{source.as_uri()}" width="{size}" height="{size}" style="display:block">', encoding="utf-8")
    subprocess.run([chrome, "--headless", "--no-sandbox", "--hide-scrollbars", "--allow-file-access-from-files",
                    "--default-background-color=00000000", f"--user-data-dir={folder / f'profile{size}'}",
                    f"--window-size={max(size, 500)},{max(size, 500)}", f"--screenshot={shot}", page.as_uri()],
                   check=True, capture_output=True)
    return Image.open(shot).convert("RGBA").crop((0, 0, size, size))


def main() -> None:
    names = {}
    for name, base in TILES.items():
        for scale in SCALES:
            names[f"{name}.scale-{scale}.png"] = (base * scale + 50) // 100
    for size in TARGETS:
        names[f"Square44x44Logo.targetsize-{size}.png"] = size
        # 작업 표시줄에서 배경판 없이 보이게 한다
        names[f"Square44x44Logo.targetsize-{size}_altform-unplated.png"] = size

    sizes = sorted({*ICO_SIZES, *names.values()})
    with tempfile.TemporaryDirectory() as folder, ThreadPoolExecutor(4) as pool:
        images = dict(zip(sizes, pool.map(lambda size: render(sys.argv[1], Path(folder), size), sizes)))

    ico = ROOT / "src/PicMill.App/Assets/PicMill.ico"
    images[256].save(ico, sizes=[(s, s) for s in ICO_SIZES], append_images=[images[s] for s in ICO_SIZES[:-1]])
    for old in ASSETS.glob("*.png"):
        old.unlink()
    for name, size in names.items():
        images[size].save(ASSETS / name, optimize=True)
    print(f"ICO {len(ICO_SIZES)}개 크기, MSIX 이미지 {len(names)}개")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
