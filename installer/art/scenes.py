"""What a print shows, drawn into its photo box: snips of an app as quiet
shapes (a chart, a chat), muted, with nothing readable on them. Each takes
the box's size in pixels and how much the dark theme dims it."""
from PIL import Image, ImageDraw

GREY = (0xC9, 0xCE, 0xD6)
LINE = (0xDD, 0xE1, 0xE6)
BLUE = (0x86, 0xA2, 0xCC)
DEEP = (0x55, 0x78, 0xB2)


def _ink(dim):
    return lambda rgb: tuple(round(v * dim) for v in rgb) + (255,)


def _bar(d, x, y, w, h, fill):
    """A rounded bar, a stand-in for a line of words."""
    d.rounded_rectangle((x, y, x + max(w, h), y + h), h / 2, fill=fill)


def chart(size, dim):
    """A column chart: a title, faint gridlines, columns rising to a last one picked out."""
    w, h = size
    c = _ink(dim)
    im = Image.new("RGBA", size, c((255, 255, 255)))
    d = ImageDraw.Draw(im)
    _bar(d, w * 0.07, h * 0.09, w * 0.34, h * 0.06, c(GREY))
    _bar(d, w * 0.07, h * 0.19, w * 0.2, h * 0.04, c(LINE))
    top, base = h * 0.32, h * 0.88
    for i in range(4):
        y = top + (base - top) * i / 3
        d.line((w * 0.07, y, w * 0.93, y), fill=c((0xEE, 0xF0, 0xF3)), width=max(1, round(h / 160)))
    heights = [0.34, 0.42, 0.38, 0.5, 0.47, 0.58, 0.55, 0.66, 0.72, 0.96]
    step = w * 0.86 / len(heights)
    for i, t in enumerate(heights):
        x = w * 0.07 + step * (i + 0.2)
        d.rounded_rectangle((x, base - (base - top) * t, x + step * 0.6, base), step * 0.12,
                            fill=c(DEEP if i == len(heights) - 1 else BLUE))
    return im


def chat(size, dim):
    """A chat: a header with an avatar, grey bubbles from them, blue ones back."""
    w, h = size
    c = _ink(dim)
    im = Image.new("RGBA", size, c((0xF6, 0xF6, 0xF8)))
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w, h * 0.16), fill=c((255, 255, 255)))
    r = h * 0.05
    d.ellipse((w * 0.08, h * 0.08 - r, w * 0.08 + 2 * r, h * 0.08 + r), fill=c((0xD9, 0x9A, 0x82)))
    _bar(d, w * 0.08 + 2.6 * r, h * 0.065, w * 0.3, h * 0.035, c(GREY))
    bubble = h * 0.11
    y = h * 0.24
    for mine, length in [(False, 0.62), (True, 0.5), (False, 0.42), (True, 0.66)]:
        bw = w * length
        x = w * 0.92 - bw if mine else w * 0.08
        d.rounded_rectangle((x, y, x + bw, y + bubble), bubble * 0.45, fill=c(BLUE if mine else (0xE3, 0xE6, 0xEB)))
        y += bubble + h * 0.065
    return im


SCENES = {f.__name__: f for f in (chart, chat)}
