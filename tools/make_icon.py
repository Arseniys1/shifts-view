"""Генерирует иконку приложения (Assets/app.ico и app.png).

Запуск из корня репозитория:
    python tools/make_icon.py
Требуется Pillow.
"""
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "src" / "ShiftsView" / "Assets"
S = 1024


def main() -> None:
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))

    # Синий градиент в скруглённом квадрате.
    grad = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grad)
    top = (0x3B, 0x82, 0xF6)
    bottom = (0x1D, 0x4E, 0xD8)
    for y in range(S):
        t = y / (S - 1)
        color = tuple(int(a + (b - a) * t) for a, b in zip(top, bottom)) + (255,)
        gd.line([(0, y), (S, y)], fill=color)

    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle([40, 40, S - 40, S - 40], radius=190, fill=255)
    img.paste(grad, (0, 0), mask)

    # Ближний свет сверху.
    shine = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(shine).rounded_rectangle(
        [80, 70, S - 80, 360], radius=140, fill=(255, 255, 255, 26)
    )
    img = Image.alpha_composite(
        img,
        Image.composite(shine, Image.new("RGBA", (S, S), (0, 0, 0, 0)), mask),
    )

    # Тень календаря.
    page = [212, 300, 812, 812]
    shadow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).rounded_rectangle(
        [page[0] + 8, page[1] + 24, page[2] + 8, page[3] + 24], radius=80, fill=(0, 0, 0, 70)
    )
    img = Image.alpha_composite(img, shadow)

    draw = ImageDraw.Draw(img)
    draw.rounded_rectangle(page, radius=80, fill=(255, 255, 255, 255))

    header = [page[0], page[1], page[2], page[1] + 190]
    hdr = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    hd = ImageDraw.Draw(hdr)
    hd.rounded_rectangle(header, radius=80, fill=(0x25, 0x63, 0xEB, 255))
    hd.rectangle([header[0], header[3] - 80, header[2], header[3]], fill=(0x25, 0x63, 0xEB, 255))
    img = Image.alpha_composite(img, hdr)

    draw = ImageDraw.Draw(img)

    # Кольца блокнота.
    for x in (390, 634):
        draw.rounded_rectangle([x - 26, 250, x + 26, 380], radius=26, fill=(0xE0, 0xEC, 0xFF, 255))
        draw.rounded_rectangle([x - 26, 250, x + 26, 330], radius=26, fill=(0x93, 0xC5, 0xFD, 255))

    # Галочка.
    check = [(400, 600), (475, 675), (640, 500)]
    draw.line(check, fill=(0x16, 0xA3, 0x4A, 255), width=64, joint="curve")
    for x, y in check:
        draw.ellipse([x - 32, y - 32, x + 32, y + 32], fill=(0x16, 0xA3, 0x4A, 255))

    # Дни календаря.
    for i in range(3):
        cx = 390 + i * 112
        draw.ellipse([cx - 20, 700, cx + 20, 740], fill=(0xBF, 0xDB, 0xFE, 255))
        draw.ellipse([cx - 20, 760, cx + 20, 800], fill=(0xDB, 0xEA, 0xFE, 255))

    ASSETS.mkdir(parents=True, exist_ok=True)
    img.resize((256, 256), Image.LANCZOS).save(ASSETS / "app.png")
    img.save(
        ASSETS / "app.ico",
        format="ICO",
        sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)],
    )
    print("Иконка сохранена:", ASSETS / "app.ico")


if __name__ == "__main__":
    main()
