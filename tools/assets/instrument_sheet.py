"""Picture sheet with the faces of dials and the contents of screens for the map "U-Boot"."""
import math

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

CELL, ACROSS = 512, 4
DIALS = [("BAR", 0, 2, 7, None), ("m", 0, 50, 9, (250, 400)), ("°C", 0, 20, 7, (90, 120)), ("V", 0, 40, 7, None), ("U/min", 0, 25, 7, (110, 150)), ("%", 0, 10, 11, (0, 20)), ("kn", 0, 5, 8, None)]
SCREENS = ("waterfall", "graph", "pipes", "list", "round")
PLACES = {name: i for i, name in enumerate([*(f"dial{k}" for k in range(len(DIALS))), "compass", *SCREENS])}
GREEN, AMBER, INK, PAPER = (96, 236, 150), (255, 176, 60), (26, 26, 28), (232, 229, 214)


def window(name):
    """Corners of a picture on the sheet: u0, v0, u1, v1."""
    i = PLACES[name]
    x, y = i % ACROSS, i // ACROSS
    gap = 0.004
    return (x + gap) / ACROSS, (y + gap) / ACROSS, (x + 1 - gap) / ACROSS, (y + 1 - gap) / ACROSS


def font(size, bold=True):
    return ImageFont.truetype("DejaVuSans-Bold.ttf" if bold else "DejaVuSansMono.ttf", size)


def dial(unit, first, step, count, red):
    image = Image.new("RGB", (CELL * 2, CELL * 2), PAPER)
    draw, c, r = ImageDraw.Draw(image), CELL, CELL

    def at(share, out):
        a = math.radians(-120 + 240 * share)
        return c + r * out * math.sin(a), c - r * out * math.cos(a)

    if red:
        shares = [(v - first) / (step * (count - 1)) for v in red]
        draw.arc([c - r * 0.93, c - r * 0.93, c + r * 0.93, c + r * 0.93], -210 + 240 * shares[0], -210 + 240 * shares[1], (186, 44, 32), 44)
    for k in range((count - 1) * 5 + 1):
        share, long = k / ((count - 1) * 5), k % 5 == 0
        draw.line([at(share, 0.93), at(share, 0.76 if long else 0.84)], INK, 17 if long else 7)
    for k in range(count):
        draw.text(at(k / (count - 1), 0.59), str(first + step * k), INK, font(112 if step * count < 100 else 96 if count < 9 else 80), "mm")
    draw.text((c, c + r * 0.44), unit, INK, font(100), "mm")
    draw.text((c, c + r * 0.66), "KL. 1,5", (90, 90, 90), font(44), "mm")
    return image.resize((CELL, CELL), Image.LANCZOS)


def compass():
    image = Image.new("RGB", (CELL * 2, CELL * 2), (22, 23, 25))
    draw, c, r = ImageDraw.Draw(image), CELL, CELL
    for k in range(72):
        a = math.radians(k * 5)
        d = np.array((math.sin(a), -math.cos(a)))
        draw.line([*(c + d * r * 0.94), *(c + d * r * (0.8 if k % 6 == 0 else 0.87))], (228, 226, 214), 14 if k % 6 == 0 else 6)
        if k % 6 == 0:
            draw.text(tuple(c + d * r * 0.65), {0: "N", 18: "O", 36: "S", 54: "W"}.get(k, str(k * 5)), (228, 226, 214) if k % 18 else AMBER, font(84 if k % 18 else 130), "mm")
    return image.resize((CELL, CELL), Image.LANCZOS)


def glow(image):
    """Light that runs a little into the glass, and the lines of the tube."""
    soft = np.asarray(image.filter(ImageFilter.GaussianBlur(7)), dtype=float)
    data = np.asarray(image, dtype=float) + 0.55 * soft
    data *= (0.9 + 0.1 * np.cos(np.arange(CELL) * math.tau / 4))[:, None, None]
    y, x = np.mgrid[-1:1:CELL * 1j, -1:1:CELL * 1j]
    data *= (1 - 0.28 * np.clip(x * x + y * y, 0, 1.6) ** 1.5)[..., None]
    return Image.fromarray(np.clip(data + (3, 9, 7), 0, 255).astype(np.uint8))


