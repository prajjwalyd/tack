# /// script
# requires-python = ">=3.12"
# dependencies = ["pillow"]
# ///
"""Writes the Store package's logos in installer/msix/Assets from the icon in
docs/assets/logo.png (which scripts/icon/build.py writes).

    uv run installer/msix/logos.py

The package carries no resources.pri: Settings' Windows App SDK reads a
resources.pri beside it in place of its own Tack.Settings.pri, and its pages
would not load. Without one Windows takes each logo by the plain name the
manifest gives, so there is one file of each, drawn at 200 % (Windows scales
it down where it is shown smaller).
"""
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
SOURCE = os.path.join(REPO, "docs", "assets", "logo.png")
OUT = os.path.join(HERE, "Assets")

# Name, width, height, and how much of the height the icon fills: the small
# logos are the icon itself, the tiles leave room around it.
LOGOS = (
    ("Square44x44Logo", 88, 88, 1.0),
    ("StoreLogo", 100, 100, 1.0),
    ("Square150x150Logo", 300, 300, 0.66),
    ("Wide310x150Logo", 620, 300, 0.66),
)


def logo(icon, width, height, fill):
    side = round(height * fill)
    canvas = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    canvas.alpha_composite(icon.resize((side, side), Image.LANCZOS), ((width - side) // 2, (height - side) // 2))
    return canvas


def main():
    icon = Image.open(SOURCE).convert("RGBA")
    os.makedirs(OUT, exist_ok=True)
    for name, width, height, fill in LOGOS:
        logo(icon, width, height, fill).save(os.path.join(OUT, f"{name}.png"), "PNG", optimize=True)
    print(f"{len(LOGOS)} logos written to {OUT}")


if __name__ == "__main__":
    main()
