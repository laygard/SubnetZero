"""Boots, trousers and jackets that both sides of the base game use, each cut a little differently."""
from fabric import *  # noqa: F403
from garments import *  # noqa: F403
from garments import apply, bell, beyond, coordinates, drape, fold, lighter, lining, mark, piece, ramp, soften, straight
from human import SIDES, SOLE
from mathutils.geometry import convex_hull_2d
import numpy as np


def boots(human, material, sole, high):
    """Upper of one piece, sole with heel and laces. Returns (upper, sole) for each side; high is the top above the ground."""
    result = {}
    for tail, side in SIDES:
        ankle = human.joints["r-ankle"]
        x0 = ankle[0]

        def at(x, y, z):
            return ((x0 + x) * side, y, z)

        top = human.joints["r-knee"] * ((high - ankle[2]) / (human.joints["r-knee"][2] - ankle[2])) + ankle * (1 - (high - ankle[2]) / (human.joints["r-knee"][2] - ankle[2]))
        lean = top[0] - x0
        shaft = cloth_tube([at(lean, -0.012, high), at(lean * 0.6, -0.012, 0.6 * high + 0.05), at(lean * 0.2, -0.01, 0.15), at(0, 0.0, 0.105), at(0, 0.005, 0.05)],
                           [(0.056, 0.053), (0.053, 0.049), (0.051, 0.044), (0.056, 0.042), (0.06, 0.04)], material, rings=14, sides=24, power=2.15)
        foot = cloth_tube([at(0.002, -0.079, 0.05), at(0.002, -0.064, 0.05), at(0.003, -0.02, 0.055), at(0.004, 0.03, 0.058), at(0.004, 0.075, 0.05), at(0.003, 0.12, 0.044), at(0.0, 0.165, 0.042), at(-0.006, 0.2, 0.04), at(-0.01, 0.219, 0.038)],
                          [(0.036, 0.026), (0.055, 0.0375), (0.072, 0.042), (0.074, 0.0435), (0.064, 0.046), (0.051, 0.0525), (0.042, 0.0525), (0.032, 0.042), (0.014, 0.022)], material, up=(0, 0, 1), rings=26, sides=24, power=2.35)
        upper = join([shaft, foot])
        for layer in list(upper.data.uv_layers):
            upper.data.uv_layers.remove(layer)
        apply(upper, "REMESH", mode="VOXEL", voxel_size=0.0045)
        apply(upper, "SMOOTH", factor=0.5, iterations=14)
        points = coordinates(upper)
        local = points * (side, 1, 1) - (x0, 0, 0)
        # The leather bends in front of the ankle and behind the toes.
        fold = 0.0022 * np.sin(local[:, 2] * 210) * bell(local[:, 2] - 0.155, 0.045) * ramp(local[:, 1], -0.05, 0.03) + 0.0013 * np.sin(local[:, 1] * 330) * bell(local[:, 1] - 0.115, 0.02) * ramp(local[:, 2], 0.05, 0.08)
        # Cap over the toes and a strip up the heel, both a little thicker.
        cap = 0.0016 * ramp(local[:, 1] + 0.25 * (local[:, 2] - 0.05), 0.158, 0.162) + 0.0016 * ramp(-local[:, 1] - 0.18 * np.abs(local[:, 0]) * 3, 0.036, 0.04) * ramp(local[:, 2], 0.0, 0.02)
        points = points + coordinates(upper, "normal") * (fold + cap)[:, None]
        points[:, 2] = np.maximum(points[:, 2], 0.022)
        place(upper, points)
        mark(upper, seam=beyond(local[:, 1] + 0.25 * (local[:, 2] - 0.05) - 0.158, local[:, 1] > 0.1), seam2=beyond(0.038 + local[:, 1] + 0.54 * np.abs(local[:, 0]), local[:, 1] < -0.01), along=local[:, 2] + local[:, 0], crease=0.35 + 0.65 * bell(local[:, 2] - 0.155, 0.05))
        upper.data.attributes["hem"].data.foreach_set("value", np.maximum(high - 0.004 - points[:, 2], 0.0).astype(np.float32))
        upper.data.materials.clear()
        upper.data.materials.append(material)
        upper.name = "boot" + tail

        outline = []
        for t in np.linspace(0, 1, 34, endpoint=False):
            angle = 2 * math.pi * t
            y = 0.069 - 0.1545 * math.cos(angle)
            width = float(np.interp(y, [-0.0855, -0.07, -0.04, 0.0, 0.05, 0.1, 0.14, 0.18, 0.21, 0.2235], [0.012, 0.032, 0.042, 0.041, 0.042, 0.052, 0.054, 0.046, 0.028, 0.008]))
            middle = float(np.interp(y, [-0.08, 0.05, 0.14, 0.22], [0.002, 0.004, 0.002, -0.01]))
            outline.append((middle + (width if angle < math.pi else -width), y))
        bm = bmesh.new()
        rows = []
        for z, grow in ((0.0, -0.002), (0.004, 0.0), (0.021, 0.0), (0.0225, 0.0035), (0.034, 0.0035), (0.036, 0.0)):
            row = []
            for x, y in outline:
                arch = 0.006 * math.exp(-((y - 0.018) / 0.026) ** 4) if z < 0.01 else 0.0
                toe = 0.013 * max(0.0, (y - 0.15) / 0.07) ** 2
                away = math.hypot(x - 0.002, (y - 0.069) / 2.6) or 1
                row.append(bm.verts.new(at(x + (x - 0.002) / away * grow, y + (y - 0.069) / 2.6 / away * grow, z + arch + toe)))
            rows.append(row)
        for low, upward in zip(rows, rows[1:]):
            for i in range(len(low)):
                bm.faces.new((low[i - 1], low[i], upward[i], upward[i - 1]))
        bm.faces.new(rows[0])
        bm.faces.new(rows[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        mesh = bpy.data.meshes.new("sole")
        bm.to_mesh(mesh)
        bm.free()
        below = bpy.data.objects.new("sole" + tail, mesh)
        bpy.context.scene.collection.objects.link(below)
        mesh.materials.append(sole)
        result[tail] = (upper, below)
    return result


def _leg(human, points):
    """For points of the legs: middle of the limb at this height and how far they are from it."""
    hip, knee, ankle = human.joints["r-upper-leg"], human.joints["r-knee"], human.joints["r-ankle"]
    heights = [ankle[2] - 0.1, ankle[2], knee[2], hip[2], hip[2] + 0.3]
    x = np.interp(points[:, 2], heights, [ankle[0], ankle[0], knee[0], hip[0], hip[0]])
    y = np.interp(points[:, 2], heights, [ankle[1], ankle[1], knee[1], hip[1], hip[1]])
    return points[:, 0] - np.sign(points[:, 0]) * x, points[:, 1] - y


def trousers(human, material, colliders, tucked=None, seed=1):
    """tucked: height of the boots they are tucked into, or None if they fall over the boots."""
    middle = human.points[human.faces].mean(axis=1)
    knee, crotch = human.joints["r-knee"][2], 0.845 + SOLE
    bottom = (tucked - 0.045) if tucked else 0.105
    mask = ~human.eyes & (middle[:, 2] < 1.075 + SOLE * 0.5) & (middle[:, 2] > bottom) & (human.share("hand", "lower_arm", "upper_arm", "shoulder")[human.faces].mean(axis=1) < 0.05)

    def room(p, share):
        z = p[:, 2]
        base = np.interp(z, [0.1, 0.2, 0.35, knee - 0.06, knee + 0.05, 0.75, crotch, 1.0, 1.08], [0.026, 0.027, 0.021, 0.018, 0.014, 0.015, 0.011, 0.007, 0.003] if not tucked else [0.012, 0.012, 0.022, 0.019, 0.017, 0.019, 0.016, 0.009, 0.003])
        return base

    item = piece(human, mask, "trousers", material, room, 5)
    apply(item, "SUBSURF", levels=1)

    def pinned(p):
        held = ramp(p[:, 2], 1.03 + SOLE, 1.06 + SOLE)
        if tucked:
            return np.maximum(held, ramp(-p[:, 2], -(tucked + 0.012), -(tucked - 0.012)))
        # The shoe holds the hem up.
        return np.maximum(held, 0.5 * ramp(-p[:, 2], -0.15, -0.125))

    def larger(p):
        """Legs are cut longer than they are, so that the cloth piles up at the knees and above the boots."""
        q = p.copy()
        down = np.maximum(crotch - p[:, 2], 0)
        q[:, 2] -= down * (0.15 if tucked else 0.12)
        x, y = _leg(human, p)
        wide = 0.09 * ramp(down, 0.05, 0.25)
        q[:, 0] += x * wide
        q[:, 1] += y * wide
        return q

    drape(item, colliders, pinned, larger, stiff=(14, 0.9), mass=0.35)
    p = coordinates(item)
    x, y = _leg(human, p)
    soften(item, 0.8 * ramp(-np.abs(p[:, 0]), -0.09, -0.03) * bell(p[:, 2] - crotch - 0.07, 0.07) * (p[:, 1] > 0), 40)
    p = coordinates(item)
    mark(item, seam=beyond(y, np.abs(y) < 0.15), seam2=beyond(p[:, 0], (p[:, 2] > crotch + 0.02) & (np.abs(p[:, 0]) < 0.06)), along=p[:, 2], crease=0.25 + 0.75 * np.maximum.reduce([bell(p[:, 2] - knee, 0.09), bell(p[:, 2] - crotch, 0.05), ramp(-p[:, 2], -0.35, -0.15)]))
    apply(item, "SUBSURF", levels=1)
    p = coordinates(item)
    x, y = _leg(human, p)
    behind = ramp(-y, -0.03, 0.05)
    low = tucked + 0.05 if tucked else 0.16
    height = 0.0024 + 0.0065 * bell(p[:, 2] - knee + 0.02, 0.085) * (0.35 + 0.65 * behind) + 0.0085 * bell(p[:, 2] - low, 0.075) + 0.0045 * bell(p[:, 2] - crotch, 0.045) * ramp(-np.abs(p[:, 0]), -0.14, -0.04)
    item = fold(item, height * ramp(-p[:, 2], -1.04, -0.98), np.arctan2(y, x) * 0.075, seed, 27.0)
    # Finer ones between them, and at the hip where the leg bends
    p = coordinates(item)
    fine = 0.0011 + 0.0022 * bell(p[:, 2] - knee, 0.1) + 0.002 * bell(p[:, 2] - low, 0.09) + 0.002 * bell(p[:, 2] - crotch - 0.06, 0.05) * (p[:, 1] > 0)
    return fold(item, fine * ramp(-p[:, 2], -1.04, -0.98), np.arctan2(y, x) * 0.075, seed + 4.4, 61.0)


def hang(points, amount):
    """Cloth spans hollows: moves the points of the trunk out to the convex outline at their height."""
    result = points.copy()
    inside = np.nonzero(amount > 0.01)[0]
    middle = np.array([0.0, -0.02])
    angles = np.arctan2(points[:, 1] - middle[1], points[:, 0])
    levels = np.arange(points[inside, 2].min(), points[inside, 2].max() + 0.02, 0.02)
    grid = np.linspace(-np.pi, np.pi, 181)
    table = np.zeros((len(levels), len(grid)))
    for row, level in enumerate(levels):
        near = inside[np.abs(points[inside, 2] - level) < 0.025]
        flat = points[near][:, :2] - middle
        corners = flat[convex_hull_2d([tuple(p) for p in flat])]
        after = np.roll(corners, -1, axis=0) - corners
        outward = np.stack([after[:, 1], -after[:, 0]], axis=1)
        outward *= np.sign(np.sum(outward * corners, axis=1))[:, None]
        # Distance from the middle to the outline in every direction.
        against = np.stack([np.cos(grid), np.sin(grid)], axis=1) @ outward.T
        reach = np.sum(outward * corners, axis=1)
        table[row] = np.where(against > 1e-9, reach / np.maximum(against, 1e-9), np.inf).min(axis=1)
    for index in inside:
        at = min(max((points[index, 2] - levels[0]) / 0.02, 0), len(levels) - 1.001)
        low = int(at)
        outer = np.interp(angles[index], grid, table[low] * (1 - at + low) + table[low + 1] * (at - low))
        way = points[index, :2] - middle
        now = np.linalg.norm(way)
        result[index, :2] = middle + way / now * (now + max(outer - now, 0) * amount[index])
    return result


def arm_way(human, p):
    """How far along the arm a point lies (from the shoulder), and its place across: to the back, and downwards."""
    side = np.where(p[:, 0] > 0, 1, -1)[:, None] * np.array([1, 0, 0]) + np.array([0, 1, 1])
    q = p * side
    shoulder, elbow, wrist = human.joints["r-shoulder"], human.joints["r-elbow"], human.joints["r-hand"]
    upper, lower = np.linalg.norm(elbow - shoulder), np.linalg.norm(wrist - elbow)
    a, b = (elbow - shoulder) / upper, (wrist - elbow) / lower
    first, second = (q - shoulder) @ a, (q - elbow) @ b
    bent = second > 0
    along = np.where(bent, upper + second, np.minimum(first, upper))
    middle = np.where(bent[:, None], elbow + second[:, None] * b, shoulder + first[:, None] * a)
    across = q - middle
    # The chest and the belly lie next to the arm but are no part of it.
    beside = ramp(np.linalg.norm(across, axis=1), 0.08, 0.115)
    along = along * (1 - beside) - 0.1 * beside
    # Down, at a right angle to the arm.
    axis = np.where(bent[:, None], b, a)
    down = np.array([0, 0, -1.0]) - axis * (axis @ np.array([0, 0, -1.0]))[:, None]
    down /= np.linalg.norm(down, axis=1, keepdims=True)
    return along, np.sum(across * np.cross(axis, down), axis=1), np.sum(across * down, axis=1), upper, lower


def jacket(human, material, colliders, hem, waist=0.0, room=1.0, cuff=0.02, tucked=False, frames=36, stiff=(18, 3.0)):
    """hem: height of the lower border. waist: how much wider than the body it hangs there. cuff: how far before the wrist the sleeve ends."""
    middle = human.points[human.faces].mean(axis=1)
    along, *_, upper, lower = arm_way(human, middle)
    arms = human.share("upper_arm", "lower_arm", "hand")[human.faces].mean(axis=1)
    mask = ~human.eyes & (middle[:, 2] > hem) & (human.share("head")[human.faces].mean(axis=1) < 0.12) & (middle[:, 2] < 1.505 + SOLE) & ((arms < 0.5) | (along < upper + lower - cuff)) & ((middle[:, 2] > hem + 0.0) | (arms > 0.5))
    mask &= human.share("hand")[human.faces].mean(axis=1) < 0.5
    mask &= (human.share("upper_leg", "lower_leg")[human.faces].mean(axis=1) < 0.93)

    def distance(p, share):
        way = arm_way(human, p)[0]
        sleeve = np.interp(way, [-0.05, 0.05, upper * 0.6, upper, upper + lower * 0.5, upper + lower], [0.012, 0.014, 0.016, 0.017, 0.016, 0.011]) * room
        body = np.interp(p[:, 2], [hem, 1.0, 1.15, 1.3, 1.42, 1.5, 1.55], [0.02, 0.022, 0.024, 0.017, 0.012, 0.01, 0.012]) * room
        mix = np.clip(share("upper_arm", "lower_arm", "hand"), 0, 1)
        return sleeve * mix + body * (1 - mix)

    def shape(p, share):
        """It hangs from the chest and does not follow the waist or the seat."""
        mix = 1 - np.clip(share("upper_arm", "lower_arm", "hand") * 2, 0, 1)
        wide = waist * bell(p[:, 2] - 1.13, 0.1) * mix
        p = p.copy()
        p[:, 0] *= 1 + wide
        p[:, 1] = (p[:, 1] + 0.02) * (1 + wide * 1.25) - 0.02
        return hang(p, mix * ramp(-p[:, 2], -1.42, -1.3) * 0.92)

    item = piece(human, mask, "jacket", material, distance, 12, shape)
    apply(item, "SUBSURF", levels=1)

    def pinned(p):
        held = ramp(p[:, 2], 1.475 + SOLE, 1.5 + SOLE) * (np.abs(p[:, 0]) < 0.12)
        if tucked:
            held = np.maximum(held, ramp(-p[:, 2], -(hem + 0.03), -(hem + 0.01)) * (np.abs(p[:, 0]) < 0.25) * (arm_way(human, p)[0] < 0.1))
        way = arm_way(human, p)[0]
        return np.maximum(held, 0.55 * ramp(way, upper + lower - cuff - 0.025, upper + lower - cuff - 0.005))

    def larger(p):
        q = p.copy()
        way, back, down, *_ = arm_way(human, p)
        sign = np.where(p[:, 0] > 0, 1, -1)[:, None] * np.array([1, 0, 0]) + np.array([0, 1, 1])
        a = human.joints["r-elbow"] - human.joints["r-shoulder"]
        b = human.joints["r-hand"] - human.joints["r-elbow"]
        a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
        sleeve = ramp(way, 0.0, 0.08)
        q += sign * (a * (np.clip(way, 0, upper) * 0.1 * sleeve)[:, None] + b * (np.maximum(way - upper, 0) * 0.2)[:, None])
        trunk = 1 - ramp(way, -0.06, 0.02)
        q[:, 2] -= np.maximum(1.35 - p[:, 2], 0) * (0.09 if not tucked else 0.1) * trunk
        q[:, 0] += p[:, 0] * 0.035 * trunk
        q[:, 1] += p[:, 1] * 0.035 * trunk
        return q

    drape(item, colliders, pinned, larger, frames, stiff=stiff, mass=0.5)
    p = coordinates(item)
    # The skin has a cleft there, the cloth has not.
    soften(item, 0.8 * ramp(-np.abs(p[:, 0]), -0.075, -0.03) * ramp(-p[:, 2], -1.12, -1.02) * (p[:, 1] < 0), 60)
    p = coordinates(item)
    way, back, down, *_ = arm_way(human, p)
    on_arm = way > 0.035
    crease = np.where(on_arm, 0.35 + 0.65 * np.maximum(bell(way - upper, 0.09), ramp(way, upper + lower - 0.1, upper + lower)), 0.3 + 0.6 * bell(p[:, 2] - 1.08, 0.09))
    mark(item, seam=np.where(on_arm, np.clip(back, -0.2, 0.2), 0.2), seam2=beyond(p[:, 1] + 0.02, ~on_arm & (p[:, 2] < 1.36)), seam3=beyond(way - 0.03, p[:, 2] > 1.2), along=np.where(on_arm, way, p[:, 2]), crease=crease)
    apply(item, "SUBSURF", levels=1)
    # The seam of the sleeve goes around the shoulder in one line, its stitches are counted around it.
    around = np.empty(len(item.data.vertices))
    item.data.attributes["seam3"].data.foreach_get("value", around)
    item.data.attributes["seam3"].data.foreach_set("value", straight(item, around).astype(np.float32))
    p = coordinates(item)
    way, back, down, *_ = arm_way(human, p)
    sleeve = ramp(way, 0.02, 0.07)
    inside = 0.4 + 0.6 * ramp(-back, -0.02, 0.03)
    height = 0.0026 + sleeve * (0.006 * bell(way - upper, 0.075) * inside + 0.006 * ramp(way, upper + lower - 0.15, upper + lower - 0.08) * ramp(-way, -(upper + lower - 0.03), -(upper + lower - 0.06))) + (1 - sleeve) * (0.0045 * bell(p[:, 2] - 1.1, 0.07) + 0.0026 * bell(way + 0.03, 0.05) * ramp(-p[:, 2], -1.4, -1.3))
    # The zip keeps the front flat.
    # The cuff itself is sewn double and stays smooth.
    room = room * (1 - 0.85 * ramp(way, upper + lower - 0.05, upper + lower - 0.02))
    height = height * (1 - 0.9 * ramp(-np.abs(p[:, 0]), -0.07, -0.035) * (p[:, 1] > 0) * (1 - sleeve))
    # Flaps lie on the front below the chest, there the cloth is stiff.
    flaps = np.zeros(len(p)) if tucked else bell(p[:, 2] - 1.02, 0.055) * ramp(p[:, 1], -0.03, 0.03) * (1 - sleeve)
    height = height * (1 - 0.8 * flaps)
    soften(item, np.maximum.reduce([ramp(-np.abs(p[:, 0]), -0.11, -0.05) * (p[:, 1] > 0) * (p[:, 2] < 1.46), ramp(-p[:, 2], -(hem + 0.07), -(hem + 0.03)), flaps]) * (1 - sleeve), 90)
    item = fold(item, height * room, np.where(way > 0.035, np.arctan2(back, down) * 0.055, np.arctan2(p[:, 1] + 0.02, p[:, 0]) * 0.14), 3.7, 29.0)
    p = coordinates(item)
    # Fine folds in the elbow, above the cuff and below the armpit
    fine = 0.0009 + sleeve * (0.0021 * bell(way - upper, 0.09) + 0.0018 * bell(way - upper - lower + 0.1, 0.06)) + (1 - sleeve) * 0.0014 * bell(way + 0.03, 0.06) * ramp(-p[:, 2], -1.42, -1.3)
    front = ramp(-np.abs(p[:, 0]), -0.07, -0.035) * (p[:, 1] > 0) * (1 - sleeve)
    fold(item, fine * room * (1 - 0.9 * front), np.where(way > 0.035, np.arctan2(back, down) * 0.055, np.arctan2(p[:, 1] + 0.02, p[:, 0]) * 0.14), 9.1, 63.0)
    around, along = np.empty(len(p)), np.empty(len(p))
    item.data.attributes["seam3"].data.foreach_get("value", around)
    item.data.attributes["along"].data.foreach_get("value", along)
    along = np.where(np.abs(around) < 0.03, np.arctan2(back, down) * 0.075, along)
    item.data.attributes["along"].data.foreach_set("value", along.astype(np.float32))
    return item
