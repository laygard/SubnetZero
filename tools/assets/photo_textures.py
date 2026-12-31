"""Prepares photographed surfaces for the game: colors, pictures of heights and compression.

Usage: python photo_textures.py <folder with the pictures> <output folder> [name ...]
Needs the program ktx (https://github.com/KhronosGroup/KTX-Software). The pictures come from Poly Haven (CC0) as 2k JPG and are
called polyhaven-<source>-<diffuse|nor_gl|arm|displacement>.jpg.

The corners of the map models carry colors that are multiplied with these pictures. So every picture gets the average color of the
calculated one it replaces. Nobody sees more or less on a map because of it, only the structure is a real one.
"""
import os
import shutil
import subprocess
import sys
import tempfile

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OLD = os.path.join(HERE, "..", "..", "mods", "base", "assets", "textures")

# name: (source, picture with the old average color or that color itself, how much of the own color stays, how much of large stains stays, contrast, metal)
SURFACES = {
    "asphalt_photo": ("worn_asphalt", "asphalt", 0.25, 0.7, 1.0, 0),
    "floor_photo": ("hangar_concrete_floor", "floor", 0.3, 0.9, 1.2, 0),
    "brick_photo": ("red_brick", "brick", 0.9, 0.5, 1.0, 0),
    "concrete_photo": ("concrete_wall_009", "concrete", 0.8, 1.0, 1.7, 0),
    "plaster_photo": ("concrete_wall_007", "plaster", 0.8, 0.9, 1.4, 0),
    "stucco_photo": ("painted_plaster_wall", "stucco", 0.4, 0.6, 1.1, 0),
    "sand_photo": ("sandy_gravel", "sand", 0.8, 0.5, 1.2, 0),
    "metal_photo": ("blue_metal_plate", "metal_light", 0.0, 0.6, 0.45, 0),
    "cladding_photo": ("factory_wall", "cladding", 0.0, 0.7, 0.6, 0),
    "setts_photo": ("square_cobblestone", "setts", 0.7, 0.6, 1.0, 0),
    "roof_tiles_photo": ("clay_roof_tiles", "roof_tiles", 0.7, 0.5, 0.8, 0),
    "rock_photo": ("cliff_side", "rock", 0.35, 0.6, 0.9, 0),
    "rubble_photo": ("rustic_stone_wall", "rubble", 0.8, 0.6, 1.0, 0),
    "sandstone_photo": ("medieval_blocks_03", "sandstone", 0.7, 0.6, 0.9, 0),
    "paving_photo": ("stone_pathway", "paving", 0.7, 0.6, 0.9, 0),
    "slabs_photo": ("concrete_tiles", "slabs", 0.6, 0.6, 1.1, 0),
    "grass_photo": ("grass_ground", "grass", 0.7, 0.5, 1.0, 0),
    "pale_sand_photo": ("dense_sand", "pale_sand", 0.7, 0.6, 1.1, 0),
    "ballast_photo": ("gravel_stones", "ballast", 0.6, 0.5, 1.0, 0),
    # The bark of pine_tree_01, bright like stucco because the plants bring its color
    "bark_photo": ("bark", "stucco", 0.5, 0.5, 1.0, 0),
    # Awnings, flags and laundry. The game takes only its weave, the model brings the colors.
    "cloth_photo": ("rough_linen", "stucco", 0.0, 0.3, 1.1, 0),
    # Walls of clay in the desert: cracked plaster, and the bricks below it
    "clay_photo": ("clay_plaster", "stucco", 0.5, 0.7, 1.1, 0),
    "clay_bricks_photo": ("clay_block_wall", "stucco", 0.5, 0.7, 1.0, 0),
    # Dry ground with small stones, shows through the sand in places
    "dry_ground_photo": ("dry_ground_rocks", "sand", 0.6, 0.6, 1.0, 0),
    # The land behind the maps, from the air. The game takes the colors from the model.
    "hills_photo": ("rocky_terrain_02", "grass", 0.7, 0.4, 1.0, 0),
    "hills_rock_photo": ("aerial_rocks_02", "rock", 0.5, 0.5, 1.0, 0),
    # These show through in places
    "asphalt_old_photo": ("asphalt_01", "asphalt", 0.25, 0.9, 1.3, 0),
    "floor_old_photo": ("damaged_concrete_floor", "floor", 0.3, 0.9, 1.0, 0),
    "concrete_old_photo": ("concrete_wall_007", "concrete", 0.8, 0.9, 1.5, 0),
    "planks_photo": ("raw_plank_wall", "wood", 0.8, 0.8, 0.9, 0),
    # Winter: fresh snow, what is left of it on a cleared road, and slopes seen from the air. Nothing calculated came before them.
    "snow": ("snow_02", (228, 233, 240), 0.0, 0.5, 0.3, 0),
    "snow_road": ("asphalt_snow", (150, 152, 156), 0.35, 0.8, 0.8, 0),
    "snow_slopes": ("snow_field_aerial", (222, 227, 235), 0.6, 0.7, 0.45, 0),
}
# Snow lets light through, so its hollows are never as dark as the picture of the shadows says.
BRIGHT_HOLLOWS = ("snow", "snow_slopes")
# Light stones in the dark would glitter while walking: how much of what is brighter than the average stays, and how much of the relief
CALM = {"snow": (1.0, 0.6), "dry_ground_photo": (0.5, 0.65), "asphalt_photo": (0.35, 0.65), "asphalt_old_photo": (0.6, 0.8), "ballast_photo": (0.6, 1.0)}
# So smooth or so far away that half the size of the normals shows the same
SMOOTH = ("cladding_photo", "metal_photo", "floor_photo", "floor_old_photo", "plaster_photo", "concrete_photo", "concrete_old_photo", "roof_tiles_photo", "rock_photo")
RELIEF = ("brick_photo", "setts_photo", "roof_tiles_photo", "rubble_photo", "paving_photo", "ballast_photo", "slabs_photo", "rock_photo", "sandstone_photo")
# Their picture of the heights is empty. Slopes and shadows tell the heights as well.
WITHOUT_HEIGHTS = ("sandstone_photo",)
# Joints that are too narrow to be seen while standing. They become deeper than everything else, the surface keeps the upper half.
DEEP_JOINTS = ("sandstone_photo", "slabs_photo")


