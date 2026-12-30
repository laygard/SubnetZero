"""Signs for German number plates, on one sheet: letters and digits in two widths, the blue field, the frame and the stickers.

Usage: python number_plates.py <folder with GL-Nummernschild-Mtl.ttf and -Eng.ttf> <mods/base>
Fonts: https://github.com/Gutenberg-Labo/GL-Nummernschild. Needs the program ktx, as photo_textures.py.
Writes assets/vehicles/plates_albedo.ktx2, plates_normal.ktx2 and plates.json with the place of every sign. The game puts the plates
together from them while a map loads (NumberPlates.cs), so neither the vehicles nor the maps have to be built again.
Sizes follow annex 4 of the German FZV: signs 75 mm high, blue field 45 x 88 mm, stickers of 35 and 45 mm.
"""
import json
import math
import os
import sys
import tempfile

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

from photo_textures import encode

SIZE = 2048
SCALE = 2.8  # points per millimetre
FINE = 4  # everything is drawn this many times larger first
WHITE, BLACK, BLUE, YELLOW = (226, 228, 224), (17, 17, 18), (0, 45, 135), (250, 200, 10)
HEIGHT, PAD, GAP = 75, 4, 5  # of a sign, white around it, and free space between the pictures (points)
# The color of the year in which the next inspection is due
YEARS = {26: (38, 98, 172), 27: (240, 196, 24), 28: (134, 84, 48)}


class Sheet:
    def __init__(self):
        self.color = Image.new("RGB", (SIZE, SIZE), WHITE)
        self.relief = np.zeros((SIZE, SIZE), np.float32)
        self.cells, self.x, self.y, self.row = {}, GAP, GAP, 0

    def add(self, name, wide, high, draw, relief=None):
        """draw(brush, k) paints in millimetres times k. The color at the edge goes on around it, or the small steps would mix in others."""
        w, h = round(wide * SCALE), round(high * SCALE)
        k = SCALE * FINE
        picture = Image.new("RGB", (w * FINE, h * FINE), WHITE)
        draw(ImageDraw.Draw(picture), k, picture)
        picture = picture.resize((w, h), Image.LANCZOS)
        if self.x + w + GAP > SIZE:
            self.x, self.y, self.row = GAP, self.y + self.row + 2 * GAP, 0
        assert self.y + h + GAP <= SIZE, "the sheet is full"
        around = np.pad(np.asarray(picture), ((GAP, GAP), (GAP, GAP), (0, 0)), mode="edge")
        self.color.paste(Image.fromarray(around), (self.x - GAP, self.y - GAP))
        if relief is not None:
            mask = Image.new("L", (w * FINE, h * FINE), 0)
            relief(ImageDraw.Draw(mask), k, mask)
            self.relief[self.y:self.y + h, self.x:self.x + w] = np.asarray(mask.resize((w, h), Image.LANCZOS)) / 255
        self.cells[name] = [self.x, self.y, w, h]
        self.x, self.row = self.x + w + 2 * GAP, max(self.row, h)


def signs(sheet, short, path):
    font = ImageFont.truetype(path, 1000)
    low, top = font.getbbox("H")[3], font.getbbox("H")[1]
    font = ImageFont.truetype(path, round(1000 * HEIGHT * SCALE * FINE / (low - top)))
    top = font.getbbox("H")[1]
    for sign in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789":
        left, _, right, _ = font.getbbox(sign)
        k = SCALE * FINE

        def draw(color):
            return lambda brush, k, _: brush.text((PAD * k - left, PAD * k - top), sign, color, font)
        sheet.add(f"{short}_{sign}", (right - left) / k + 2 * PAD, HEIGHT + 2 * PAD, draw(BLACK), draw(255))


def star(brush, x, y, radius, color):
    brush.polygon([(x + math.sin(math.pi * i / 5) * radius * (1 if i % 2 == 0 else 0.382), y - math.cos(math.pi * i / 5) * radius * (1 if i % 2 == 0 else 0.382)) for i in range(10)], color)


def euro(font):
    def draw(brush, k, picture):
        brush.rectangle((0, 0, *picture.size), BLUE)
        for i in range(12):
            a = 2 * math.pi * i / 12
            star(brush, (22.5 + 12.6 * math.sin(a)) * k, (23 - 12.6 * math.cos(a)) * k, 2.6 * k, YELLOW)
        large = ImageFont.truetype(font, 1000)
        box = large.getbbox("D")
        large = ImageFont.truetype(font, round(1000 * 20 * k / (box[3] - box[1])))
        box = large.getbbox("D")
        brush.text((22.5 * k - (box[0] + box[2]) / 2, 57 * k - box[1]), "D", (240, 240, 238), large)
    return draw


def ring(text, font, radius, k, size, color, picture, start=0.0, step=None):
    """Text along a circle, readable from its middle."""
    letters = ImageFont.truetype(font, round(size * k * 1.35))
    step = step or 2 * math.pi / len(text)
    middle = picture.size[0] / 2
    for i, sign in enumerate(text):
        a = start + i * step
        w = round(size * k * 2.4)
        one = Image.new("L", (w, w), 0)
        ImageDraw.Draw(one).text((w / 2, w / 2), sign, 255, letters, anchor="mm")
        one = one.rotate(-math.degrees(a), Image.BICUBIC)
        picture.paste(color, (round(middle + math.sin(a) * radius * k - w / 2), round(middle - math.cos(a) * radius * k - w / 2)), one)


