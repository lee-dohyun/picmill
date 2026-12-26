"""테스트용 파일을 만든다. 결과는 tests/PicMill.Core.Tests/Fixtures에 넣어 두었고, 바꿀 때만 다시 실행한다.

필요한 패키지: pip install pikepdf pillow
"""
from pathlib import Path

import pikepdf
from PIL import Image

OUT = Path(__file__).resolve().parent.parent / "tests" / "PicMill.Core.Tests" / "Fixtures"
KOREAN = "한국어 문서 번호 2026"


def pdf_objects(objects: list[bytes]) -> bytes:
    body, offsets = b"%PDF-1.7\n", []
    for number, content in enumerate(objects, 1):
        offsets.append(len(body))
        body += b"%d 0 obj\n%s\nendobj\n" % (number, content)
    start = len(body)
    body += b"xref\n0 %d\n0000000000 65535 f \n" % (len(objects) + 1)
    body += b"".join(b"%010d 00000 n \n" % o for o in offsets)
    return body + b"trailer\n<< /Size %d /Root 1 0 R >>\nstartxref\n%d\n%%%%EOF\n" % (len(objects) + 1, start)


def not_embedded(base_font: bytes, encoding: bytes, text: bytes) -> bytes:
    """글꼴 이름만 적고 글꼴 파일은 넣지 않은 PDF."""
    stream = b"BT /F1 28 Tf 40 70 Td <" + text.hex().encode() + b"> Tj ET"
    return pdf_objects([
        b"<< /Type /Catalog /Pages 2 0 R >>",
        b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 560 160] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
        b"<< /Length %d >>\nstream\n%s\nendstream" % (len(stream), stream),
        b"<< /Type /Font /Subtype /Type0 /BaseFont /" + base_font + b" /Encoding /" + encoding + b" /DescendantFonts [6 0 R] >>",
        b"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /" + base_font
        + b" /CIDSystemInfo << /Registry (Adobe) /Ordering (Korea1) /Supplement 2 >> /FontDescriptor 7 0 R /DW 1000 >>",
        b"<< /Type /FontDescriptor /FontName /" + base_font
        + b" /Flags 4 /FontBBox [0 -200 1000 900] /ItalicAngle 0 /Ascent 880 /Descent -120 /CapHeight 700 /StemV 80 >>",
    ])


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "korean-malgun.pdf").write_bytes(not_embedded(b"MalgunGothic", b"UniKS-UCS2-H", KOREAN.encode("utf-16-be")))
    # 오래된 한글 문서가 쓰는 방식: 글꼴 이름과 본문이 모두 CP949
    gulim = "".join(f"#{b:02X}" for b in "굴림".encode("cp949")).encode()
    (OUT / "korean-gulim.pdf").write_bytes(not_embedded(gulim, b"KSCms-UHC-H", KOREAN.encode("cp949")))

    for name, password in (("password.pdf", "1234"), ("password-korean.pdf", "비밀번호")):
        with pikepdf.new() as pdf:
            for _ in range(2):
                pdf.add_blank_page(page_size=(200, 100))
            pdf.save(OUT / name, encryption=pikepdf.Encryption(owner="owner-" + password, user=password, R=6), static_id=True)

    # 인쇄용 사진: 청록 100%
    Image.new("CMYK", (16, 16), (255, 0, 0, 0)).save(OUT / "cmyk.jpg", quality=95)
    frames = [Image.new("RGB", (8, 8), c) for c in ("red", "blue")]
    frames[0].save(OUT / "animated.gif", save_all=True, append_images=frames[1:], duration=100)
    # 팩스와 스캔에서 많이 쓰는 흑백 압축
    fax = Image.new("1", (32, 32), 1)
    fax.paste(0, (0, 0, 16, 32))
    fax.save(OUT / "fax-g4.tif", compression="group4")


if __name__ == "__main__":
    main()
