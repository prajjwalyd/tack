# /// script
# requires-python = ">=3.11"
# dependencies = ["pillow>=11"]
# ///
"""Draws the installer's wizard images:

  wizard-light-<w>.png, wizard-dark-<w>.png  the panel on the Welcome and
      Finished pages: a piece of the board's felt with prints pinned to it,
      in the light and the dark theme (one of the layouts in layouts.py);
  small-<n>.png  the corner image on the other pages: Tack's icon.

    uv run installer/art/build.py [--layout shipped|A|B|C] [--out <folder>]

It writes into this folder unless --out names another, and draws the
shipped layout unless --layout picks another. The sizes are those Inno Setup
6.7 lays its images out at (WizardImageFile in its help) at 100, 125, 150,
200 and 250 % DPI; it picks the closest, and scales it a little for 175 and
225 %. The pins and the prints' shadows are the board's own baked pictures
(src/Tack.Board/Assets/Board) and the icon is docs/assets/logo.png, so they
change with them. The colours are the board's: the green felt, photo and
note paper, the aluminium frame. No text: Inno writes its own beside the panel.
"""
import argparse, math, os, sys
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from layouts import LAYOUTS
from paint import hex_rgb, mix, rounded, vertical
from scenes import SCENES

REPO = os.path.dirname(os.path.dirname(HERE))
BOARD = os.path.join(REPO, "src", "Tack.Board", "Assets", "Board")
LOGO = os.path.join(REPO, "docs", "assets", "logo.png")

# The panel, and the corner image's square, at 100, 125, 150, 200 and 250 % DPI.
PANELS = [(202, 386), (269, 515), (336, 643), (430, 824), (534, 1022)]
SMALLS = [58, 77, 97, 124, 159]
# Drawn this many times larger, then scaled down: smooth edges on the turned prints.
SUPER = 3

THEMES = {
    "light": dict(felt=(0x24, 0x50, 0x3F), paper=(0xFB, 0xFA, 0xF7), note=(0xFA, 0xF0, 0xD7), photo=1.0,
                  wash=0.13, vignette=((0x20, 0x46, 0x37), 0.30),
                  rail=["#ffffff", "#e4e7eb", "#d2d6db", "#bcc1c7", "#a6acb3", "#7b818a"]),
    "dark": dict(felt=(0x1C, 0x42, 0x34), paper=(0xEB, 0xE8, 0xE2), note=(0xE9, 0xDE, 0xC4), photo=0.9,
                 wash=0.07, vignette=((0, 0, 0), 0.36),
                 rail=["#e8ebee", "#b9bec4", "#a8aeb5", "#92989f", "#7c828a", "#50555c"]),
}

FRAME = 6            # the bottom rail, as tall as the board's
BORDER = 4           # photo paper's even border
PIN_Y = 7            # the pin's centre below the print's top edge
PIN_CELL, PIN_CX, PIN_CY = 28, 14, 12   # a baked pin picture and its head's centre
REST_MARGIN, REST_INSET = 24, 44        # the rest shadow's nine grid (ShadowArt.Rest)
RAIL_STOPS = [(0, 0), (0.5, 0), (0.5, 1), (1.5, 2), (0.55 * FRAME, 3), (FRAME - 1, 4), (FRAME - 0.5, 5)]


def baked(name, px):
    """The board's baked picture `name` from the smallest copy at least `px` wide, sized to `px`."""
    for scale in (100, 150, 200, 250):
        im = Image.open(os.path.join(BOARD, f"{name}-{scale}.png")).convert("RGBA")
        if im.width >= px or scale == 250:
            return im.resize((px, round(px * im.height / im.width)), Image.LANCZOS)


def nine_grid(src, inset_src, w, h, inset):
    """`src` stretched to w x h, its corners kept and drawn `inset` px square."""
    out = Image.new("RGBA", (w, h))
    xs_src = [0, inset_src, src.width - inset_src, src.width]
    ys_src = [0, inset_src, src.height - inset_src, src.height]
    xs, ys = [0, inset, w - inset, w], [0, inset, h - inset, h]
    for i in range(3):
        for j in range(3):
            piece = src.crop((xs_src[i], ys_src[j], xs_src[i + 1], ys_src[j + 1]))
            size = (xs[i + 1] - xs[i], ys[j + 1] - ys[j])
            if size[0] > 0 and size[1] > 0:
                out.paste(piece.resize(size, Image.LANCZOS), (xs[i], ys[j]))
    return out


def felt(size, theme, s, rail):
    """The felt: its colour, the light from above, the falloff to the sides and bottom, and the crease above a rail."""
    w, h = size
    out = Image.new("RGBA", size, theme["felt"] + (255,))
    sheen = mix(theme["felt"], (255, 255, 255), 0.25)
    out.alpha_composite(vertical(size, [(0, sheen + (round(255 * theme["wash"]),)), (0.5, sheen + (0,)), (1, sheen + (0,))]))
    shade, strength = theme["vignette"]
    mask = Image.new("L", (64, 128))
    for y in range(128):
        for x in range(64):
            r = math.hypot((x + 0.5) / 64 - 0.5, ((y + 0.5) / 128 - 0.32) * 0.8)
            mask.putpixel((x, y), round(255 * strength * 0.7 * min(1, max(0, (r - 0.22) / 0.45))))
    out.alpha_composite(Image.composite(Image.new("RGBA", size, shade + (255,)), Image.new("RGBA", size), mask.resize(size, Image.BICUBIC)))
    if rail:
        crease = round(5 * s)
        inner = mix(theme["felt"], (0, 0, 0), 0.12)
        band = vertical((w, crease), [(0, inner + (0,)), (1, inner + (round(255 * 0.30),))])
        out.alpha_composite(band, (0, h - round(FRAME * s) - crease))
    return out


