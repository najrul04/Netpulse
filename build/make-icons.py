"""Draws the NetPulse icons: a heartbeat pulse line on a dark rounded tile.

Run from the repository root:  python build/make-icons.py
Needs Pillow (pip install pillow). Writes:
  src/NetPulse/Assets/app.ico          production (green to blue line)
  src/NetPulse/Assets/app-staging.ico  staging (amber line)
  docs/logo.png                        512 px production logo for docs and the portfolio

The .ico files are committed, so Python is not needed to build the app. Each icon size is drawn on its own
at 4x and scaled down, so the small tray sizes stay sharp.
"""

from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
ICON_SIZES = [16, 20, 24, 32, 48, 64, 256]
SUPERSAMPLE = 4

TILE_COLOR = (0x12, 0x12, 0x14, 255)  # WindowBackgroundBrush in Palette.Dark.xaml
TILE_EDGE = (0xFF, 0xFF, 0xFF, 28)
PRODUCTION_LINE = ((0x3D, 0xDC, 0x84), (0x3B, 0x82, 0xF6))  # RunningBrush green to AccentBrush blue
STAGING_LINE = ((0xFF, 0xC8, 0x50), (0xFF, 0x9A, 0x10))  # StagingBadgeBrush amber

# Heartbeat: flat, small dip, tall spike, deep dip, flat. Points are fractions of the tile.
FULL_PULSE = [(0.10, 0.56), (0.30, 0.56), (0.36, 0.64), (0.46, 0.20), (0.56, 0.82), (0.63, 0.56), (0.90, 0.56)]
# Tray sizes: one clear spike, fewer corners.
SIMPLE_PULSE = [(0.06, 0.58), (0.32, 0.58), (0.48, 0.16), (0.64, 0.86), (0.74, 0.58), (0.94, 0.58)]


def horizontal_gradient(width, height, start, end):
    gradient = Image.new("RGBA", (width, height))
    pixels = gradient.load()
    for x in range(width):
        t = x / max(1, width - 1)
        color = tuple(round(start[i] + (end[i] - start[i]) * t) for i in range(3)) + (255,)
        for y in range(height):
            pixels[x, y] = color
    return gradient


def line_mask(size, points, width):
    mask = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(mask)
    scaled = [(x * size, y * size) for x, y in points]
    draw.line(scaled, fill=255, width=width, joint="curve")
    radius = width / 2
    for x, y in (scaled[0], scaled[-1]):
        draw.ellipse((x - radius, y - radius, x + radius, y + radius), fill=255)
    return mask


def draw_icon(size, line_colors):
    big = size * SUPERSAMPLE
    small = size <= 24
    image = Image.new("RGBA", (big, big), (0, 0, 0, 0))

    # Tile: nearly full-bleed at tray sizes so the line gets every pixel.
    inset = 0 if small else round(big * 0.04)
    corner = round(big * (0.18 if small else 0.22))
    tile = ImageDraw.Draw(image)
    tile.rounded_rectangle((inset, inset, big - 1 - inset, big - 1 - inset), radius=corner, fill=TILE_COLOR)
    if not small:
        tile.rounded_rectangle((inset, inset, big - 1 - inset, big - 1 - inset), radius=corner,
                               outline=TILE_EDGE, width=max(1, round(big * 0.008)))

    points = SIMPLE_PULSE if small else FULL_PULSE
    width = round(big * (0.13 if small else 0.075))
    mask = line_mask(big, points, width)
    gradient = horizontal_gradient(big, big, *line_colors)

    if size >= 48:
        glow_mask = mask.filter(ImageFilter.GaussianBlur(big * 0.045)).point(lambda v: round(v * 0.55))
        glow = gradient.copy()
        glow.putalpha(glow_mask)
        image = Image.alpha_composite(image, glow)

    line = gradient.copy()
    line.putalpha(mask)
    image = Image.alpha_composite(image, line)

    # Keep the glow inside the tile's rounded corners.
    tile_mask = Image.new("L", (big, big), 0)
    ImageDraw.Draw(tile_mask).rounded_rectangle((inset, inset, big - 1 - inset, big - 1 - inset), radius=corner, fill=255)
    image.putalpha(ImageChops.multiply(image.getchannel("A"), tile_mask))

    return image.resize((size, size), Image.LANCZOS)


def write_icon(path, line_colors):
    frames = [draw_icon(size, line_colors) for size in ICON_SIZES]
    largest = frames[-1]
    largest.save(path, format="ICO", sizes=[(s, s) for s in ICON_SIZES], append_images=frames[:-1])
    print(f"wrote {path.relative_to(ROOT)}")


def main():
    assets = ROOT / "src" / "NetPulse" / "Assets"
    write_icon(assets / "app.ico", PRODUCTION_LINE)
    write_icon(assets / "app-staging.ico", STAGING_LINE)

    logo = ROOT / "docs" / "logo.png"
    logo.parent.mkdir(exist_ok=True)
    draw_icon(512, PRODUCTION_LINE).save(logo)
    print(f"wrote {logo.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
