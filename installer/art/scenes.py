"""What a print shows, drawn into its photo box: snips of an app as quiet
shapes (a chart, a chat, code, a list), muted, with nothing readable on them,
or the first art's landscapes. Each takes the box's size in pixels and how
much the dark theme dims it."""
import math
from PIL import Image, ImageDraw
from paint import vertical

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


def code(size, dim):
    """An editor: a tab, line numbers, and lines of coloured tokens at their indents."""
    w, h = size
    c = _ink(dim)
    im = Image.new("RGBA", size, c((0x24, 0x2A, 0x35)))
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w, h * 0.13), fill=c((0x1B, 0x20, 0x29)))
    d.rectangle((0, 0, w * 0.3, h * 0.13), fill=c((0x24, 0x2A, 0x35)))
    _bar(d, w * 0.05, h * 0.05, w * 0.18, h * 0.035, c((0x8A, 0x93, 0xA3)))
    blue, purple, green, sand, grey = (0x8F, 0xA8, 0xD8), (0xBE, 0x9C, 0xD6), (0xA4, 0xC4, 0x8C), (0xD6, 0xB8, 0x8A), (0x6A, 0x73, 0x82)
    lines = [(0, [(grey, 0.5)]), (0, [(purple, 0.14), (blue, 0.22), (sand, 0.18)]), (1, [(blue, 0.2), (green, 0.32)]),
             (1, [(purple, 0.12), (sand, 0.26)]), (2, [(blue, 0.3)]), (0, [(purple, 0.1)])]
    row, bar = h * 0.13, h * 0.042
    for i, (indent, tokens) in enumerate(lines):
        y = h * 0.2 + row * i
        _bar(d, w * 0.04, y, w * 0.04, bar, c((0x45, 0x4D, 0x5B)))
        x = w * 0.13 + indent * w * 0.07
        for colour, length in tokens:
            _bar(d, x, y, w * length, bar, c(colour))
            x += w * length + w * 0.025
    return im


def checklist(size, dim):
    """A list: a heading, rows with a box each, the first two ticked off."""
    w, h = size
    c = _ink(dim)
    im = Image.new("RGBA", size, c((255, 255, 255)))
    d = ImageDraw.Draw(im)
    _bar(d, w * 0.08, h * 0.09, w * 0.4, h * 0.06, c(GREY))
    row = h * 0.15
    for i, length in enumerate([0.56, 0.42, 0.64, 0.36, 0.5]):
        y = h * 0.24 + row * i
        box = h * 0.07
        done = i < 2
        d.rounded_rectangle((w * 0.08, y, w * 0.08 + box, y + box), box * 0.25,
                            fill=c(BLUE) if done else None, outline=None if done else c(GREY), width=max(1, round(h / 90)))
        _bar(d, w * 0.08 + box * 1.8, y + box * 0.25, w * length, box * 0.5, c(LINE if done else GREY))
        d.line((w * 0.08, y + row * 0.78, w * 0.92, y + row * 0.78), fill=c((0xF1, 0xF2, 0xF4)), width=max(1, round(h / 160)))
    return im


def hills(size, dim):
    """Hills under a pale sky and a low sun."""
    w, h = size
    c = _ink(dim)
    im = vertical(size, [(0, c((0xBF, 0xD3, 0xDA))), (0.7, c((0xE6, 0xEC, 0xE8))), (1, c((0xE6, 0xEC, 0xE8)))])
    d = ImageDraw.Draw(im)
    d.ellipse((w * 0.64, h * 0.20, w * 0.80, h * 0.20 + w * 0.16), fill=c((0xF2, 0xDE, 0xB0)))
    for base, amp, freq, phase, rgb in [(0.58, 0.10, 1.3, 0.4, (0x9C, 0xB3, 0xA6)), (0.72, 0.09, 1.9, 2.1, (0x5E, 0x82, 0x6E)),
                                        (0.86, 0.05, 2.6, 4.0, (0x3E, 0x62, 0x50))]:
        pts = [(x, h * (base - amp * math.sin(freq * math.pi * x / w + phase))) for x in [*range(0, w, max(1, w // 60)), w]]
        d.polygon(pts + [(w, h), (0, h)], fill=c(rgb))
    return im


def sea(size, dim):
    """The sun going down into the sea."""
    w, h = size
    c = _ink(dim)
    horizon = 0.58
    im = vertical(size, [(0, c((0xE9, 0xC8, 0xA4))), (horizon, c((0xF4, 0xE4, 0xCC))), (horizon, c((0x6E, 0x92, 0xA2))), (1, c((0x4F, 0x72, 0x84)))])
    d = ImageDraw.Draw(im)
    r = w * 0.09
    d.pieslice((w * 0.5 - r, h * horizon - r, w * 0.5 + r, h * horizon + r), 180, 360, fill=c((0xF7, 0xEE, 0xDD)))
    return im


SCENES = {f.__name__: f for f in (chart, chat, code, checklist, hills, sea)}
