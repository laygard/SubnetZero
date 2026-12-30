"""Bare dead hands for the figures of figure_zombie.py, on the figures and in front of their own eyes.

Usage: python3.13 zombie_hands.py <folder for drafts> [--install]
Needs bpy, and the program ktx for --install. Shape and joints are those of the gloves (gloves.py), without the cloth and with broken nails.
Run it after figure_fit.py and figure_pictures.py: it replaces the gloves in every zombie*.glb in mods/base/assets/characters.
"""
import glob
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import figure_pictures
import gloves  # noqa: E402  isort: skip
import bpy  # noqa: E402
import numpy as np  # noqa: E402
from gloves import bell, noise, smooth, unit  # noqa: E402

SIZE = 1024
SKIN, HOLLOW, BLOOD, NAIL = (np.array(tone) / 255 for tone in ((138, 142, 120), (72, 60, 68), (64, 12, 9), (96, 86, 58)))


class Skin:
    """Takes the place of the pattern of a glove: only nails and creases, no seams."""

    def __init__(self, frame, points, normals, share):
        finger = share.argmax(1) + 1
        on = smooth(share.max(1), 0.42, 0.7)
        along, angle, away, _ = frame.around(points, finger)
        length = np.array([[0] * 4] + [list(frame.length[i]) for i in range(1, 6)])[finger]
        turned = np.abs(angle)
        tip = length[:, 3] - along
        ragged = 0.0012 * noise(points, 0.003, 5)
        self.nail = smooth(-turned, -58, -44) * smooth(-tip, -0.0135, -0.0125) * on
        self.bed = self.nail * smooth(tip + ragged, 0.0005, 0.0018)
        self.on, self.behind = on, (points - frame.wrist) @ frame.arm
        joints = sum(bell(along - length[:, k], 0.0045) for k in (1, 2)) * on
        tendons = np.zeros(len(points))
        for i in (2, 3, 4, 5):
            start, end = frame.wrist, frame.joint[i, 1]
            way = unit(end - start)
            rest = points - start
            t = rest @ way
            tendons = np.maximum(tendons, bell(np.linalg.norm(rest - np.outer(t, way), axis=1) - 0.012, 0.007) * smooth(t, 0.015, 0.04))
        back = smooth(normals @ frame.back, 0.2, 0.7)
        # Starved: tendons and knuckles stand out, long nails
        self.shape = -0.0006 + 0.0011 * tendons * back * (1 - on) + 0.0007 * joints * smooth(-turned, -80, -30) + 0.0016 * self.nail * smooth(-tip, -0.008, 0)
        self.height = 0.0003 * self.nail - 0.0005 * bell(tip - 0.0128, 0.0006) * smooth(-turned, -60, -46) * on
        folds = bell(((along[:, None] - length[:, 1:3]) / 0.0017 + 0.5) % 1 - 0.5, 0.2) * (np.abs(along[:, None] - length[:, 1:3]) < 0.0052)
        self.height -= 0.00025 * folds.sum(1) * on * smooth(-turned, -75, -50) + 0.0004 * bell(noise(points, 0.011, 2), 0.05) * (1 - self.nail)
        self.height += 0.00007 * noise(points, 0.0022, 3) * (1 - self.nail)
        self.veins = bell(noise(points, 0.017, 4) + 0.3 * noise(points, 0.007, 6), 0.06) * back * (1 - on)
        self.blotch = smooth(noise(points, 0.018, 7) + 0.4 * noise(points, 0.006, 8), 0, 0.8)
        reach = np.clip(on * along / np.maximum(length[:, 3], 1e-6), 0, 1)
        self.blood = np.clip(smooth(noise(points, 0.02, 9) + 0.5 * noise(points, 0.006, 10) + 0.95 * reach, 0.25, 0.75) * (0.55 + 0.45 * reach), 0, 1) * smooth(-self.behind, -0.2, 0.03)
        self.light = 1 + 0.12 * noise(points, 0.0035, 11)


