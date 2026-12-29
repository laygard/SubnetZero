"""Calculates the surfaces that belong to the map "Wadi": its sandstone ground, its layered rock and its pale sand.

Usage: python wadi_textures.py <mods/base>
Writes the pictures and the material files. Everything is generated, nothing is taken from elsewhere.
"""
import json
import os
import sys

import numpy as np
from PIL import Image

import textures
from textures import color, courses, grid, mix, noise, save, smoothstep, stones


def sandstone(folder):
    """Four meters of worn sandstone flags in crooked rows. Sand fills the joints and lies in the hollows, a few stones are missing or broken."""
    random = np.random.default_rng(601)
    cell, gap, u, v, count = courses(random, 13, (8, 13), noise(602, 1.6, 2, 14) * 0.007 + noise(603, 1.2, 10, 90) * 0.0016, 0.5, (0.06, 0.3), 0.3)
    tone, warm, lift, luck = (random.random(count)[cell] for _ in range(4))
    lean = random.uniform(-1, 1, (2, count))
    fine, soft, hollow, grain = noise(604, 0.4, 60), noise(605, 1.7, 2), noise(606, 1.2, 8, 100), noise(607, 0.0, 160, 480)
    pits = smoothstep(0.45, 0.8, noise(608, 0.4, 40, 220))
    broken = luck < 0.12
    cracks = (1 - smoothstep(0.004, 0.014, np.abs(noise(609, 1.4, 4, 160)))) * broken
    ragged = gap + 0.0018 * noise(610, 1.0, 14, 150)
    stone = smoothstep(0.0006, 0.004, ragged) * (luck < 0.965)
    head = smoothstep(0.0, 0.016, ragged)
    base = mix(color((214, 198, 172)), color((178, 160, 134)), tone[..., None])
    base = mix(base, color((188, 154, 126)), (0.5 * warm ** 3)[..., None])
    base = base * (1 + 0.05 * fine + 0.06 * soft + 0.07 * hollow + 0.05 * grain - 0.18 * pits - 0.42 * cracks)[..., None]
    height = 0.28 + stone * (0.14 + 0.2 * head + 0.12 * (lift - 0.5) + 0.12 * (lean[0][cell] * u + lean[1][cell] * v) + 0.09 * hollow + 0.02 * fine - 0.1 * pits - 0.2 * cracks)
    level = 0.42 + 0.15 * noise(611, 1.7, 1, 30) + 0.02 * fine
    covered = smoothstep(-0.03, 0.05, level - height)
    loose = color((208, 190, 160)) * (1 + 0.07 * fine + 0.05 * grain)[..., None]
    base = mix(base, loose, (0.85 * covered)[..., None]) * (1 - 0.14 * (1 - stone) * (1 - covered))[..., None]
    height = np.maximum(height, level * covered + height * (1 - covered))
    save(folder, "sandstone", base, height, 0.95 - 0.16 * (1 - covered) * head, depth=0.036, meters=4.0)


def rock(folder):
    """Three meters of sandstone in seven uneven layers, with chipped faces, a few cracks and grit. Nearly white, the parts of the map bring the color."""
    random = np.random.default_rng(621)
    _, y = grid()
    count = 7
    level = y * count + 0.55 * noise(622, 1.7, 1, 7, (1, 1.6)) + 0.1 * noise(623, 1.1, 8, 90)
    number, place = np.floor(level).astype(int) % count, level % 1
    out, tone = random.uniform(0, 1, count)[number], random.random(count)[number]
    # Layers are worn round at their upper edge and undercut at the lower one, but not everywhere.
    open_ = smoothstep(-0.25, 0.3, noise(630, 1.4, 2, 12))
    edge = np.minimum(smoothstep(0.0, 0.16, place), smoothstep(0.0, 0.07, 1 - place))
    seam = 1 - (1 - edge) * (0.25 + 0.75 * open_)

    def chipped(many, seed, wide):
        cell, _, u, v = stones(np.random.default_rng(seed).random((many, 2)), noise(seed + 1, 1.2, 4, 90) * 0.012, wide)
        slope, lift = np.random.default_rng(seed + 2).uniform(-1, 1, (2, many)), np.random.default_rng(seed + 3).random(many)
        return (slope[0][cell] * u + slope[1][cell] * v) * many ** 0.5, lift[cell]

    (large, lift), (small, _) = chipped(46, 640, 1.5), chipped(300, 650, 1.3)
    fine, grit, hollow = noise(625, 0.7, 24), noise(626, 0.1, 120, 460), noise(627, 1.3, 5, 70)
    cracks = (1 - smoothstep(0.003, 0.011, np.abs(noise(628, 1.5, 2, 90)))) * smoothstep(0.1, 0.4, noise(631, 1.6, 2, 8))
    pits = smoothstep(0.55, 0.85, noise(629, 0.5, 30, 160))
    height = 0.3 + 0.16 * out * seam + 0.16 * seam + 0.17 * large + 0.1 * lift + 0.09 * small + 0.08 * hollow + 0.025 * fine + 0.01 * grit - 0.1 * cracks - 0.05 * pits
    base = mix(color((230, 222, 208)), color((204, 192, 174)), tone[..., None])
    base = base * (1 + 0.08 * hollow + 0.06 * fine + 0.05 * grit + 0.05 * np.clip(large, -1, 1) - 0.35 * cracks - 0.15 * pits - 0.26 * (1 - seam))[..., None]
    save(folder, "rock", base, np.clip(height, 0, 1), 0.94, depth=0.075, meters=3.0)


def pale_sand(folder):
    """The sand of the other maps, bleached by the sun. It has the same relief, so only its color is stored again."""
    color_ = np.asarray(Image.open(os.path.join(folder, "sand_albedo.jpg")).convert("RGB"), dtype=float) / 255
    grey = color_.mean(2, keepdims=True)
    pale = np.array((1.0, 0.905, 0.745))[None, None] * (0.78 + (grey - grey.mean()) * 1.15)
    pale = pale + (color_ - grey) * 0.12
    Image.fromarray((np.clip(pale, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, "pale_sand_albedo.jpg"), quality=90, subsampling=0)
    print("pale sand, average in linear light:", np.round((np.clip(pale, 0, 1) ** 2.2).mean((0, 1)), 4))


def main():
    folder = sys.argv[1]
    textures.RELIEF += ("sandstone",)
    pictures = os.path.join(folder, "assets", "textures")
    sandstone(pictures)
    rock(pictures)
    pale_sand(pictures)
    with open(os.path.join(folder, "materials", "sand.json"), encoding="utf-8") as file:
        data = {**json.load(file), "id": "base:pale_sand", "albedo": "assets/textures/pale_sand_albedo.jpg"}
    with open(os.path.join(folder, "materials", "pale_sand.json"), "w", encoding="utf-8", newline="\n") as file:
        file.write(json.dumps(data, indent=2) + "\n")
    for name, more in (("sandstone", {"height": "assets/textures/sandstone_height.jpg", "depth": 0.02, "meters": 4}), ("rock", {"meters": 3})):
        data = {"id": f"base:{name}", **{kind: f"assets/textures/{name}_{kind}.jpg" for kind in ("albedo", "normal", "orm")}, **more}
        with open(os.path.join(folder, "materials", f"{name}.json"), "w", encoding="utf-8", newline="\n") as file:
            file.write(json.dumps(data, indent=2) + "\n")


if __name__ == "__main__":
    main()