def to_linear(image):
    return np.where(image <= 0.04045, image / 12.92, ((image + 0.055) / 1.055) ** 2.4)


def to_srgb(image):
    image = np.clip(image, 0, 1)
    return np.where(image <= 0.0031308, image * 12.92, 1.055 * image ** (1 / 2.4) - 0.055)


def blur(image, radius):
    """Seamless Gaussian blur."""
    y = np.fft.fftfreq(image.shape[0])[:, None]
    x = np.fft.rfftfreq(image.shape[1])[None, :]
    return np.fft.irfft2(np.fft.rfft2(image) * np.exp(-2 * (np.pi * radius) ** 2 * (x * x + y * y)), image.shape)


def read(path):
    return np.asarray(Image.open(path).convert("RGB"), dtype=float) / 255


def recolor(photo, goal, own_color, stains, contrast, bright=1.0):
    photo = to_linear(photo)
    grey = photo @ (0.2126, 0.7152, 0.0722)
    # Large bright and dark areas make the repetition visible from afar. The shader adds others that do not repeat.
    wide = blur(grey, photo.shape[0] / 9)
    even = grey * (np.maximum(wide, 1e-4) / grey.mean()) ** (stains - 1)
    shape = (even / even.mean()) ** contrast
    shape = np.where(shape > 1, 1 + (shape - 1) * bright, shape)
    hue = photo / np.maximum(grey, 1e-4)[..., None]
    hue = 1 + (hue / hue.mean((0, 1)) - 1) * own_color
    result = shape[..., None] * hue
    return to_srgb(result / result.mean((0, 1)) * goal)


def flatter(normal, relief):
    if relief == 1:
        return normal
    n = normal * 2 - 1
    n[..., :2] *= relief
    n[..., 2] = np.sqrt(np.maximum(1 - (n[..., :2] ** 2).sum(-1), 0))
    return n / 2 + 0.5


def hide_curve(path):
    """Marks the picture as linear, its content stays. Godot would turn it into an uncompressed linear one while loading, and the
    shader, which expects sRGB, would make it dark. The smaller versions were already calculated correctly before."""
    with open(path, "r+b") as file:
        file.seek(48)
        start = int.from_bytes(file.read(4), "little")
        # Total size (4), head (8), color model and primaries (2), then the curve: 1 linear, 2 sRGB
        file.seek(start + 14)
        assert file.read(1)[0] in (1, 2), path
        file.seek(start + 14)
        file.write(b"\x01")


def encode(picture, path, color, folder):
    source = os.path.join(folder, "picture.png")
    Image.fromarray((np.clip(picture, 0, 1) * 255 + 0.5).astype(np.uint8)).save(source, compress_level=1)
    channels = "R8G8B8A8" if picture.shape[2] == 4 else "R8G8B8"
    kind = (channels + "_SRGB", "srgb") if color else (channels + "_UNORM", "linear")
    subprocess.run(["ktx", "create", "--format", kind[0], "--assign-tf", kind[1], "--generate-mipmap", "--encode", "uastc", "--uastc-quality", "2",
                    "--uastc-rdo", "--uastc-rdo-l", "3" if color else "2" if "asphalt" in path else "4", "--zstd", "19", source, path], check=True)
    if color:
        hide_curve(path)
    # Already in the format of the graphics cards, so that nothing has to be converted while a map loads. That takes a tenth of the time.
    finished = os.path.join(folder, "finished.ktx2")
    subprocess.run(["ktx", "transcode", "--target", "bc7", "--zstd", "19", path, finished], check=True)
    shutil.move(finished, path)


