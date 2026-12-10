"""Draws the Microsoft Store logo images into store/out/store-art/.

    python store/make_store_art.py

The NotchWin icon is redrawn as vector shapes (same colors and layout as Assets/NotchWin.png),
so it stays sharp at any size. The background is store/out/NotchWin-wallpaper.png if it exists.
"""
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent
OUT = ROOT / "out" / "store-art"
WALLPAPER = ROOT / "out" / "NotchWin-wallpaper.png"
FONTS = Path("C:/Windows/Fonts")


def icon(size: int) -> Image.Image:
    """The app icon at size x size, drawn at 4x and scaled down for smooth edges."""
    s = size * 4
    k = s / 256  # the original icon is 256 px
    # diagonal gradient, top-left blue to bottom-right purple
    vertical = Image.linear_gradient("L")  # 0 at the top, 255 at the bottom
    horizontal = vertical.transpose(Image.Transpose.ROTATE_90)  # 0 at the left, 255 at the right
    grad = ImageChops.add(vertical, horizontal, scale=2.0).resize((s, s), Image.BICUBIC)
    a, b = Image.new("RGB", (s, s), (82, 125, 232)), Image.new("RGB", (s, s), (52, 38, 128))
    body = Image.composite(b, a, grad)
    mask = Image.new("L", (s, s), 0)
    ImageDraw.Draw(mask).rounded_rectangle([10 * k, 10 * k, 246 * k, 246 * k], radius=44 * k, fill=255)
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    img.paste(body, (0, 0), mask)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([38 * k, 88 * k, 218 * k, 153 * k], radius=32 * k, fill=(0, 0, 0), outline=(70, 70, 80), width=max(1, int(1.5 * k)))
    d.ellipse([62 * k, 110 * k, 84 * k, 132 * k], fill=(48, 209, 88))
    d.rounded_rectangle([101 * k, 113 * k, 155 * k, 129 * k], radius=8 * k, fill=(255, 255, 255))
    d.ellipse([172 * k, 110 * k, 194 * k, 132 * k], fill=(255, 214, 10))
    return img.resize((size, size), Image.LANCZOS)


def background(w: int, h: int) -> Image.Image:
    if WALLPAPER.exists():
        bg = Image.open(WALLPAPER).convert("RGB")
        scale = max(w / bg.width, h / bg.height)
        bg = bg.resize((round(bg.width * scale), round(bg.height * scale)), Image.LANCZOS)
        left, top = (bg.width - w) // 2, (bg.height - h) // 2
        return bg.crop((left, top, left + w, top + h)).filter(ImageFilter.GaussianBlur(w / 400))
    return Image.new("RGB", (w, h), (24, 22, 60))


def with_shadow(canvas: Image.Image, art: Image.Image, x: int, y: int) -> None:
    shadow = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    alpha = art.split()[3].point(lambda v: v * 0.55)
    shadow.paste((0, 0, 0, 255), (x, y + art.height // 30), alpha)
    canvas.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(art.height / 18)))
    canvas.alpha_composite(art, (x, y))


def text_center(d: ImageDraw.ImageDraw, cx: int, y: int, text: str, font, fill) -> None:
    w = d.textlength(text, font=font)
    d.text((cx - w / 2, y), text, font=font, fill=fill)


def titled(w: int, h: int, icon_size: int, icon_top: int, title_px: int, sub_px: int) -> Image.Image:
    img = background(w, h).convert("RGBA")
    with_shadow(img, icon(icon_size), (w - icon_size) // 2, icon_top)
    d = ImageDraw.Draw(img)
    y = icon_top + icon_size + int(title_px * 0.55)
    text_center(d, w // 2, y, "NotchWin", ImageFont.truetype(str(FONTS / "segoeuib.ttf"), title_px), (255, 255, 255))
    text_center(d, w // 2, y + int(title_px * 1.25), "Notch for Windows",
                ImageFont.truetype(str(FONTS / "segoeuil.ttf"), sub_px), (215, 215, 235))
    return img.convert("RGB")


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    titled(1440, 2160, 640, 560, 170, 96).save(OUT / "poster-9x16-1440x2160.png")
    titled(2160, 2160, 820, 420, 220, 120).save(OUT / "boxart-1x1-2160x2160.png")
    for n in (300, 150, 71):
        tile = background(n, n).convert("RGBA")
        art = icon(int(n * 0.78))
        tile.alpha_composite(art, ((n - art.width) // 2, (n - art.height) // 2))
        tile.convert("RGB").save(OUT / f"tile-{n}x{n}.png")
    print("\n".join(str(p) for p in sorted(OUT.glob("*.png"))))


if __name__ == "__main__":
    main()
