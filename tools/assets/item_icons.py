"""Silhouettes of the equipment for the menus, drawn by hand: python item_icons.py <mods/base>"""
import os
import sys

from PIL import Image, ImageDraw

BIG = 8


def save(name, draw_it, folder, size=(144, 144)):
    alpha = Image.new("L", (size[0] * BIG, size[1] * BIG), 0)
    canvas = ImageDraw.Draw(alpha)
    draw_it(lambda points, value=255: canvas.polygon([(x * BIG, y * BIG) for x, y in points], fill=value),
            lambda box, value=255: canvas.rounded_rectangle([v * BIG for v in box], 5 * BIG, fill=value),
            lambda box, start, end, value=255: canvas.pieslice([v * BIG for v in box], start, end, fill=value))
    alpha = alpha.resize(size, Image.LANCZOS)
    alpha = alpha.crop(alpha.getbbox())
    Image.merge("LA", (Image.new("L", alpha.size, 255), alpha)).convert("RGBA").save(os.path.join(folder, f"{name}.png"), optimize=True)


def vest(shape, box, arc, x=0.0, scale=1.0, y=0.0):
    def at(points):
        return [(x + px * scale, y + py * scale) for px, py in points]
    shape(at([(38, 12), (54, 12), (60, 34), (84, 34), (90, 12), (106, 12), (110, 44), (124, 58), (120, 130), (24, 130), (20, 58), (34, 44)]))
    # Straps and pouches
    for left in (34, 60, 86):
        box((x + left * scale, y + 88 * scale, x + (left + 23) * scale, y + 122 * scale), 0)
        box((x + (left + 2.5) * scale, y + 90.5 * scale, x + (left + 20.5) * scale, y + 119.5 * scale))
    shape(at([(26, 66), (118, 66), (118, 71), (26, 71)]), 0)


def helmet(shape, box, arc):
    arc((150, 34, 246, 134), 180, 360)
    box((150, 78, 246, 96))
    shape([(224, 88), (246, 88), (246, 116), (232, 116)])
    shape([(150, 90), (170, 90), (162, 112), (150, 104)])
    box((158, 74, 246, 78), 0)


def vest_helmet(shape, box, arc):
    vest(shape, box, arc)
    helmet(shape, box, arc)


def pliers(shape, box, arc):
    shape([(66, 74), (78, 74), (58, 140), (42, 134)])
    shape([(66, 74), (78, 74), (102, 134), (86, 140)])
    arc((56, 56, 88, 88), 0, 360)
    shape([(58, 66), (70, 70), (70, 14), (56, 34)])
    shape([(86, 66), (74, 70), (74, 14), (88, 34)])
    arc((67, 67, 77, 77), 0, 360, 0)


def main():
    folder = os.path.join(sys.argv[1], "assets", "items")
    os.makedirs(folder, exist_ok=True)
    save("vest", vest, folder)
    save("vest_helmet", vest_helmet, folder, (256, 144))
    save("defuse_kit", pliers, folder)


if __name__ == "__main__":
    main()