def stretch(height):
    low, high = np.percentile(height, (0.5, 99.5))
    return np.clip((height - low) / (high - low), 0, 1)


def joints_of(normal):
    """0 to 1: long straight lines with steep sides."""
    steps = np.fft.fftfreq(1024)
    right, down = np.meshgrid(steps, steps)
    steep = np.fft.fft2(np.hypot(normal[..., 0], normal[..., 1]))

    def soft(wide, high):
        return np.fft.ifft2(steep * np.exp(-2 * np.pi ** 2 * ((right * wide) ** 2 + (down * high) ** 2))).real

    lines = [soft(22, 2.5) - soft(22, 10), soft(2.5, 22) - soft(10, 22)]
    share = np.clip((np.maximum(*[line / line.std() for line in lines]) - 2.2) / 1.6, 0, 1)
    return share * share * (3 - 2 * share)


def heights_of(files, name):
    height = plain_heights_of(files, name)
    if name in DEEP_JOINTS:
        normal = np.asarray(Image.open(files["nor_gl"]).convert("RGB").resize((1024, 1024), Image.BOX), dtype=float) / 127.5 - 1
        height = (0.5 + 0.5 * height) * (1 - joints_of(normal))
    return height


def plain_heights_of(files, name):
    if name not in WITHOUT_HEIGHTS:
        return stretch(np.asarray(Image.open(files["displacement"]).convert("L").resize((1024, 1024), Image.BOX), dtype=float) / 255)

    def small(kind):
        return np.asarray(Image.open(files[kind]).convert("RGB").resize((1024, 1024), Image.BOX), dtype=float)

    # The slopes of a picture that repeats give its heights (Frankot and Chellappa). Wide swells are only the sum of small mistakes.
    steps = np.fft.fftfreq(1024) * 2 * np.pi
    right, down = np.meshgrid(steps, steps)
    length = np.hypot(right, down)
    normal = small("nor_gl") / 127.5 - 1
    up = np.maximum(normal[..., 2], 0.15)
    slope_right, slope_down = -normal[..., 0] / up, normal[..., 1] / up
    waves = -1j * right * np.fft.fft2(slope_right - slope_right.mean()) - 1j * down * np.fft.fft2(slope_down - slope_down.mean())
    waves = waves / np.maximum(length, 1e-9) ** 2 * (1 - np.exp(-(length * 1024 / (2 * np.pi * 14)) ** 2))
    fine = np.fft.ifft2(waves).real
    # What lies deep, such as joints, is dark in the picture of the shadows.
    shade = np.fft.ifft2(np.fft.fft2(small("arm")[..., 0]) * np.exp(-((length * 1.5) ** 2) / 2)).real
    return stretch(np.clip(fine / fine.std(), -3, 3) * 0.35 + np.clip((shade - shade.mean()) / shade.std(), -5, 1.5))


def main():
    source, target = sys.argv[1:3]
    os.makedirs(target, exist_ok=True)
    with tempfile.TemporaryDirectory() as folder:
        for name in sys.argv[3:] or SURFACES:
            photo, old, own_color, stains, contrast, metal = SURFACES[name]
            files = {kind: os.path.join(source, f"polyhaven-{photo}-{kind}.jpg") for kind in ("diffuse", "nor_gl", "arm", "displacement")}
            bright, relief = CALM.get(name, (1, 1))
            goal = to_linear(np.array(old) / 255) if isinstance(old, tuple) else to_linear(read(os.path.join(OLD, f"{old}_albedo.jpg"))).mean((0, 1))
            encode(recolor(read(files["diffuse"]), goal, own_color, stains, contrast, bright), os.path.join(target, f"{name}_albedo.ktx2"), True, folder)
            normal = flatter(read(files["nor_gl"]), relief)
            if name in SMOOTH:
                normal = normal.reshape(1024, 2, 1024, 2, 3).mean((1, 3))
            encode(normal, os.path.join(target, f"{name}_normal.ktx2"), False, folder)
            # Half the size is enough for what only changes the shine.
            orm = np.asarray(Image.open(files["arm"]).convert("RGB").resize((1024, 1024), Image.BOX), dtype=float) / 255
            orm[..., 2] = metal
            if name in BRIGHT_HOLLOWS:
                orm[..., 0] = np.clip(orm[..., 0] / orm[..., 0].mean() * 0.94, 0, 1)
            encode(orm, os.path.join(target, f"{name}_orm.ktx2"), False, folder)
            if name in RELIEF:
                Image.fromarray((heights_of(files, name) * 255 + 0.5).astype(np.uint8)).save(os.path.join(target, f"{name}_height.jpg"), quality=90)
            print(name, "roughness", orm[..., 1].mean().round(2), "bytes", sum(os.path.getsize(os.path.join(target, file)) for file in os.listdir(target) if file.startswith(name)), flush=True)


if __name__ == "__main__":
    main()
