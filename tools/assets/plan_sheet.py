"""Draws the plan of a map for people: python plan_sheet.py <mods/base/maps/map.json> <words.json> <picture.jpg>

words.json: title, text, routes [{name, color, points, at}], links [points], places [{text, at}], sites {a: [x, z], b: ...},
starts {attack: [x0, z0, x1, z1], defend: ...}, times [..], legend. All places in meters as in the game.
For maps with sunken places: low [[x0, z0, x1, z1]], steps [[x0, z0, x1, z1, "x" or "z"]] and, drawn above the walls, open (covered ways), closed and high.
"""
import json
import math
import sys

from PIL import Image, ImageDraw, ImageFont

FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf"
ZOOM = 2
SCALE = 24 * ZOOM


def font(size, bold=True):
    return ImageFont.truetype(FONT % ("-Bold" if bold else ""), size * ZOOM)


def main():
    root, words = json.load(open(sys.argv[1], encoding="utf-8")), json.load(open(sys.argv[2], encoding="utf-8"))
    boxes = [([c - s / 2 for c, s in zip(b["center"], b["size"])], [c + s / 2 for c, s in zip(b["center"], b["size"])], b["material"]) for b in root["boxes"]]
    hx, hz = max(b[1][0] for b in boxes) - 1, max(b[1][2] for b in boxes) - 1
    left, top, right = 24 * ZOOM, 128 * ZOOM, 24 * ZOOM
    lines = words["text"]
    below = (34 * len(lines) + 92) * ZOOM
    width, height = round(2 * hx * SCALE) + left + right, round(2 * hz * SCALE)
    image = Image.new("RGB", (width, height + top + below), (24, 30, 34))
    draw = ImageDraw.Draw(image, "RGBA")

    def at(x, z):
        return left + (x + hx) * SCALE, top + (z + hz) * SCALE

    def centred(x, z, text, size, color, back=None, bold=True):
        f = font(size, bold)
        l, t, r, b = draw.multiline_textbbox((0, 0), text, font=f, align="center", spacing=4 * ZOOM)
        px, py = at(x, z)
        if back:
            draw.rounded_rectangle((px - (r - l) / 2 - 8 * ZOOM, py - (b - t) / 2 - 6 * ZOOM, px + (r - l) / 2 + 8 * ZOOM, py + (b - t) / 2 + 6 * ZOOM), 5 * ZOOM, fill=back)
        draw.multiline_text((px - (r - l) / 2 - l, py - (b - t) / 2 - t), text, font=f, fill=color, align="center", spacing=4 * ZOOM)

    draw.rectangle((*at(-hx, -hz), *at(hx, hz)), fill=(226, 224, 216))
    for x0, z0, x1, z1 in words.get("covered", ()):
        draw.rectangle((*at(x0, z0), *at(x1, z1)), fill=(204, 212, 218))
    for x0, z0, x1, z1 in words.get("low", ()):
        draw.rectangle((*at(x0, z0), *at(x1, z1)), fill=(214, 190, 150))
    shown = [b for b in boxes if b[1][1] > 0.05 and b[0][1] < 3 and b[1][1] - b[0][1] < 17 and b[2] != "border"]
    for low, high, kind in sorted(shown, key=lambda b: b[1][1]):
        floor = words.get("floors", ())
        spot = (*at(low[0], low[2]), *at(high[0], high[2]))
        if kind == "base:platform":
            draw.rectangle(spot, fill=(240, 206, 140), outline=(150, 116, 60), width=2 * ZOOM)
        elif kind == "base:concrete":
            draw.rectangle(spot, fill=(246, 226, 180), outline=(176, 146, 92), width=ZOOM)
        elif kind == "base:wall" or high[1] > 3.0 and low[1] < 1:
            if low[1] < 1.5:
                draw.rectangle(spot, fill=(52, 60, 66))
        elif low[1] < 2.5 or high[1] - low[1] < 1.2:
            draw.rectangle(spot, fill=(128, 110, 92) if high[1] - low[1] > 1.6 else (176, 156, 132), outline=(80, 66, 54), width=ZOOM)
        del floor
    for x0, z0, x1, z1 in words.get("open", ()):
        draw.rectangle((*at(x0, z0), *at(x1, z1)), fill=(204, 212, 218))
    for x0, z0, x1, z1 in words.get("closed", ()):
        draw.rectangle((*at(x0, z0), *at(x1, z1)), fill=(52, 60, 66))
    for x0, z0, x1, z1 in words.get("high", ()):
        draw.rectangle((*at(x0, z0), *at(x1, z1)), fill=(240, 206, 140), outline=(150, 116, 60), width=2 * ZOOM)
    for x0, z0, x1, z1, along in words.get("steps", ()):
        draw.rectangle((*at(x0, z0), *at(x1, z1)), fill=(246, 226, 180), outline=(176, 146, 92), width=ZOOM)
        for i in range(1, round(((x1 - x0) if along == "x" else (z1 - z0)) / 0.4)):
            draw.line((*at(x0 + i * 0.4, z0), *at(x0 + i * 0.4, z1)) if along == "x" else (*at(x0, z0 + i * 0.4), *at(x1, z0 + i * 0.4)), fill=(176, 146, 92), width=ZOOM)
    for letter, (x, z) in words["sites"].items():
        overlay = (*at(x - 4, z - 4), *at(x + 4, z + 4))
        draw.rectangle(overlay, fill=(246, 184, 0, 150), outline=(190, 130, 0), width=3 * ZOOM)
    for name, color in (("attack", (214, 60, 48)), ("defend", (44, 110, 210))):
        x0, z0, x1, z1 = words["starts"][name]
        draw.rounded_rectangle((*at(x0, z0), *at(x1, z1)), 8 * ZOOM, fill=(*color, 210))
        centred((x0 + x1) / 2, (z0 + z1) / 2, ("Start Angreifer" if name == "attack" else "Start Verteidiger").replace(" ", " " if x1 - x0 > 9 else "\n"), 24, (255, 255, 255))

    def path(points, color, wide, dashed=False, arrow=True):
        dense = [points[0]]
        for a, b in zip(points, points[1:]):
            n = max(1, round(math.dist(a, b) / 0.2))
            dense += [(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n) for i in range(1, n + 1)]
        for _ in range(12):
            dense = [dense[0]] + [((p[0] + 2 * q[0] + r[0]) / 4, (p[1] + 2 * q[1] + r[1]) / 4) for p, q, r in zip(dense, dense[1:], dense[2:])] + [dense[-1]]
        for i, (a, b) in enumerate(zip(dense, dense[1:])):
            if not dashed or i % 6 < 3:
                draw.line((*at(*a), *at(*b)), fill=color, width=wide * ZOOM)
                if not dashed:
                    x, y = at(*b)
                    draw.ellipse((x - wide * ZOOM / 2, y - wide * ZOOM / 2, x + wide * ZOOM / 2, y + wide * ZOOM / 2), fill=color)
        if arrow:
            for tip, tail in ((dense[-1], dense[-6]),) + (((dense[0], dense[5]),) if dashed else ()):
                turn = math.atan2(tip[1] - tail[1], tip[0] - tail[0])
                size = 0.9 if dashed else 1.5
                x, z = tip[0] + math.cos(turn) * size * 0.5, tip[1] + math.sin(turn) * size * 0.5
                draw.polygon([at(x, z), at(x - size * math.cos(turn - 0.5), z - size * math.sin(turn - 0.5)), at(x - size * math.cos(turn + 0.5), z - size * math.sin(turn + 0.5))], fill=color)

    for route in words["routes"]:
        path(route["points"], tuple(route["color"]), 9)
    for points in words.get("links", ()):
        path(points, (110, 50, 150), 5, True)
    for letter, (x, z) in words["sites"].items():
        centred(x, z, letter.upper(), 60, (30, 34, 38))
    for route in words["routes"]:
        centred(*route["at"], route["name"], 21, (255, 255, 255), tuple(route["color"]))
    for place in words["places"]:
        centred(*place["at"], place["text"], 17, (30, 34, 38), (255, 255, 255, 215))
    draw.text((left, 18 * ZOOM), words["title"], font=font(46), fill=(246, 184, 0))
    draw.text((left, 80 * ZOOM), words["times"], font=font(24, False), fill=(236, 238, 238))
    y = top + height + 18 * ZOOM
    for line in lines:
        draw.text((left, y), line, font=font(23, False), fill=(236, 238, 238))
        y += 34 * ZOOM
    y += 10 * ZOOM
    x = left
    for color, text in (((52, 60, 66), "Wand"), ((128, 110, 92), "hohe Deckung"), ((176, 156, 132), "niedrige Deckung"), ((240, 206, 140), "erhöht"), ((204, 212, 218), "überdacht"), ((110, 50, 150), "Querverbindung"), *([((214, 190, 150), "tiefer")] if words.get("low") else [])):
        draw.rectangle((x, y, x + 26 * ZOOM, y + 26 * ZOOM), fill=color, outline=(200, 200, 200))
        draw.text((x + 34 * ZOOM, y - ZOOM), text, font=font(20, False), fill=(236, 238, 238))
        x += 34 * ZOOM + draw.textlength(text, font=font(20, False)) + 26 * ZOOM
    meters = SCALE * 10
    draw.line((width - right - meters, y + 14 * ZOOM, width - right, y + 14 * ZOOM), fill=(255, 255, 255), width=4 * ZOOM)
    draw.text((width - right - meters / 2, y - 14 * ZOOM), "10 m", font=font(20), fill=(255, 255, 255), anchor="mm")
    image.resize((image.width // ZOOM, image.height // ZOOM), Image.LANCZOS).save(sys.argv[3], quality=92)


if __name__ == "__main__":
    main()