def frame(title, tint):
    image = Image.new("RGB", (CELL, CELL), (4, 14, 11))
    draw = ImageDraw.Draw(image)
    draw.text((20, 14), title, tint, font(27, False))
    draw.line([(16, 52), (CELL - 16, 52)], tuple(v // 2 for v in tint), 2)
    return image, draw


def waterfall():
    """Sonar: noise from all directions, older further down. Ships leave slanted traces."""
    rng = np.random.default_rng(5)
    image, draw = frame("SONAR  PASSIV   000-360", GREEN)
    tall, wide = 400, 480
    data = rng.random((tall, wide)) ** 5 * 0.55
    x, y = np.arange(wide), np.arange(tall)[:, None]
    for start, slope, bend, width, power in ((90, 0.12, 14, 2.2, 0.9), (210, -0.05, 6, 1.6, 0.6), (318, 0.22, -20, 3.2, 1.1), (415, -0.16, 9, 1.4, 0.5)):
        track = start + slope * y + bend * np.sin(y / 90)
        data += power * np.exp(-((x - track) / width) ** 2) * (0.55 + 0.45 * rng.random((tall, 1)))
    data = np.clip(data, 0, 1)[..., None]
    image.paste(Image.fromarray((data * np.array(GREEN) + (1 - data) * (3, 16, 12)).astype(np.uint8)), (16, 62))
    for k in range(5):
        draw.text((16 + k * 111, CELL - 40), f"{k * 90:03d}", GREEN, font(20, False))
    return glow(image)


def graph():
    """Course of the depth over the last minutes."""
    image, draw = frame("TIEFE  142 m   TRIMM +0,5", AMBER)
    for k in range(7):
        draw.line([(60, 80 + k * 62), (496, 80 + k * 62)], (70, 48, 16), 2)
        draw.text((14, 70 + k * 62), str(k * 50), AMBER, font(18, False))
    t = np.linspace(0, 1, 120)
    y = 120 + 130 * (3 * t ** 2 - 2 * t ** 3) + 5 * np.sin(t * 21)
    draw.line([(60 + 436 * a, b) for a, b in zip(t, y)], AMBER, 5)
    draw.line([(60 + 436 * a, 360 + 34 * math.sin(a * 6 + 1) + 12 * math.sin(a * 23)) for a in t], (200, 96, 40), 4)
    return glow(image)


def pipes():
    """Plan of the tanks and valves."""
    image, draw = frame("BALLAST / LENZEN", GREEN)
    for k in range(4):
        x = 34 + k * 116
        level = (0.35, 0.7, 0.68, 0.3)[k]
        draw.rounded_rectangle([x, 100, x + 92, 250], 16, None, GREEN, 4)
        draw.rectangle([x + 8, 244 - 136 * level, x + 84, 242], (36, 120, 78))
        draw.text((x + 46, 82), f"T{k + 1}", GREEN, font(24, False), "mm")
        draw.line([(x + 46, 250), (x + 46, 380)], GREEN, 4)
        tint = GREEN if k % 3 else (255, 90, 60)
        draw.polygon([(x + 26, 290), (x + 26, 326), (x + 66, 290), (x + 66, 326)], None, tint, 4)
    draw.line([(60, 380), (450, 380)], GREEN, 5)
    draw.ellipse([226, 350, 286, 410], (4, 14, 11), GREEN, 5)
    draw.polygon([(244, 364), (244, 396), (276, 380)], GREEN)
    draw.text((20, 446), "PUMPE 1 EIN   48 m3/h", GREEN, font(26, False))
    return glow(image)


def text():
    image, draw = frame("ANLAGE  1+2     12:47", GREEN)
    rows = [("REAKTOR", "  64 %"), ("PRIMAER", "154 bar"), ("DAMPF", " 38 bar"), ("TURBINE 1", "2150 /min"), ("TURBINE 2", "2148 /min"), ("WELLE", "  92 /min"), ("GENERATOR", " 380 V"), ("KUEHLUNG", "WARNUNG"), ("LUFT", "20,6 % O2")]
    for i, (name, value) in enumerate(rows):
        tint = (255, 96, 60) if value == "WARNUNG" else GREEN
        draw.text((24, 74 + i * 46), name, tint, font(30, False))
        draw.text((CELL - 24, 74 + i * 46), value, tint, font(30, False), "ra")
    return glow(image)


def scope():
    """Active sonar with the beam that runs around and three echoes."""
    y, x = np.mgrid[-1:1:CELL * 1j, -1:1:CELL * 1j]
    out, angle = np.hypot(x, y), np.arctan2(x, -y)
    behind = (0.9 - angle) % math.tau
    data = 0.55 * np.exp(-behind * 1.6) + 0.05
    for r in (0.25, 0.5, 0.75, 0.95):
        data += 0.5 * np.exp(-((out - r) / 0.005) ** 2)
    data += 0.4 * (np.exp(-(x / 0.004) ** 2) + np.exp(-(y / 0.004) ** 2))
    for a, r, power in ((0.5, 0.62, 1.2), (-0.7, 0.4, 0.8), (2.6, 0.8, 0.6)):
        data += power * np.exp(-((angle - a) / 0.07) ** 2 - ((out - r) / 0.022) ** 2)
    data = np.where(out < 1, np.clip(data, 0, 1), 0)[..., None]
    return glow(Image.fromarray((data * np.array(AMBER) + (1 - data) * (16, 10, 3)).astype(np.uint8)))


def sheet():
    image = Image.new("RGB", (CELL * ACROSS, CELL * ACROSS), (10, 12, 12))
    pictures = [*(dial(*entry) for entry in DIALS), compass(), waterfall(), graph(), pipes(), text(), scope()]
    for i, picture in enumerate(pictures):
        image.paste(picture, (i % ACROSS * CELL, i // ACROSS * CELL))
    return image


if __name__ == "__main__":
    import sys
    sheet().save(sys.argv[1])
