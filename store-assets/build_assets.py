import os
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS_DIR = os.path.join(ROOT, "assets")
STORE_DIR = os.path.join(ROOT, "store-assets")
MSIX_ASSETS = os.path.join(ROOT, "store", "msix", "Assets")
DOCS_DIR = os.path.join(ROOT, "docs")

os.makedirs(ASSETS_DIR, exist_ok=True)
os.makedirs(STORE_DIR, exist_ok=True)
os.makedirs(MSIX_ASSETS, exist_ok=True)
os.makedirs(DOCS_DIR, exist_ok=True)

def draw_neonpulse_icon(size):
    # Supersample 2x for crisp anti-aliased vector quality
    ss = size * 2
    img = Image.new("RGBA", (ss, ss), (10, 12, 22, 255))
    draw = ImageDraw.Draw(img)

    # Subtle radial background glow
    for r in range(ss // 2, 0, -max(2, ss // 40)):
        t = 1.0 - (r / (ss / 2.0))
        c = (
            int(10 + 28 * t),
            int(12 + 10 * t),
            int(26 + 44 * t),
            255
        )
        cx, cy = ss // 2, ss // 2
        draw.ellipse((cx - r, cy - r, cx + r, cy + r), fill=c)

    # Outer rounded frame with neon cyan/magenta accents
    pad = int(ss * 0.08)
    rad = int(ss * 0.18)
    draw.rounded_rectangle(
        (pad, pad, ss - pad, ss - pad),
        radius=rad,
        fill=(14, 18, 34, 255),
        outline=(0, 229, 255, 255),
        width=max(2, int(ss * 0.032))
    )

    # Perspective synthwave speed lines at bottom
    cx = ss // 2
    horizon_y = int(ss * 0.68)
    bot_y = int(ss * 0.86)
    for dx in (-0.28, -0.14, 0.0, 0.14, 0.28):
        x1 = int(cx + dx * ss * 0.45)
        x2 = int(cx + dx * ss * 1.15)
        draw.line((x1, horizon_y, x2, bot_y), fill=(255, 46, 147, 170), width=max(1, int(ss * 0.014)))

    draw.line((int(ss * 0.16), horizon_y, int(ss * 0.84), horizon_y), fill=(255, 46, 147, 220), width=max(1, int(ss * 0.018)))

    # Glowing chevron neon ship in center-top
    glow_layer = Image.new("RGBA", (ss, ss), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow_layer)
    ship_pts = [
        (cx, int(ss * 0.20)),
        (int(ss * 0.72), int(ss * 0.62)),
        (cx, int(ss * 0.51)),
        (int(ss * 0.28), int(ss * 0.62)),
    ]
    gd.polygon(ship_pts, fill=(0, 229, 255, 160))
    glow_layer = glow_layer.filter(ImageFilter.GaussianBlur(radius=max(2, ss * 0.04)))
    img = Image.alpha_composite(img, glow_layer)
    draw = ImageDraw.Draw(img)

    # Crisp ship body + cyan core
    draw.polygon(ship_pts, fill=(14, 26, 46, 255), outline=(0, 240, 255, 255))
    inner_pts = [
        (cx, int(ss * 0.27)),
        (int(ss * 0.63), int(ss * 0.57)),
        (cx, int(ss * 0.48)),
        (int(ss * 0.37), int(ss * 0.57)),
    ]
    draw.polygon(inner_pts, fill=(0, 229, 255, 255))

    # Thruster magenta core
    thruster = [
        (int(cx - ss * 0.06), int(ss * 0.55)),
        (int(cx + ss * 0.06), int(ss * 0.55)),
        (cx, int(ss * 0.72)),
    ]
    draw.polygon(thruster, fill=(255, 46, 147, 255))

    return img.resize((size, size), Image.LANCZOS)

def draw_wide_tile(w, h):
    img = Image.new("RGBA", (w, h), (11, 14, 26, 255))
    icon = draw_neonpulse_icon(int(h * 0.72))
    img.paste(icon, ((w - icon.width) // 2, (h - icon.height) // 2), icon)
    return img

def main():
    icon_512 = draw_neonpulse_icon(512)
    icon_512.save(os.path.join(ASSETS_DIR, "icon-512.png"))
    icon_512.save(os.path.join(STORE_DIR, "icon-512.png"))

    ico_sizes = [(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)]
    icon_512.save(os.path.join(ASSETS_DIR, "app.ico"), format="ICO", sizes=ico_sizes)
    icon_512.save(os.path.join(DOCS_DIR, "favicon.ico"), format="ICO", sizes=[(16, 16), (32, 32), (48, 48)])

    icon_specs = [
        (300, "icon-300.png", False),
        (50, "logo-50.png", True),
        (44, "tile-44.png", True),
        (71, "tile-71.png", True),
        (150, "tile-150.png", True),
        (310, "tile-310.png", True),
    ]
    msix_map = {
        "logo-50.png": "StoreLogo.png",
        "tile-44.png": "Square44x44Logo.png",
        "tile-71.png": "Square71x71Logo.png",
        "tile-150.png": "Square150x150Logo.png",
        "tile-310.png": "Square310x310Logo.png",
    }

    for sz, fname, in_msix in icon_specs:
        im = draw_neonpulse_icon(sz)
        im.save(os.path.join(STORE_DIR, fname))
        if in_msix:
            im.save(os.path.join(MSIX_ASSETS, msix_map[fname]))

    wide = draw_wide_tile(310, 150)
    wide.save(os.path.join(STORE_DIR, "tile-wide-310x150.png"))
    wide.save(os.path.join(MSIX_ASSETS, "Wide310x150Logo.png"))

    splash = draw_wide_tile(620, 300)
    splash.save(os.path.join(STORE_DIR, "splash-620x300.png"))
    splash.save(os.path.join(MSIX_ASSETS, "SplashScreen.png"))
    print("Generated NeonPulse icons and MSIX tiles.")

if __name__ == "__main__":
    main()