def paint(frame, flat, triangles, points, normals, share, size=SIZE):
    from scipy import ndimage
    maps, covered = gloves.spread(flat, triangles, np.c_[points, normals, share], size)
    near = ndimage.distance_transform_edt(~covered, return_distances=False, return_indices=True)
    maps = maps[near[0], near[1]].reshape(-1, 11).astype(float)
    place = maps[:, :3]
    skin = Skin(frame, place, unit(maps[:, 3:6]), maps[:, 6:])

    def mixed(color, tone, amount):
        return color * (1 - amount[:, None]) + amount[:, None] * tone

    color = mixed(np.tile(SKIN, (len(place), 1)), HOLLOW, 0.5 * skin.blotch) * skin.light[:, None]
    color = mixed(color, np.array((46, 42, 64)) / 255, 0.5 * skin.veins)
    color = mixed(color, HOLLOW * 0.7, 0.45 * skin.on * smooth(-skin.height, 0.00005, 0.0003))
    color = mixed(color, NAIL * skin.light[:, None], skin.nail)
    color = mixed(color, np.array((18, 12, 10)) / 255, skin.nail * (1 - skin.bed) * 0.85)
    color = mixed(color, BLOOD, skin.blood * (0.88 - 0.35 * skin.nail))
    height = ndimage.gaussian_filter(skin.height.reshape(size, size), 0.6)
    place = place.reshape(size, size, 3)
    steps = [np.linalg.norm(ndimage.convolve1d(place, [0.5, 0, -0.5], axis=axis), axis=2) for axis in (1, 0)]
    usual = np.median(steps[0][covered])
    slope = [-ndimage.convolve1d(height, [0.5, 0, -0.5], axis=axis) / np.clip(step, usual * 0.6, usual * 1.7) for axis, step in zip((1, 0), steps)]
    bumps = unit(np.stack([*slope, np.ones((size, size))], axis=2))
    rough = np.clip(0.68 - 0.26 * skin.nail - 0.22 * skin.blood * skin.on, 0.3, 1).reshape(size, size)
    shade = 1 - 0.5 * smooth(ndimage.gaussian_filter(height, 7) - height, 0.00003, 0.00035)
    return {"albedo": np.clip(color.reshape(size, size, 3), 0, 1)[::-1], "normal": (bumps * 0.5 + 0.5)[::-1], "orm": np.stack([shade, rough, np.zeros_like(rough)], axis=2)[::-1]}


def main():
    from PIL import Image
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    gloves.Pattern = Skin
    bpy.ops.wm.read_factory_settings(use_empty=True)
    human = gloves.Human()
    frame = gloves.Frame(human)
    shapes = {}
    for near in (True, False):
        for bare in (True, False):
            item, fine, names = gloves.build(human, frame, gloves.NEAR if near else gloves.FAR, bare)
            shapes[near, bare] = tuple(gloves.surface(item, names, mirrored) for mirrored in (False, True))
    loops, vertex, flat = gloves.corners_of(fine)
    share = gloves.share_of(gloves.weights_of(fine, names), names)
    pictures = paint(frame, flat, loops, gloves.read(fine, "co")[vertex], gloves.read(fine, "normal")[vertex], share[vertex])
    for name, picture in pictures.items():
        Image.fromarray((picture * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, f"zombie_hands_{name}.png"))
    if "--install" not in sys.argv:
        return
    import tempfile
    from photo_textures import encode
    target = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mods", "base", "assets", "characters")
    for path in sorted(glob.glob(os.path.join(target, "zombie*.glb"))):
        print(os.path.basename(path), gloves.put_in(path, shapes, frame), "hands")
        scene, blob = figure_pictures.read(path)
        for image in scene["images"]:
            image["name"] = image["name"].replace("/gloves_", "/zombie_hands_")
        for material in scene["materials"]:
            if material["name"] == "glove":
                material["name"] = "hand"
        figure_pictures.write(path, scene, blob)
    with tempfile.TemporaryDirectory() as drafts:
        for name, picture in pictures.items():
            encode(picture, os.path.join(target, f"zombie_hands_{name}.ktx2"), name == "albedo", drafts)


if __name__ == "__main__":
    main()
