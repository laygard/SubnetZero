"""The infected: the civilians of figure_civilian.py without a mask, with dead skin, wounds and torn dirty clothes.

Usage: python -I figure_zombie.py <figure.blend> man|hiker <number> <top|-> <trousers|->
Run it in a folder with the models from grab3d.com as sol/man.glb and sol/hiker.glb, see ASSETS.md.
Afterwards figure_fit.py with --bare-arms for the man, head_back.py, figure_pictures.py and zombie_hands.py.
zombie: man 1 - -        zombie_2: hiker 2 - -        zombie_3: man 3 bone khaki        zombie_4: hiker 4 moss -
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402,F401  isort: skip
import bmesh  # noqa: E402
import numpy as np  # noqa: E402
from scipy import ndimage  # noqa: E402
from gloves import noise, spread  # noqa: E402
from human import smooth  # noqa: E402

COLORS = {"bone": (168, 160, 142), "khaki": (112, 98, 72), "moss": (74, 80, 54)}
# Middle of the head, half the distance of the eyes and their height in the models.
FACES = {"man": (0.01, 0.0345, 1.641), "hiker": (-0.06, 0.0348, 1.662)}
# Skin, hollows below it and hair of each of them.
SKINS = {1: ((146, 152, 126), (74, 62, 70)), 2: ((140, 142, 124), (92, 66, 74)), 3: ((112, 114, 96), (52, 44, 50)), 4: ((118, 128, 112), (78, 72, 88))}
BLOOD, OLD_BLOOD, DIRT, MEAT = (np.array(tone) / 255 for tone in ((92, 8, 6), (50, 12, 8), (58, 48, 36), (112, 26, 22)))
TRIANGLES = 60000


def array(items, key, wide=3, kind="f"):
    data = np.empty(len(items) * wide, kind)
    items.foreach_get(key, data)
    return data.reshape(-1, wide).astype(float if kind == "f" else int)


def load(path):
    bpy.ops.import_scene.gltf(filepath=path)
    items = list(bpy.data.objects)
    rig = next(item for item in items if item.type == "ARMATURE")
    rig.animation_data_clear()
    for bone in rig.pose.bones:
        bone.matrix_basis.identity()
    joints = {bone.name: np.array(rig.matrix_world @ bone.head_local) for bone in rig.data.bones}
    body = next(item for item in items if item.name.startswith("char"))
    bpy.context.view_layer.update()
    place = body.matrix_world.copy()
    body.modifiers.clear()
    body.parent = None
    body.data.transform(place)
    body.matrix_world.identity()
    for item in items:
        if item is not body:
            bpy.data.objects.remove(item)
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(body.data)
    bm.free()
    bpy.context.view_layer.objects.active = body
    if body.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    return body, joints


def picture_of(item, name):
    return next((node.image for node in item.data.materials[0].node_tree.nodes if node.type == "TEX_IMAGE" and name in node.image.name.lower()), None)


def pixels(image):
    data = np.empty(image.size[0] * image.size[1] * 4, "f")
    image.pixels.foreach_get(data)
    return data.reshape(image.size[1], image.size[0], 4)


def put(image, data):
    image.pixels.foreach_set(data.ravel().astype("f"))
    image.update()
    image.pack()


def bell(value, wide):
    return np.exp(-(value / wide) ** 2)


def main():
    target, base, number, top, legs = sys.argv[-5:]
    number = int(number)
    middle, eye_x, eye_z = FACES[base]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    body, joints = load(f"sol/{base}.glb")
    mesh = body.data
    points = array(mesh.vertices, "co")
    group = body.vertex_groups.new(name="free")
    face = (np.abs(points[:, 0]) < 0.07) & (np.abs(points[:, 2] - eye_z + 0.03) < 0.075) & (points[:, 1] < middle - 0.04)
    group.add([int(i) for i in np.nonzero(~face)[0]], 1, "REPLACE")
    modifier = body.modifiers.new("light", "DECIMATE")
    modifier.ratio, modifier.vertex_group = TRIANGLES / len(mesh.polygons), "free"
    bpy.ops.object.modifier_apply(modifier="light")
    points = array(mesh.vertices, "co")

    # ---- Where every texel lies
    color_image = picture_of(body, "basecolor")
    picture = pixels(color_image)
    size = picture.shape[0]
    mesh.calc_loop_triangles()
    loops = np.array([triangle.loops[:] for triangle in mesh.loop_triangles])
    vertex = np.array([loop.vertex_index for loop in mesh.loops])
    normals = array(mesh.vertices, "normal")
    flat = array(mesh.uv_layers.active.data, "uv", 2)
    maps, known = spread(flat, loops, np.c_[points[vertex], normals[vertex]], size)
    rows = np.nonzero(known.ravel())[0]
    p, normal = maps[..., :3].reshape(-1, 3)[rows].astype(float), maps[..., 3:].reshape(-1, 3)[rows].astype(float)
    color = picture[..., :3].reshape(-1, 3)[rows].astype(float)
    light = color @ (0.3, 0.59, 0.11)
    red, green, blue = color.T
    x, y, z = p.T
    neck = joints["neck"][2]

    def grain(wide, seed):
        return noise(p, wide, seed + number * 40)

    # ---- What is skin, hair, cloth
    head = (z > neck - 0.03) & (np.abs(x) < 0.14) & (np.hypot(x, y - middle) < 0.16)
    arms = (np.abs(x) > 0.2) & (z > 0.6) & (z < 1.4)
    skin = (red > green * 1.1) & (red < green * 2.0) & ((head & (np.abs(x) < 0.12)) | arms)
    front = (z > eye_z - 0.12) & (y < middle - 0.03) & (np.abs(x) < 0.075)
    skin |= front & (red > green * 1.1)
    jacket = np.zeros(len(p), bool)
    if base == "hiker":
        # Red hair and warm skin are close to each other, so their places decide as well.
        ox, oz = np.abs(x), z - eye_z
        bare = (y < middle - 0.03) & (oz < 0.054 - 7 * ox ** 2) & (oz > -0.05 + 0.25 * np.maximum(ox - 0.03, 0) - 0.012 * (ox < 0.02)) & (ox < 0.066)
        ears = (ox > 0.066) & (np.abs(oz + 0.012) < 0.034) & (np.abs(y - middle - 0.0) < 0.03)
        hair = head & (z > eye_z - 0.1) & (red > green * 1.3) & ~bare & ~ears
        skin = (skin | ((bare | ears) & head)) & ((red < green * 1.75) | front | ears)
        jacket = (((red > green * 1.9) & (z > 0.85)) | ((red > green * 1.45) & (z > 1.38) & ((np.hypot(x, y - middle) > 0.09) | (z < neck + 0.03)))) & (z < eye_z - 0.02) & ~front
        skin &= ~jacket
    else:
        hair = head & (light < 0.2) & (z > eye_z - 0.1)
    skin &= ~hair
    cloth = ~skin & ~hair
    fresh = color.copy()

    def dye(where, name):
        share = light[where] / max(1e-3, np.median(light[where]))
        fresh[where] = np.clip(np.array(COLORS[name]) / 255 * np.clip(share, 0.25, 2.2)[:, None], 0, 1)

    if top != "-":
        dye(jacket if base == "hiker" else cloth & (z > 0.93) & (z < neck + 0.06) & (np.abs(red - blue) < 0.12) & (blue <= red * 1.45), top)
    if legs != "-":
        dye(cloth & (z > 0.09) & (z < 0.97) & (np.abs(x) < 0.3) & (blue > red * np.where(z > 0.88, 1.3, 1.05)), legs)

    def cover(share, tone, where=None):
        share = np.clip(share if where is None else share * where, 0, 1)[:, None]
        fresh[:] = fresh * (1 - share) + share * tone

    # ---- Dead skin: no blood below it any more, blotches, veins
    tone, hollow = (np.array(value) / 255 for value in SKINS[number])
    usual = np.median(light[skin & front]) if (skin & front).any() else np.median(light[skin])
    shade = np.clip(light / usual, 0.12, 1.35)[:, None] ** 1.25
    blotch = smooth(grain(0.03, 1) + 0.5 * grain(0.011, 2), 0.1, 0.85)[:, None]
    dead = tone * shade * (1 - 0.55 * blotch) + hollow * shade * 0.55 * blotch
    dead *= (1 + 0.10 * grain(0.004, 3))[:, None]
    wave = grain(0.021, 4) + 0.35 * grain(0.008, 5)
    veins = bell(wave, 0.045) * smooth(grain(0.06, 6), -0.35, 0.25)
    dead = dead * (1 - 0.5 * veins[:, None]) + np.array((44, 40, 62)) / 255 * 0.5 * veins[:, None]
    # Soft borders between both
    share = np.zeros(size * size)
    share[rows] = skin
    share = ndimage.gaussian_filter(share.reshape(size, size), size / 700).ravel()[rows]
    # Nothing beyond the border of a piece counts.
    share = share / np.maximum(ndimage.gaussian_filter(known.astype(float), size / 700).ravel()[rows], 1e-3) * (head | arms)
    if base == "hiker":
        rough = 0.006 * grain(0.012, 20) + 0.004 * grain(0.0035, 21)
        soft = smooth(0.056 - 7 * ox ** 2 - oz + rough, -0.004, 0.006) * smooth(oz + 0.052 + rough * 1.6, -0.016, 0.012) * smooth(0.069 - ox + rough, -0.006, 0.007) * (y < middle - 0.02)
        # A thin beard on dead cheeks, thick hair above
        soft = np.maximum(soft, 0.5 * (y < middle - 0.02) * (oz < -0.03))
        share = np.where(head & ~ears & (oz > -0.115) & (y < middle), soft, share)
    share = share[:, None]
    old = color * np.where(hair, 0.36, 0.9)[:, None] + light[:, None] * np.where(hair, 0.22, 0.0)[:, None]
    brows = bell(z - eye_z - 0.019, 0.007) * (np.abs(np.abs(x) - 0.034) < 0.024) * (y < middle - 0.05) * smooth(-light / usual, -0.8, -0.5)
    dyed = (jacket | cloth) & ~head
    mixed = dead * share + np.where(hair[:, None], old, fresh) * (1 - share)
    fresh[:] = np.where(dyed[:, None], fresh, mixed * (1 - 0.6 * brows[:, None]))

    # ---- Eyes: hollow, dark around, milky without a pupil
    ahead = y < middle - 0.045
    ex, ez = np.abs(x) - eye_x, z - eye_z
    socket = np.exp(-((ex + 0.002) / 0.021) ** 2 - ((ez + 0.003) / 0.0145) ** 2) * ahead
    cover(socket * 0.85, np.array((38, 22, 26)) / 255, skin | (light < 0.3))
    ball = np.clip(1.6 - 1.6 * ((ex / 0.0145) ** 2 + (ez / 0.0048) ** 2), 0, 1) * ahead
    far = np.hypot(ex, ez)
    milk = np.array((196, 192, 164)) / 255 * (1 - 0.38 * smooth(-far, -0.0062, -0.0048) + 0.18 * smooth(-far, -0.0045, -0.001))[:, None]
    milk = milk * (1 - 0.5 * smooth(np.abs(ex), 0.007, 0.013))[:, None] + np.array((120, 26, 20)) / 255 * 0.4 * smooth(np.abs(ex), 0.007, 0.013)[:, None]
    share = ball[:, None]
    fresh[:] = fresh * (1 - share) + milk * share

    # ---- Blood: around the mouth and down from it, on the shirt, on both arms
    wet = np.zeros(len(p))
    mouth = eye_z - 0.071
    streaks = 0.5 + 0.5 * noise(np.stack([x, y * 0.3, z * 0.12], 1), 0.0065, 7 + number)
    smear = np.exp(-(x / 0.034) ** 2 - ((z - mouth + 0.004) / 0.017) ** 2) * ahead
    run = np.exp(-(x / 0.027) ** 2) * smooth(mouth - z, 0.0, 0.012) * smooth(z, neck - 0.06, mouth - 0.03) * ahead * smooth(streaks, 0.42, 0.62)
    bib = np.exp(-(x / 0.11) ** 2 - ((z - neck + 0.12) / 0.11) ** 2) * (y < joints["Spine"][1]) * smooth(streaks + 0.45 * grain(0.03, 8), 0.42, 0.72)
    lips = np.exp(-(x / 0.021) ** 2 - ((z - mouth) / 0.0032) ** 2) * ahead
    splash = smooth(grain(0.075, 9) + 0.4 * grain(0.016, 10), 0.52, 0.72) * (y < middle + 0.08) * (z > 0.35)
    hands = smooth(np.abs(x), 0.52, 0.68) * smooth(grain(0.028, 11) + 0.5 * grain(0.01, 12), -0.35, 0.3)
    for amount, strength in ((bib, 0.92), (splash, 0.86), (hands * 0.9, 0.85)):
        cover(amount * strength, OLD_BLOOD)
        wet = np.maximum(wet, amount * 0.4)
    for amount in (np.clip(smear * 1.5 * (0.55 + 0.6 * streaks), 0, 1), run):
        cover(amount * 0.92, BLOOD)
        wet = np.maximum(wet, amount)
    cover(lips, np.array((20, 4, 4)) / 255)

    # ---- Wounds: ragged holes with raw edges, on the head, the chest, the arms and a leg
    side = 1 if number % 2 else -1
    chest = joints["Spine"]
    spots = [((side * 0.052, middle - 0.075, eye_z - 0.045), 0.021), ((-side * 0.03, middle - 0.09, eye_z + 0.052), 0.014), ((side * 0.09, chest[1] - 0.12, chest[2] - 0.02), 0.048),
             ((-side * 0.11, chest[1] - 0.10, chest[2] - 0.22), 0.040), (joints["LeftForeArm"] * 0.55 + joints["LeftHand"] * 0.45, 0.040), (joints["RightArm"] * 0.5 + joints["RightForeArm"] * 0.5, 0.045),
             (joints["LeftUpLeg"] * 0.4 + joints["LeftLeg"] * 0.6 + (0, -0.07, 0), 0.055), (joints["RightLeg"] + (0, -0.05, -0.05), 0.045), ((side * 0.08, chest[1] + 0.13, chest[2] - 0.04), 0.06)]
    hole = np.zeros(len(p))
    for place, wide in spots:
        near = np.linalg.norm(p - np.asarray(place), axis=1) / wide + 0.38 * grain(wide * 0.45, 13) + 0.16 * grain(wide * 0.13, 14)
        raw, rim = smooth(-near, -0.92, -0.70), bell(near - 0.98, 0.13)
        around = smooth(-near, -1.9, -0.9)
        cover(around * 0.6, OLD_BLOOD)
        cover(raw, MEAT * (0.62 + 0.55 * smooth(grain(0.005, 15), -0.5, 0.6))[:, None])
        cover(raw * smooth(-near, -0.42, -0.1) * 0.8, np.array((26, 5, 5)) / 255)
        cover(rim * 0.75, tone * 0.62, skin)
        cover(rim * 0.6, np.array((22, 18, 16)) / 255, cloth)
        wet, hole = np.maximum(wet, raw), np.maximum(hole, raw)

    # ---- Dirt from below, and everywhere a little
    mud = smooth(0.42 - z + 0.16 * grain(0.05, 16), 0.0, 0.42) * 0.75 + 0.42 * smooth(grain(0.09, 17) + 0.5 * grain(0.02, 18), 0.05, 0.9)
    cover(mud * (1 - wet) * 0.8, DIRT * (0.8 + 0.3 * light[:, None]), cloth)
    cover(mud * (1 - wet) * 0.30, DIRT, skin)
    fresh[cloth] *= 0.88

    result = picture.copy()
    whole = result[..., :3].reshape(-1, 3)
    whole[rows] = np.clip(fresh, 0, 1)
    # The colors go on beyond the borders of every piece, otherwise the old ones would show at the seams.
    near = ndimage.distance_transform_edt(~known, return_distances=False, return_indices=True)
    result[..., :3] = whole.reshape(size, size, 3)[near[0], near[1]]
    put(color_image, result)
    shine = picture_of(body, "rough") or picture_of(body, "metallic")
    if shine:
        values = pixels(shine)
        assert values.shape[0] == size, values.shape
        channel = values[..., 1].reshape(-1)
        channel[rows] = channel[rows] * (1 - wet) + 0.24 * wet
        values[..., 1] = channel.reshape(size, size)
        put(shine, values)
    print("skin", round(skin.mean(), 3), "hair", round(hair.mean(), 3), "shine", bool(shine))

    # ---- Starved: hollow cheeks, temples and eyes, and holes where the wounds are
    x, y, z = points.T
    ahead = y < middle - 0.02
    away = normals.copy()
    deep = 0.0065 * np.exp(-((np.abs(x) - 0.047) / 0.017) ** 2 - ((z - eye_z + 0.049) / 0.022) ** 2) * ahead
    deep += 0.0045 * np.exp(-((np.abs(x) - 0.064) / 0.014) ** 2 - ((z - eye_z - 0.022) / 0.02) ** 2) * ahead
    deep += 0.0030 * np.exp(-((np.abs(x) - eye_x) / 0.019) ** 2 - ((z - eye_z - 0.001) / 0.013) ** 2) * (y < middle - 0.05)
    deep -= 0.0022 * np.exp(-((np.abs(x) - 0.052) / 0.012) ** 2 - ((z - eye_z + 0.022) / 0.009) ** 2) * ahead
    for place, wide in spots:
        deep += min(0.007, wide * 0.14) * smooth(-np.linalg.norm(points - np.asarray(place), axis=1) / wide, -0.9, -0.3)
    mesh.vertices.foreach_set("co", (points - away * deep[:, None]).astype("f").ravel())
    mesh.polygons.foreach_set("use_smooth", np.ones(len(mesh.polygons), bool))
    mesh.update()
    body.name = "char1"
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(target))


if __name__ == "__main__":
    main()
