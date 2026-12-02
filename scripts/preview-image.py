#!/usr/bin/env python3
"""Builds mod/PreviewImage.png (512 x 512): the source picture with the mod's title across the
middle, clear of the badge Steam draws over the lower right corner. The untitled picture is scripts/assets/preview-source.png.

Usage: scripts/preview-image.py   (needs Pillow: python3 -m pip install pillow)
Font: Baskerville Bold (ships with macOS); set TCC_TITLE_FONT to another .ttf/.ttc to change it.
"""

import os
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

REPO = Path(__file__).resolve().parent.parent
SOURCE = REPO / "scripts" / "assets" / "preview-source.png"
TARGETS = [REPO / "mod" / "PreviewImage.png", REPO / "bootstrap" / "mod" / "PreviewImage.png"]
FONT = os.environ.get("TCC_TITLE_FONT", "/System/Library/Fonts/Supplemental/Baskerville.ttc")
FONT_INDEX = 1  # Baskerville Bold inside the .ttc
LINES = ["Trackpad", "Camera Control"]
CREAM = (250, 240, 214, 255)
SIZE = 512
POINT = 60
LINE_GAP = 6
# Steam draws the game's badge over the lower right corner of every Workshop thumbnail, about
# 27% of the picture each way. The title sits above that corner so no letter is covered.
BADGE_SHARE = 0.27
BOTTOM_MARGIN = int(SIZE * BADGE_SHARE) + 14


def title_font() -> ImageFont.FreeTypeFont:
    try:
        return ImageFont.truetype(FONT, POINT, index=FONT_INDEX)
    except OSError:
        return ImageFont.truetype(FONT, POINT)


def main() -> int:
    picture = Image.open(SOURCE).convert("RGBA")
    if picture.size != (SIZE, SIZE):
        print(f"{SOURCE} must be {SIZE} x {SIZE}", file=sys.stderr)
        return 1

    # Darken the lower half so the title reads over the picture.
    shade = Image.new("RGBA", picture.size, (0, 0, 0, 0))
    pixels = shade.load()
    start = SIZE * 0.26
    for y in range(SIZE):
        strength = max(0.0, min(1.0, (y - start) / (SIZE * 0.30)))
        alpha = int(150 * strength)
        for x in range(SIZE):
            pixels[x, y] = (8, 6, 4, alpha)
    picture = Image.alpha_composite(picture, shade)

    font = title_font()
    draw = ImageDraw.Draw(picture)
    heights = [draw.textbbox((0, 0), line, font=font) for line in LINES]
    line_height = max(box[3] - box[1] for box in heights) + LINE_GAP
    top = SIZE - BOTTOM_MARGIN - line_height * len(LINES)

    # A soft shadow under the letters, then the letters.
    shadow = Image.new("RGBA", picture.size, (0, 0, 0, 0))
    shadow_draw = ImageDraw.Draw(shadow)
    for i, line in enumerate(LINES):
        shadow_draw.text(
            (SIZE / 2, top + i * line_height + 3), line, font=font, fill=(0, 0, 0, 200), anchor="ma"
        )
    picture = Image.alpha_composite(picture, shadow.filter(ImageFilter.GaussianBlur(4)))
    draw = ImageDraw.Draw(picture)
    for i, line in enumerate(LINES):
        draw.text((SIZE / 2, top + i * line_height), line, font=font, fill=CREAM, anchor="ma")

    for target in TARGETS:
        picture.convert("RGB").save(target, optimize=True)
        print(f"wrote {target.relative_to(REPO)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