def inspection(year, month, font):
    """35 mm. The month in which it is due stands on top, the year in the middle."""
    def draw(brush, k, picture):
        m = 17.5 * k
        brush.ellipse((0, 0, 2 * m, 2 * m), YEARS[year])
        for r in (17.0, 11.2):
            brush.ellipse((m - r * k, m - r * k, m + r * k, m + r * k), outline=BLACK, width=round(0.35 * k))
        for i in range(12):
            number = (month - i - 1) % 12 + 1
            letters = ImageFont.truetype(font, round(4.6 * k))
            w = round(9 * k)
            one = Image.new("L", (w, w), 0)
            ImageDraw.Draw(one).text((w / 2, w / 2), str(number), 255, letters, anchor="mm")
            a = 2 * math.pi * i / 12
            one = one.rotate(-math.degrees(a), Image.BICUBIC)
            picture.paste(BLACK, (round(m + math.sin(a) * 14.1 * k - w / 2), round(m - math.cos(a) * 14.1 * k - w / 2)), one)
        # The black bars next to the twelve, so that the month can be read from afar
        a = 2 * math.pi * ((month - 12) % 12) / 12
        brush.arc((m - 16.9 * k, m - 16.9 * k, m + 16.9 * k, m + 16.9 * k), math.degrees(a) - 90 - 40, math.degrees(a) - 90 - 14, BLACK, round(1.6 * k))
        brush.arc((m - 16.9 * k, m - 16.9 * k, m + 16.9 * k, m + 16.9 * k), math.degrees(a) - 90 + 14, math.degrees(a) - 90 + 40, BLACK, round(1.6 * k))
        brush.text((m, m), str(year), BLACK, ImageFont.truetype(font, round(11.5 * k)), anchor="mm")
    return draw


def seal(font):
    """45 mm, of the registration office. An own drawing without any real coat of arms."""
    def draw(brush, k, picture):
        m = 22.5 * k
        brush.ellipse((0, 0, 2 * m, 2 * m), (196, 199, 200))
        for r in (22.0, 15.4):
            brush.ellipse((m - r * k, m - r * k, m + r * k, m + r * k), outline=(70, 74, 78), width=round(0.4 * k))
        ring("ZULASSUNG", font, 18.7, k, 3.6, (40, 44, 48), picture, -0.36 * 4, 0.36)
        shield = [(-8.5, -10), (8.5, -10), (8.5, 1), (6.6, 6), (0, 11), (-6.6, 6), (-8.5, 1)]
        brush.polygon([(m + x * k, m + y * k) for x, y in shield], (188, 28, 34))
        brush.polygon([(m + x * k, m + y * k) for x, y in ((-8.5, -1.5), (8.5, -6.5), (8.5, -1.5), (-8.5, 3.5))], (238, 238, 234))
        # The code that is scratched free after registering it online
        brush.rectangle((m - 9 * k, m + 13 * k, m + 9 * k, m + 17.5 * k), (226, 228, 228))
        for i in range(8):
            brush.rectangle((m + (-7.6 + i * 2) * k, m + 14.2 * k, m + (-6.6 + i * 2) * k, m + 16.3 * k), (90, 92, 94))
    return draw


def frame(brush, k, color):
    """21 x 21 mm: corners of 7 mm with one piece of the edge between them."""
    brush.rounded_rectangle((1.5 * k, 1.5 * k, 19.5 * k, 19.5 * k), 5.5 * k, None, color, round(3.5 * k))


def main():
    fonts, target = sys.argv[1:3]
    middle, narrow = (os.path.join(fonts, f"GL-Nummernschild-{name}.ttf") for name in ("Mtl", "Eng"))
    sheet = Sheet()
    signs(sheet, "m", middle)
    signs(sheet, "e", narrow)
    sheet.add("euro", 45, 88, euro(middle))
    sheet.add("frame", 21, 21, lambda brush, k, _: frame(brush, k, BLACK), lambda brush, k, _: frame(brush, k, 255))
    sheet.add("white", 12, 12, lambda *_: None)
    sheet.add("seal", 45, 45, seal(narrow))
    for year in YEARS:
        for month in (2, 5, 8, 11):
            sheet.add(f"due_{year}_{month}", 35, 35, inspection(year, month, narrow))
    print("used up to line", sheet.y + sheet.row)

    # Pressed 1 mm out of the sheet metal, with soft edges
    deep = ndimage.gaussian_filter(sheet.relief, 1.6) * 1.0 * SCALE
    dy, dx = np.gradient(deep)
    normal = np.dstack((-dx, dy, np.ones_like(dx)))
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    normal = normal.reshape(SIZE // 2, 2, SIZE // 2, 2, 3).mean((1, 3))
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    out = os.path.join(target, "assets", "vehicles")
    with tempfile.TemporaryDirectory() as folder:
        encode(np.asarray(sheet.color) / 255, os.path.join(out, "plates_albedo.ktx2"), True, folder)
        encode(normal / 2 + 0.5, os.path.join(out, "plates_normal.ktx2"), False, folder)
    if len(sys.argv) > 3:
        sheet.color.save(sys.argv[3])
    with open(os.path.join(out, "plates.json"), "w", newline="\n") as file:
        rows = ",\n".join(f"    {json.dumps(name)}: {json.dumps(cell)}" for name, cell in sheet.cells.items())
        file.write(f'{{\n  "size": {SIZE},\n  "pointsPerMillimeter": {SCALE},\n  "cells": {{\n{rows}\n  }}\n}}\n')


if __name__ == "__main__":
    main()
