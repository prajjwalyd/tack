"""Small drawing helpers the installer art shares."""
from PIL import Image, ImageDraw


def hex_rgb(text):
    return tuple(int(text[i:i + 2], 16) for i in (1, 3, 5))


def mix(a, b, t):
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def vertical(size, stops):
    """An RGBA strip w x h from (position 0..1, (r, g, b, a)) stops, top to bottom."""
    w, h = size
    col = Image.new("RGBA", (1, h))
    for y in range(h):
        t = (y + 0.5) / h
        for (p0, c0), (p1, c1) in zip(stops, stops[1:]):
            if p0 <= t <= p1:
                col.putpixel((0, y), mix(c0, c1, (t - p0) / max(p1 - p0, 1e-9)))
                break
    return col.resize((w, h))


def rounded(size, radius, colour):
    im = Image.new("RGBA", size)
    ImageDraw.Draw(im).rounded_rectangle((0, 0, size[0] - 1, size[1] - 1), radius, fill=colour)
    return im
