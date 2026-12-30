"""How strongly a photographed sky has to light a map, so that it is as bright as with the calculated sky: "skyLight" of the map.

Usage: python sky_light.py <sky.hdr> <map ...>
Without it, somebody in the shade would stand out more or less than before. Compares the light that falls on flat ground from
CloudySky.cs with that from PhotoSky.cs, both with the colors, clouds and sun of the map. The numbers here have to follow those files.
"""
import json
import os
import sys

import cv2
import numpy as np

from photo_textures import to_linear

ROWS, COLUMNS = 512, 1024
MAPS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mods", "base", "maps")
GREY = np.array((0.2126, 0.7152, 0.0722))
# As in MapLight.cs
USUAL = {"zenithColor": "#2b5499", "horizonColor": "#b5c4d4", "hazeColor": "#adb5bf", "sunColor": "#ffedd1", "clouds": 0.5, "sunHeight": 43}
PICTURE_SUN = 48
NOISE = np.random.default_rng(0).random((512, 512))


def color(text):
    return to_linear(np.array([int(text[i:i + 2], 16) / 255 for i in (1, 3, 5)]))


def smooth(low, high, x):
    t = np.clip((x - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def noise(p):
    cell = np.floor(p).astype(int)
    f = p - cell
    f = f ** 3 * (f * (f * 6 - 15) + 10)
    at = lambda x, y: NOISE[(cell[..., 0] + x) % 512, (cell[..., 1] + y) % 512]  # noqa: E731
    low, high = (at(0, y) + (at(1, y) - at(0, y)) * f[..., 0] for y in (0, 1))
    return low + (high - low) * f[..., 1]


def layers(p):
    total, strength = 0, 0.5
    for _ in range(6):
        total = total + strength * noise(p)
        p = np.stack((p[..., 0] * 1.624 - p[..., 1] * 1.218 + 17.1, p[..., 0] * 1.218 + p[..., 1] * 1.624 + 9.2), -1)
        strength *= 0.5
    return total


def ways():
    height = np.pi / 2 - np.pi * (np.arange(ROWS) + 0.5) / ROWS
    turn = 2 * np.pi * (np.arange(COLUMNS) + 0.5) / COLUMNS
    height, turn = np.meshgrid(height, turn, indexing="ij")
    return np.stack((np.cos(height) * np.sin(turn), np.sin(height), -np.cos(height) * np.cos(turn)), -1), height


def calculated(light, d):
    zenith, horizon = color(light["zenithColor"]), color(light["horizonColor"])
    sun_height = np.radians(light["sunHeight"])
    to_sun = np.array((0, np.sin(sun_height), np.cos(sun_height)))
    sun = color(light["sunColor"])
    near = np.maximum(d @ to_sun, 0)
    result = horizon + (zenith - horizon) * (np.maximum(d[..., 1], 0) ** 0.5)[..., None]
    result = result + sun * (near ** 10 * 0.16 + near ** 180 * 0.35)[..., None]
    place = d[..., [0, 2]] / (np.maximum(d[..., 1], 0.01) + 0.16)[..., None] * 1.15 + (3.7, 1.3)
    thickness, cover = layers(place), light["clouds"]
    clouds = smooth(0.7 - cover * 0.54, 0.99 - cover * 0.54, thickness) * smooth(0.01, 0.2, d[..., 1])
    bright = np.clip(0.62 + (thickness - layers(place + to_sun[[0, 2]] * 0.16)) * 2.2, 0.35, 1)[..., None]
    cloud = np.array((0.5, 0.54, 0.6)) * (1 - bright) + np.array((1, 0.98, 0.94)) * bright + sun * (near ** 24)[..., None] * 0.25
    return result + (cloud - result) * (clouds * 0.9)[..., None]


def photographed(light, picture, d, height):
    up, sun, top = np.maximum(height / np.pi, 0), light["sunHeight"] / 180, 0.5
    curve = (PICTURE_SUN / 180 / sun - 1) / (sun - top)
    rows = (0.5 - up * (1 - curve * top + curve * up)) * picture.shape[0]
    result = picture[np.clip(rows[:, 0].astype(int), 0, picture.shape[0] - 1)]
    haze = color(light["hazeColor"]) * 0.8
    return result + (haze - result) * ((1 - smooth(0, 0.09, d[..., 1])) * 0.55)[..., None]


def main():
    # See photo_sky.py for the gain and the limit
    picture = np.minimum(cv2.resize(cv2.imread(sys.argv[1], cv2.IMREAD_UNCHANGED)[..., ::-1].astype(float), (COLUMNS, ROWS), interpolation=cv2.INTER_AREA) * 1.5, 24)
    d, height = ways()
    share = np.maximum(d[..., 1], 0) * np.cos(height)
    for name in sys.argv[2:]:
        with open(os.path.join(MAPS, f"{name}.json"), encoding="utf-8") as file:
            light = USUAL | json.load(file).get("light", {})
        old, new = ((sky @ GREY * share).sum() / share.sum() for sky in (calculated(light, d), photographed(light, picture, d, height)))
        print(name, "skyLight", round(old / new, 2), "calculated", round(old, 2), "photographed", round(new, 2))


main()