def rail_strip(theme, w, s):
    """The frame's bottom rail, lit from above: a bright hairline, the bevel, the face, the shaded edge."""
    tones = [hex_rgb(t) for t in theme["rail"]]
    h = round(FRAME * s)
    col = Image.new("RGBA", (1, h))
    for y in range(h):
        p = (y + 0.5) / s
        tone = tones[-1]
        for (p0, i0), (p1, i1) in zip(RAIL_STOPS, RAIL_STOPS[1:]):
            if p0 <= p <= p1:
                tone = mix(tones[i0], tones[i1], (p - p0) / max(p1 - p0, 1e-9))
                break
        col.putpixel((0, y), tone + (255,))
    return col.resize((w, h))


def print_tile(p, theme, s):
    """A print and its rest shadow, upright, `s` px to the board's px."""
    w, h = round(p["w"] * s), round(p["h"] * s)
    m = round(REST_MARGIN * s)
    tile = nine_grid(baked(f"rest-{theme['name']}", 260), 110, w + 2 * m, h + 2 * m, round(REST_INSET * s))
    note = p["scene"] == "note"
    paper = theme["note"] if note else theme["paper"]
    sheet = rounded((w, h), (2 if note else 3) * s, paper + (255,))
    light = vertical((w, h), [(0, (255, 255, 255, 128)), (0.45, (255, 255, 255, 0)), (1, (60, 40, 20, 9))])
    sheet.alpha_composite(Image.composite(light, Image.new("RGBA", (w, h)), sheet.getchannel("A")))
    d = ImageDraw.Draw(sheet)
    if note:
        # An index card's rules, as a note's: a red one under the pin, blue ones to write on.
        line = max(1, round(s))
        rules = Image.new("RGBA", (w, h))
        rd = ImageDraw.Draw(rules)
        rd.rectangle((0, round(16 * s), w, round(16 * s) + line - 1), fill=(222, 72, 72, 158))
        for y in (31, 46, 61, 76):
            rd.rectangle((0, round(y * s), w, round(y * s) + line - 1), fill=(84, 140, 214, 61))
        sheet.alpha_composite(Image.composite(rules, Image.new("RGBA", (w, h)), sheet.getchannel("A")))
    else:
        b = round(BORDER * s)
        box = (w - 2 * b, h - 2 * b)
        pic = SCENES[p["scene"]](box, theme["photo"])
        sheet.alpha_composite(Image.composite(pic, Image.new("RGBA", box), rounded(box, s, (0, 0, 0, 255)).getchannel("A")), (b, b))
        d.rounded_rectangle((b, b, b + box[0] - 1, b + box[1] - 1), s, outline=(0, 0, 0, 36), width=max(1, round(s / 2)))
    tile.alpha_composite(sheet, (m, m))
    return tile


def panel(theme, size, layout):
    """The Welcome and Finished pages' panel at `size`."""
    w, h = size
    s, sy = w / 202, h / 386
    z = layout["zoom"]
    big = (w * SUPER, h * SUPER)
    out = felt(big, theme, s * SUPER, layout["rail"])
    pins = []
    for p in layout["prints"]:
        tile = print_tile(p, theme, z * s * SUPER).rotate(p["turn"], Image.BICUBIC, expand=True)
        cx, cy = p["cx"] * s * SUPER, p["cy"] * sy * SUPER
        out.alpha_composite(tile, (round(cx - tile.width / 2), round(cy - tile.height / 2)))
        # The pin: at the print's top middle, turned with it; the pin itself is drawn upright, lit from the top left.
        a = math.radians(p["turn"])
        dy = (PIN_Y - p["h"] / 2) * z * s
        pins.append((p["pin"], cx / SUPER + dy * math.sin(a), cy / SUPER + dy * math.cos(a)))
    if layout["rail"]:
        strip = rail_strip(theme, big[0], s * SUPER)
        out.alpha_composite(strip, (0, big[1] - strip.height))
    out = out.resize(size, Image.LANCZOS)
    cell = round(PIN_CELL * z * s)
    shadow = baked(f"pin-shadow-{theme['name']}", cell)
    shadow.putalpha(shadow.getchannel("A").point(lambda v: round(v * 0.9)))
    for colour, x, y in pins:
        at = (round(x - PIN_CX * cell / PIN_CELL), round(y - PIN_CY * cell / PIN_CELL))
        out.alpha_composite(shadow, at)
        out.alpha_composite(baked(f"pin-{colour}-{theme['name']}", cell), at)
    return out.convert("RGB")


def build(layout_name, out_dir):
    layout = LAYOUTS[layout_name]
    os.makedirs(out_dir, exist_ok=True)
    for name, theme in THEMES.items():
        theme["name"] = name
        for size in PANELS:
            panel(theme, size, layout).save(os.path.join(out_dir, f"wizard-{name}-{size[0]}.png"), optimize=True)
    logo = Image.open(LOGO).convert("RGBA")
    for n in SMALLS:
        logo.resize((n, n), Image.LANCZOS).save(os.path.join(out_dir, f"small-{n}.png"), optimize=True)
    print(f"Layout {layout_name}: {2 * len(PANELS)} panels and {len(SMALLS)} corner images written to {out_dir}")


if __name__ == "__main__":
    args = argparse.ArgumentParser(description="Draws the installer's wizard images.")
    args.add_argument("--layout", choices=list(LAYOUTS), default="shipped")
    args.add_argument("--out", default=HERE)
    a = args.parse_args()
    build(a.layout, a.out)
