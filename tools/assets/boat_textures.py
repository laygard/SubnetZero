"""Surfaces of the map "U-Boot" made from photographed ones: paint, bare metal, tread plate, linoleum and veneer.

Usage: python boat_textures.py <folder with ambientcg-<name>_<map>.jpg> <mods/base/assets/textures>
The pictures come from ambientCG (CC0): DiamondPlate001, Metal009, Metal012, PaintedMetal004, Rubber004 and Wood066.
The parts of a map bring the colors, so every picture is turned gray or gets the average color it needs.
"""
import os
import sys

import numpy as np
from PIL import Image

SIZE = 1024
source, target = "", ""


def photo(name, turn=False):
    image = Image.open(os.path.join(source, f"ambientcg-{name}.jpg")).convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    data = np.asarray(image, dtype=float) / 255
    return np.rot90(data).copy() if turn else data


def gray(image):
    return image @ np.array((0.3, 0.59, 0.11))


def even(image, radius=150):
    """Takes away large stains, which would show that the picture repeats. Seamless."""
    y, x = np.fft.fftfreq(SIZE)[:, None], np.fft.rfftfreq(SIZE)[None, :]
    keep = np.exp(-2 * (np.pi * radius) ** 2 * (x * x + y * y))
    broad = np.fft.irfft2(np.fft.rfft2(image) * keep, (SIZE, SIZE))
    return image - broad + image.mean()


def detail(image, strength):
    """Differences from the average, as a factor around 1."""
    image = even(image)
    return 1 + strength * (image / image.mean() - 1)


def save(name, albedo, normal, roughness, metallic, hollow=None):
    orm = np.dstack([np.ones((SIZE, SIZE)) if hollow is None else hollow, roughness, np.full((SIZE, SIZE), metallic)])
    for suffix, image in (("albedo", albedo), ("normal", normal), ("orm", orm)):
        data = (np.clip(image, 0, 1) * 255 + 0.5).astype(np.uint8)
        Image.fromarray(data).save(os.path.join(target, f"{name}_{suffix}.jpg"), quality=91, subsampling=0)
    print(name, "color", np.round(albedo.mean((0, 1)) * 255), "roughness", round(float(roughness.mean()), 2), "+-", round(float(roughness.std()), 3))


def bumps(image, strength, flip=False):
    """Normals, flatter or steeper than photographed. flip: they were made for DirectX."""
    x, y = (image[..., 0] * 2 - 1) * strength, (image[..., 1] * 2 - 1) * strength * (-1 if flip else 1)
    x, y = x - x.mean(), y - y.mean()
    z = np.sqrt(np.clip(1 - x * x - y * y, 0.05, 1))
    return np.dstack([x, y, z]) * 0.5 + 0.5


def flat():
    return np.dstack([np.full((SIZE, SIZE), 0.5)] * 2 + [np.ones((SIZE, SIZE))])


def enamel():
    """Paint that is wiped every day: smears in its gloss, fine scratches, no dents and no dark spots."""
    clean, smear, scratch = gray(photo("Metal012_Color")), gray(photo("Metal012_Roughness")), even(gray(photo("PaintedMetal004_Roughness")), 60)
    scratch = np.clip((scratch - np.median(scratch)) / 0.25, 0, 1)
    tone = np.array((216, 216, 212)) / 255
    albedo = tone * (detail(clean, 0.6) * (1 - 0.04 * scratch))[..., None]
    smear = even(smear) / smear.mean() - 1
    save("enamel", albedo, flat(), np.clip(0.36 + 0.09 * smear + 0.12 * scratch, 0.2, 0.75), 0.0)


def bright():
    """Brushed bare metal: steel, bronze and brass."""
    albedo = np.array((226, 226, 224)) / 255 * detail(gray(photo("Metal009_Color")), 0.55)[..., None]
    rough = even(gray(photo("Metal009_Roughness")))
    save("bright", albedo, flat(), np.clip(0.31 + 0.55 * (rough - rough.mean()), 0.15, 0.6), 0.75)


def deck_plate():
    """Steel floor with raised grains, bare where shoes rub it."""
    rough = gray(photo("DiamondPlate001_Roughness"))
    color = even(gray(photo("DiamondPlate001_BaseColor")))
    old = np.asarray(Image.open(os.path.join(target, "tread_albedo.jpg")).convert("RGB"), dtype=float).mean((0, 1)) / 255
    normal = bumps(photo("DiamondPlate001_Normal"), 1.0, True)
    steep = 1 - normal[..., 2]
    save("deck_plate", old * (1 + 1.3 * (color / color.mean() - 1))[..., None], normal, np.clip(0.3 + 0.42 * rough, 0.25, 0.85), 0.35, 1 - np.clip(steep * 1.5, 0, 0.5))


def lino():
    """Marbled linoleum, polished by many feet."""
    marble, smear = gray(photo("Rubber004_Color")), gray(photo("Metal012_Roughness"))
    smear = even(smear) / smear.mean() - 1
    save("lino", np.array((192, 190, 184)) / 255 * detail(marble, 0.42)[..., None], bumps(photo("Rubber004_NormalGL"), 0.25), np.clip(0.44 + 0.12 * smear, 0.28, 0.75), 0.0)


def veneer():
    """Varnished wood, its grain runs upright."""
    wood = photo("Wood066_Color", True)
    even_wood = np.dstack([even(wood[..., i]) for i in range(3)])
    tone = np.array((197, 152, 108)) / 255
    grain = gray(even_wood) / gray(even_wood).mean() - 1
    # The light parts are more yellow than the dark ones
    albedo = tone * (1 + np.array((0.5, 0.62, 0.72)) * grain[..., None])
    rough = gray(photo("Wood066_Roughness", True))
    save("veneer", albedo, flat(), np.clip(0.36 + 0.4 * (rough - rough.mean()), 0.22, 0.65), 0.0)


if __name__ == "__main__":
    source, target = sys.argv[1:3]
    for make in (enamel, bright, deck_plate, lino, veneer):
        make()
