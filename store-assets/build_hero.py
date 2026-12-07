import os, math
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STORE_DIR = os.path.join(ROOT, "store-assets")
DOCS_DIR = os.path.join(ROOT, "docs")

def render_super_hero_no_text():
    w, h = 1920, 1080
    img = Image.new("RGBA", (w, h), (10, 12, 24, 255))
    draw = ImageDraw.Draw(img)

    # Sky radial glow gradient
    for y in range(0, 420, 4):
        t = y / 420.0
        col = (int(10 + 28 * t), int(12 + 6 * t), int(26 + 44 * t), 255)
        draw.rectangle((0, y, w, y + 4), fill=col)

    # Retro sliced synthwave sun
    cx, cy, r = w // 2, 370, 210
    sun_layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sun_layer)
    for dy in range(-r, r + 1, 2):
        ratio = (dy + r) / (2.0 * r)
        col = (255, int(218 - 170 * ratio), int(64 + 84 * ratio), 255)
        half = int(math.sqrt(max(0, r * r - dy * dy)))
        sd.line((cx - half, cy + dy, cx + half, cy + dy), fill=col, width=2)
    sun_glow = sun_layer.filter(ImageFilter.GaussianBlur(radius=24))
    img = Image.alpha_composite(img, sun_glow)
    img = Image.alpha_composite(img, sun_layer)
    draw = ImageDraw.Draw(img)

    # Cut horizontal sun slices
    for i in range(6):
        sy = cy + 25 + i * 32
        sh = 6 + i * 3
        draw.rectangle((cx - r - 10, sy, cx + r + 10, sy + sh), fill=(16, 14, 34, 255))

    # Dark perspective floor
    horizon_y = 420
    draw.rectangle((0, horizon_y, w, h), fill=(9, 11, 22, 255))

    # Perspective highway grid lines
    def pt(lane, ny):
        p = 0.20 + 0.80 * (ny * 0.42 + ny * ny * 0.58)
        hw = 920 * p
        y = horizon_y + (1060 - horizon_y) * ny
        ln = (lane - 2.0) / 2.25
        return (w * 0.5 + ln * hw, y)

    grid_layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grid_layer)
    for r_i in range(14):
        ny = (r_i / 14.0) ** 1.35
        a, b = pt(-0.55, ny), pt(4.55, ny)
        gd.line((a[0], a[1], b[0], b[1]), fill=(255, 46, 147, 130), width=2)

    for l in range(6):
        sep = l - 0.5
        a, b = pt(sep, 0.0), pt(sep, 1.0)
        col = (255, 46, 147, 230) if (l == 0 or l == 5) else (0, 229, 255, 130)
        gd.line((a[0], a[1], b[0], b[1]), fill=col, width=4 if (l == 0 or l == 5) else 2)

    # Horizon laser line
    gd.line((0, horizon_y, w, horizon_y), fill=(0, 229, 255, 255), width=4)

    # Laser barriers & glowing energy orbs
    for lane, ny in [(0, 0.30), (2, 0.30), (1, 0.54), (4, 0.54)]:
        px, py = pt(lane, ny)
        sc = 0.25 + 0.75 * ny
        bw, bh = 160 * sc, 50 * sc
        gd.rectangle((px - bw * 0.65, py - bh * 0.75, px + bw * 0.65, py + bh * 0.75), fill=(255, 46, 147, 70))
        gd.rectangle((px - bw / 2, py - bh / 2, px + bw / 2, py + bh / 2), fill=(255, 46, 147, 235), outline=(255, 255, 255, 255), width=3)

    for lane, ny in [(3, 0.42), (2, 0.64)]:
        px, py = pt(lane, ny)
        sc = 0.25 + 0.75 * ny
        rad = 32 * sc
        gd.ellipse((px - rad * 1.6, py - rad * 1.6, px + rad * 1.6, py + rad * 1.6), fill=(0, 229, 255, 85))
        gd.ellipse((px - rad, py - rad, px + rad, py + rad), fill=(0, 229, 255, 255))
        gd.ellipse((px - rad * 0.45, py - rad * 0.45, px + rad * 0.45, py + rad * 0.45), fill=(255, 255, 255, 255))

    # Neon chevron racer + plasma exhaust trail
    sx, sy = pt(2.05, 0.84)
    for t in range(10):
        tx, ty = pt(2.05 - t * 0.04, 0.86 + t * 0.015)
        tr = max(6, 26 - t * 2)
        gd.ellipse((tx - tr, ty - tr * 0.45, tx + tr, ty + tr * 0.45), fill=(0, 229, 255, max(10, 170 - t * 16)))

    ship = [(sx, sy - 76), (sx + 92, sy + 44), (sx, sy + 12), (sx - 92, sy + 44)]
    gd.polygon(ship, fill=(18, 30, 56, 255), outline=(0, 240, 255, 255))
    inner = [(sx, sy - 42), (sx + 44, sy + 26), (sx, sy + 6), (sx - 44, sy + 26)]
    gd.polygon(inner, fill=(0, 229, 255, 255))

    img = Image.alpha_composite(img, grid_layer.filter(ImageFilter.GaussianBlur(radius=8)))
    img = Image.alpha_composite(img, grid_layer)

    # Save text-free PNG for Partner Center Super Hero slot (1920x1080 PNG without product title)
    super_png = os.path.join(STORE_DIR, "hero-super-1920x1080.png")
    img.convert("RGB").save(super_png, format="PNG")

    # Add crisp title typography for social & promo JPG banners
    promo = img.copy()
    pd = ImageDraw.Draw(promo)
    font_paths = [
        r"C:\Windows\Fonts\segoeuib.ttf",
        r"C:\Windows\Fonts\arialbd.ttf",
    ]
    fp = next((p for p in font_paths if os.path.exists(p)), None)
    if fp:
        f_title = ImageFont.truetype(fp, 118)
        f_sub = ImageFont.truetype(fp, 34)
        ttl = "NEONPULSE"
        tb = pd.textbbox((0, 0), ttl, font=f_title)
        tw = tb[2] - tb[0]
        pd.text(((w - tw) / 2 + 3, 66), ttl, font=f_title, fill=(255, 46, 147, 220))
        pd.text(((w - tw) / 2, 62), ttl, font=f_title, fill=(255, 255, 255, 255))
        sub = "60-SECOND SYNTHWAVE REFLEX ARCADE · FREE & OFFLINE"
        sb = pd.textbbox((0, 0), sub, font=f_sub)
        sw = sb[2] - sb[0]
        pd.text(((w - sw) / 2, 198), sub, font=f_sub, fill=(0, 229, 255, 255))

    promo.convert("RGB").save(os.path.join(STORE_DIR, "hero-promo-16x9.jpg"), format="JPEG", quality=93)

    # 1280x640 crop for social-banner.png
    soc = promo.crop((0, 40, w, h - 80)).resize((1280, 640), Image.LANCZOS)
    soc.convert("RGB").save(os.path.join(DOCS_DIR, "social-banner.png"), format="PNG")
    soc.convert("RGB").save(os.path.join(STORE_DIR, "banner-1280x640.png"), format="PNG")
    print("Generated hero-super-1920x1080.png, hero-promo-16x9.jpg, social-banner.png")

if __name__ == "__main__":
    render_super_hero_no_text()
