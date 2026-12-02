import os
import sys

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
SOURCE = Image.open(os.path.join(ROOT, "assets", "icon-source.png")).convert("RGBA")
SCALE = SOURCE.width / 1000.0

WHOLE = (150, 170, 880, 900)
FACE = (240, 250, 790, 800)
CLOSE = (300, 300, 760, 760)
PINK = (252, 30, 87)


def art(box, size):
    x0, y0, x1, y1 = (round(v * SCALE) for v in box)
    return SOURCE.crop((x0, y0, x1, y1)).resize((size, size), Image.LANCZOS)


def crop_for(size):
    if size <= 24:
        return CLOSE
    if size <= 48:
        return FACE
    return WHOLE


def rounded(img, radius):
    k = 4
    mask = Image.new("L", (img.width * k, img.height * k), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, mask.width - 1, mask.height - 1], radius=radius * k, fill=255)
    mask = mask.resize(img.size, Image.LANCZOS)
    out = img.copy()
    out.putalpha(mask)
    return out


def icon(size, box=None):
    return rounded(art(box or crop_for(size), size), max(2, round(size * 0.18)))


def opaque(size, box=WHOLE):
    return art(box, size).convert("RGB")


def mac(size=1024):
    inner = round(size * 824 / 1024)
    pad = (size - inner) // 2
    face = rounded(art(WHOLE, inner), round(inner * 0.225))
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    shadow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    shadow.paste((0, 0, 0, 110), (pad, pad + round(size * 0.012)), face)
    canvas.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(size * 0.012)))
    canvas.alpha_composite(face, (pad, pad))
    return canvas


def save(img, *parts):
    path = os.path.join(ROOT, *parts)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save(path, optimize=True)
    return path


def ico(*parts):
    sizes = [16, 24, 32, 48, 64, 128, 256]
    frames = [icon(s) for s in sizes]
    path = os.path.join(ROOT, *parts)
    frames[-1].save(path, format="ICO", sizes=[(s, s) for s in sizes], append_images=frames[:-1])


def store(folder):
    os.makedirs(folder, exist_ok=True)
    for name, size in [("Square44x44Logo.scale-100", 44), ("Square44x44Logo.scale-200", 88), ("Square71x71Logo.scale-100", 71),
                       ("Square150x150Logo.scale-100", 150), ("Square150x150Logo.scale-200", 300), ("Square310x310Logo.scale-100", 310),
                       ("StoreLogo.scale-100", 50), ("StoreLogo.scale-200", 100)]:
        icon(size).save(os.path.join(folder, name + ".png"), optimize=True)
    for size in [16, 24, 32, 48, 256]:
        icon(size).save(os.path.join(folder, "Square44x44Logo.targetsize-%d.png" % size), optimize=True)
        icon(size).save(os.path.join(folder, "Square44x44Logo.targetsize-%d_altform-unplated.png" % size), optimize=True)
    wide = Image.new("RGBA", (310, 150), PINK + (255,))
    wide.alpha_composite(icon(118), (96, 16))
    wide.save(os.path.join(folder, "Wide310x150Logo.scale-100.png"), optimize=True)


def main():
    ico("assets", "chip.ico")
    ico("site", "assets", "chip.ico")
    save(icon(64), "assets", "icon-tray.png")
    save(icon(256), "cross", "icon.png")
    save(mac(), "cross", "mac", "icon-1024.png")
    save(opaque(192), "site", "remote", "icons", "icon-192.png")
    save(opaque(512), "site", "remote", "icons", "icon-512.png")
    save(opaque(512, (90, 110, 940, 960)), "site", "remote", "icons", "icon-maskable-512.png")
    save(opaque(180), "site", "remote", "icons", "apple-touch-icon.png")
    save(SOURCE.resize((432, 432), Image.LANCZOS), "android", "app", "src", "main", "res", "drawable-nodpi", "capri_icon_art.png")
    save(art(WHOLE, 512), "quest", "Assets", "Capri", "Icon", "capri-icon.png")
    if len(sys.argv) > 1:
        store(sys.argv[1])


main()
