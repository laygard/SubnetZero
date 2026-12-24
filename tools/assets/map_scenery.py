"""Plants, water, cloth and the surroundings of maps."""
import math

import numpy as np

import map_kit as kit
from geometry import linear, quads, unit
from map_kit import mesh, random

GRASS, STUCCO, SAND, TILES, ROOF = "base:grass", "base:stucco", "base:sand", "base:tiles", "base:roof_tiles"
# Flagstones in sand, concrete slabs, small granite setts, masonry of field stones
PAVING, SLABS, SETTS, RUBBLE = "base:paving", "base:slabs", "base:setts", "base:rubble"
BARK, TIMBER = (128, 102, 78), (226, 188, 150)


def colored(material, positions, normals, faces, tints, uv=None):
    """Part whose corners have different colors."""
    mesh.add(material, positions, normals, faces, uv=uv)
    mesh.pieces[-1]["tint"] = linear(np.asarray(tints))


def leaf_cards(places, facing, size, tint, light, loose=0.55):
    """Small pictures of twigs that face roughly in the given directions. loose: how much they turn away from them."""
    count = len(places)
    way = facing + loose * random.normal(size=(count, 3))
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    a = np.cross(way, random.normal(size=(count, 3)))
    a /= np.maximum(np.linalg.norm(a, axis=1, keepdims=True), 1e-6)
    b = np.cross(way, a)
    half = (size * random.uniform(0.75, 1.25, count) / 2)[:, None]
    corners = np.stack([places - a * half - b * half, places + a * half - b * half, places + a * half + b * half, places - a * half + b * half], 1)
    first = np.arange(count) * 4
    faces = np.concatenate([np.stack([first, first + 1, first + 2], 1), np.stack([first, first + 2, first + 3], 1)])
    tints = np.clip(np.array(tint) * light[:, None] + random.uniform(-7, 7, (count, 3)), 5, 255)
    normals = np.repeat(facing * 0.7 + (0, 0.6, 0), 4, axis=0)
    colored("leaves", corners.reshape(-1, 3), normals, faces, np.repeat(tints, 4, axis=0), np.tile([(0, 0), (1, 0), (1, 1), (0, 1)], (count, 1)))


def leaf_cloud(center, radius, count, size, tint=(150, 186, 104), flat=0.85):
    """Clump of twigs. The normals point away from its middle, so the light is soft."""
    way = random.normal(size=(count, 3))
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    deep = random.uniform(0.62, 1.0, count)
    places = np.array(center) + way * deep[:, None] * radius * np.array((1, flat, 1))
    leaf_cards(places, way, size, tint, (0.62 + 0.38 * (deep - 0.62) / 0.38) * (0.84 + 0.16 * way[:, 1]) * random.uniform(0.82, 1.08, count))


def core(center, radius, tint, flat=0.8):
    """Dense middle of a crown, so that one does not look through it."""
    sides, rows = 12, 7
    turn, up = np.meshgrid(np.linspace(0, 2 * math.pi, sides + 1), np.linspace(-math.pi / 2, math.pi / 2, rows), indexing="ij")
    way = np.stack([np.cos(up) * np.cos(turn), np.sin(up), np.cos(up) * np.sin(turn)], -1)
    bump = 1 + 0.12 * np.sin(way[..., 0] * 5 + center[0]) * np.sin(way[..., 2] * 4 + center[2]) + 0.06 * np.sin(way[..., 1] * 9)
    points = np.array(center) + way * (radius * bump)[..., None] * (1, flat, 1)
    mesh.add(GRASS, points.reshape(-1, 3), way.reshape(-1, 3), quads(np.arange(turn.size).reshape(turn.shape)), tint)


def outside(plan, reach, y, material, tint, step=26):
    """Ground around the area, with a hole where the map is."""
    x, z = plan.size
    for x0, z0, x1, z1 in ((-reach, -reach, reach, -z), (-reach, z, reach, reach), (-reach, -z, -x, z), (x, -z, reach, z)):
        mesh.sheet((x0, y, z1), (1, 0, 0), (0, 0, -1), x1 - x0, z1 - z0, material, tint, step)


def crown_shape(way, seed):
    """Uneven outline of a crown: how far it reaches in each direction, about 0.75 to 1.2."""
    a, b, c = way[..., 0], way[..., 1], way[..., 2]
    return 1 + 0.12 * np.sin(3.1 * a + seed) * np.cos(2.7 * c - seed) + 0.09 * np.sin(5.3 * b + 2 * seed + 2.2 * a) + 0.06 * np.sin(8.1 * c + 7.3 * a + 3 * seed)


def tree(x, z, y=0.0, height=6.5, radius=2.4, tint=(150, 186, 104), trunk=0.17, leaves=1100, plan=None, bark=BARK, size=0.62):
    """Broad-leaved tree that grows: limbs, branches and twigs up to an uneven outline, with small leaves at their ends.

    leaves: number of leaf pictures, size: their size in meters. With a plan the trunk stops players and shots.
    """
    seed = random.uniform(0, 6.28)
    lean = random.uniform(-0.25, 0.25, 2)
    middle = np.array((x + lean[0], y + height - radius * 0.86, z + lean[1]))
    fork = np.array((x + lean[0] * 0.3, max(y + 3.05, middle[1] - radius * 0.85), z + lean[1] * 0.3))
    detail = leaves >= 500
    mesh.lathe((x, y - 0.05, z), fork - (x, y - 0.05, z), [(0, trunk * 1.45), (0.12, trunk * 1.2), (0.4, trunk * 1.03), (np.linalg.norm(fork - (x, y - 0.05, z)), trunk * 0.86)], STUCCO, bark, 10 if detail else 6, False)
    ends = []

    def grow(start, way, length, thick, depth):
        """One branch as a bent tube, then smaller ones that leave it. Collects where leaves can sit."""
        points, place, way = [start], start, unit(way)
        parts = 3 if detail else 2
        for i in range(parts):
            way = unit(way + random.normal(0, 0.16, 3) + (0, 0.05, 0))
            step = place + way * length / parts
            out = step - middle
            limit = radius * crown_shape(unit(out), seed) * np.array((1, 0.86, 1))
            share = np.linalg.norm(out / limit)
            if share > 0.93:
                step = middle + out * 0.93 / share
            # Nobody shall walk into a branch.
            step[1] = max(step[1], y + 3.35)
            points.append(step)
            place = step
        if depth > 0:
            # The leaves hide the thinnest twigs.
            mesh.tube(points, thick, STUCCO, bark, 6 if depth > 1 else 3)
        for k in range(1, len(points)):
            if depth <= 1:
                ends.append((points[k], way))
        if depth > 0:
            for i in range(3 if depth > 1 else 4):
                at = points[1 + (i % (len(points) - 1))] if i else points[-1]
                away = unit(np.cross(way, random.normal(size=3)))
                grow(at, way * random.uniform(0.5, 0.9) + away * random.uniform(0.5, 0.95), length * random.uniform(0.55, 0.75), thick * 0.52, depth - 1)

    count = 6 if detail else 4
    for i in range(count):
        turn = 2 * math.pi * i / count + random.uniform(-0.4, 0.4) + seed
        grow(fork, (math.cos(turn), random.uniform(0.35, 0.95), math.sin(turn)), radius * random.uniform(0.62, 0.82), trunk * 0.5, 2)
    grow(fork, (lean[0], 2, lean[1]), radius * 0.95, trunk * 0.62, 2)
    # Leaves gather around the twigs, most of them close to the outline.
    spots, ways = np.array([e[0] for e in ends]), np.array([e[1] for e in ends])
    out = spots - middle
    limit = np.linalg.norm(out / (radius * np.array((1, 0.86, 1))), axis=1)
    chance = np.clip(limit, 0.12, 1) ** 1.6
    pick = random.choice(len(spots), leaves, p=chance / chance.sum())
    places = spots[pick] + random.normal(0, 0.22 * radius / 2.4 + 0.1, (leaves, 3))
    way = (places - middle) / np.maximum(np.linalg.norm(places - middle, axis=1, keepdims=True), 1e-6)
    deep = np.linalg.norm((places - middle) / (radius * np.array((1, 0.86, 1))), axis=1) / crown_shape(way, seed)
    # Leaves stay above the heads.
    keep = (deep < 1.05) & (places[:, 1] > y + 2.75 + 0.85 * size)
    places, way, deep = places[keep], way[keep], np.clip(deep[keep], 0, 1)
    light = (0.5 + 0.42 * deep ** 1.5) * (0.88 + 0.16 * way[:, 1]) * random.uniform(0.86, 1.1, len(places))
    leaf_cards(places, unit_rows(way * 0.7 + ways[pick][keep] * 0.5), size, tint, light, 0.9)
    if plan is not None:
        # A little wider than the trunk, so that bots do not get caught on it
        wide = max(trunk, 0.25)
        plan.hidden((x - wide, y - 0.05, z - wide), (x + wide, y + 3.2, z + wide), "round")


def unit_rows(values):
    return values / np.maximum(np.linalg.norm(values, axis=1, keepdims=True), 1e-6)


def palm(x, z, y=0.0, height=6.0, tint=(104, 128, 62), fronds=15, plan=None, dates=True, leaflets=3):
    """Date palm with bent feathers. leaflets: pairs on each of the seven parts of a feather."""
    lean = random.uniform(-0.35, 0.35, 2)
    profile = []
    for i in range(int(height / 0.28)):
        profile += [(i * 0.28, 0.17), (i * 0.28 + 0.24, 0.205)]
    top = np.array((x + lean[0], y + height, z + lean[1]))
    mesh.lathe((x, y - 0.05, z), top - (x, y, z), profile, STUCCO, (166, 132, 96), 9, False)
    for i in range(fronds):
        turn = 2 * math.pi * i / fronds + random.uniform(-0.15, 0.15)
        up = random.uniform(0.15, 1.15)
        out = np.array((math.cos(turn), 0, math.sin(turn)))
        length = random.uniform(2.3, 3.0)
        way = [top + out * length * t + np.array((0, length * (up * t - (0.55 + 0.4 * up) * t * t * 1.35), 0)) for t in np.linspace(0, 1, 8)]
        side = np.cross(out, (0, 1, 0))
        shadeful = 0.75 + 0.25 * min(up, 1)
        points, normals, faces, tints = [], [], [], []
        for a, b in zip(way, way[1:]):
            start = len(points)
            points += [a - side * 0.022, a + side * 0.022, b + side * 0.018, b - side * 0.018]
            normals += [np.array((0.0, 1.0, 0.0))] * 4
            faces += [[start, start + 1, start + 2], [start, start + 2, start + 3]]
            tints += [np.array((140, 134, 80))] * 4
            for k in range(leaflets):
                p = a + (b - a) * (k + 0.5) / leaflets
                t = np.linalg.norm(p - top) / length
                reach = 0.62 * math.sin(math.pi * min(0.12 + 0.88 * t, 1) ** 0.75) + 0.08
                for s in (-1, 1):
                    tip = p + side * s * reach + (b - a) / np.linalg.norm(b - a) * reach * 0.6 - np.array((0, reach * 0.42, 0))
                    start = len(points)
                    across = (b - a) / np.linalg.norm(b - a) * 0.045 * 3 / leaflets
                    points += [p - across, p + across, tip]
                    normals += [unit(np.array((0, 1, 0)) + side * s * 0.4 + out * 0.2)] * 3
                    faces.append([start, start + 1, start + 2])
                    value = np.array(tint) * shadeful * random.uniform(0.8, 1.12)
                    tints += [value * 0.8, value * 0.8, np.minimum(value * 1.15, 255)]
        colored("fronds", points, normals, faces, tints)
    if dates:
        for i in range(3):
            turn = i * 2.1
            leaf_cloud(top + (math.cos(turn) * 0.42, -0.45, math.sin(turn) * 0.42), 0.24, 14, 0.24, (206, 130, 60), 1.5)
    if plan is not None:
        plan.hidden((x - 0.25, y - 0.05, z - 0.25), (x + 0.25, y + height, z + 0.25), "round")


def hedge(plan, x0, z0, x1, z1, height, y=0.0, tint=(120, 156, 92), step=0.5, collide=True, sides="-x+x-z+z+y"):
    """Trimmed hedge: a box with an uneven surface and leaves that stand out a little. sides: where leaves grow."""
    start = len(mesh.pieces)
    mesh.box((x0 + 0.04, y, z0 + 0.04), (x1 - 0.04, y + height - 0.03, z1 - 0.04), GRASS, tint, 0.06, step, ("-y",))
    for piece in mesh.pieces[start:]:
        bump = np.sin(piece["positions"] * 5.3 + 1.7)[:, [1, 2, 0]] * np.sin(piece["positions"] * 3.1)[:, [2, 0, 1]]
        piece["positions"] += piece["normals"] * bump * 0.035
        piece["tint"] *= (0.85 + 0.15 * bump[:, :1])
    # Twigs on all sides, a little below the surface that one feels
    low, high = np.array((x0, y, z0)), np.array((x1, y + height, z1))
    sizes = [((x1 - x0) * height, 2, -1), ((x1 - x0) * height, 2, 1), ((z1 - z0) * height, 0, -1), ((z1 - z0) * height, 0, 1), ((x1 - x0) * (z1 - z0), 1, 1)]
    for size, axis, side in sizes:
        if ("+" if side > 0 else "-") + "xyz"[axis] not in sides:
            continue
        count = max(4, round(size * (56 if height < 2 else 34)))
        places = random.uniform(low + 0.1, high - 0.08, (count, 3))
        places[:, axis] = (high if side > 0 else low)[axis] - side * random.uniform(0.02, 0.1, count)
        facing = np.zeros((count, 3))
        facing[:, axis] = side * 2.6
        leaf_cards(places, facing, 0.34, (146, 184, 100), random.uniform(0.6, 1.05, count))
        spots = mesh.pieces[-1]["positions"]
        np.clip(spots, low - 0.09, high + 0.09, out=spots)
    if collide:
        plan.hidden((x0, y, z0), (x1, y + height, z1), GRASS)


def water(x0, z0, x1, z1, y, step=0.5, material="water"):
    """Surface with small waves in its normals. The game lets it move."""
    x, z = np.arange(x0, x1 + 0.001, (x1 - x0) / max(1, round((x1 - x0) / step))), np.arange(z0, z1 + 0.001, (z1 - z0) / max(1, round((z1 - z0) / step)))
    grid = np.stack(np.meshgrid(x, [y], z, indexing="ij"), -1).reshape(-1, 3)
    p, q = grid[:, 0], grid[:, 2]
    # Wide meshes far away stay flat, their few corners would only show a pattern.
    calm = 1.0 if step < 3 else 0.0
    slope_x = 0.05 * np.cos(p * 2.1 + q * 0.9) + 0.035 * np.cos(p * 4.7 - q * 3.1)
    slope_z = 0.05 * np.cos(q * 2.4 - p * 0.7) + 0.035 * np.sin(q * 5.1 + p * 2.6)
    mesh.add(material, grid, np.stack([slope_x * calm, np.ones_like(p), slope_z * calm], 1), quads(np.arange(len(grid)).reshape(len(x), len(z))))


def cloth(corners, tint, second=None, sag=0.25, wide=9, deep=7, stripes=6):
    """Cloth between four corners that hangs down in the middle, on request with stripes."""
    a, b, c, d = (np.array(p, dtype=float) for p in corners)
    u, v = np.meshgrid(np.linspace(0, 1, stripes * 2 + 1 if second else wide), np.linspace(0, 1, deep), indexing="ij")
    points = (a * ((1 - u) * (1 - v))[..., None] + b * (u * (1 - v))[..., None] + c * (u * v)[..., None] + d * ((1 - u) * v)[..., None])
    points[..., 1] -= sag * (4 * u * (1 - u)) ** 0.8 * (0.55 + 0.45 * 4 * v * (1 - v)) + 0.02 * np.sin(u * 17 + v * 9)
    across, along = np.gradient(points, axis=0), np.gradient(points, axis=1)
    normals = np.cross(along, across)
    normals /= np.linalg.norm(normals, axis=2, keepdims=True)
    # One side for the whole cloth, also if it hangs upright
    normals *= -1 if normals[..., 1].mean() < 0 else 1
    if second is None:
        mesh.add("cloth", points.reshape(-1, 3), normals.reshape(-1, 3), quads(np.arange(u.size).reshape(u.shape)), tint)
        return
    for i in range(u.shape[0] - 1):
        mesh.add("cloth", points[i:i + 2].reshape(-1, 3), normals[i:i + 2].reshape(-1, 3), quads(np.arange(2 * deep).reshape(2, deep)), (tint, second)[i % 2])


def parasol(plan, x, z, y=0.0, tint=(214, 74, 58), second=(236, 228, 208), radius=1.45, height=2.35):
    """Sunshade with a stone foot. The canopy also stops shots, as it can be touched."""
    mesh.box((x - 0.24, y, z - 0.24), (x + 0.24, y + 0.09, z + 0.24), kit.CONCRETE, (214, 210, 202), 0.02)
    mesh.rod((x, y, z), (x, y + height + 0.18, z), 0.024, kit.METAL, (214, 214, 208), 8)
    sides = 8
    for i in range(sides):
        a, b = (2 * math.pi * (k + 0.5) / sides for k in (i, i + 1))
        p, q = (np.array((x + math.cos(t) * radius, y + height - 0.12, z + math.sin(t) * radius)) for t in (a, b))
        top = np.array((x, y + height + 0.12, z))
        normal = unit(np.cross(q - p, top - p))
        normal = normal if normal[1] > 0 else -normal
        mesh.add("cloth", [p, q, top], [normal] * 3, [[0, 1, 2]], (tint, second)[i % 2])
        mesh.add("cloth", [p, q, q - (0, 0.14, 0), p - (0, 0.14, 0)], [unit((normal[0], 0.1, normal[2]))] * 4, [[0, 1, 2], [0, 2, 3]], (tint, second)[i % 2])
    plan.hidden((x - 0.14, y, z - 0.14), (x + 0.14, y + height, z + 0.14), "round")
    plan.hidden((x - radius * 0.9, y + height - 0.26, z - radius * 0.9), (x + radius * 0.9, y + height + 0.1, z + radius * 0.9), "canopy")


def bench(plan, x, z, yaw=0, y=0.0, length=1.8, tint=TIMBER):
    """Fixed wooden bench without a back on concrete feet. yaw 0: along x."""
    half = (length / 2, 0.22) if yaw % 180 == 0 else (0.22, length / 2)
    for s in (-0.36, 0.36):
        cx, cz = (x + s * length, z) if yaw % 180 == 0 else (x, z + s * length)
        mesh.box((cx - 0.14, y, cz - 0.14), (cx + 0.14, y + 0.38, cz + 0.14), kit.CONCRETE, (222, 218, 210), 0.015)
    for i in range(4):
        o = -0.165 + i * 0.11
        low, high = ((x - half[0], z + o - 0.047), (x + half[0], z + o + 0.047)) if yaw % 180 == 0 else ((x + o - 0.047, z - half[1]), (x + o + 0.047, z + half[1]))
        mesh.box((low[0], y + 0.38, low[1]), (high[0], y + 0.43, high[1]), kit.WOOD, kit.shade(tint, random.uniform(0.88, 1.05)), 0.008)
    plan.hidden((x - half[0], y, z - half[1]), (x + half[0], y + 0.43, z + half[1]), "bench")


def gabled(x0, z0, x1, z1, y, eaves, ridge, wall, tint, roof=ROOF, roof_tint=(255, 250, 244), along="x", overhang=0.35, windows=True, step=3.0):
    """House with a pitched roof for the surroundings."""
    mesh.box((x0, y, z0), (x1, eaves, z1), wall, tint, 0, step, ("-y",))
    if along == "x":
        middle = (z0 + z1) / 2
        ends = [((x, eaves, z0), (x, eaves, z1), (x, ridge, middle), s) for x, s in ((x0, -1), (x1, 1))]
        slopes = [((x0 - overhang, z0 - overhang), (x1 + overhang, middle), -1), ((x0 - overhang, z1 + overhang), (x1 + overhang, middle), 1)]
    else:
        middle = (x0 + x1) / 2
        ends = [((x0, eaves, z), (x1, eaves, z), (middle, ridge, z), s) for z, s in ((z0, -1), (z1, 1))]
        slopes = [((x0 - overhang, z0 - overhang), (middle, z1 + overhang), -1), ((x1 + overhang, z0 - overhang), (middle, z1 + overhang), 1)]
    for a, b, c, s in ends:
        mesh.add(wall, [a, b, c], [(s, 0, 0) if along == "x" else (0, 0, s)] * 3, [[0, 1, 2]], tint)
    half = (z1 - z0) / 2 if along == "x" else (x1 - x0) / 2
    low = eaves - (ridge - eaves) / half * overhang
    for (a, b), (c, d), s in slopes:
        points = [(a, low, b), (c, low, b), (c, ridge, d), (a, ridge, d)] if along == "x" else [(a, low, b), (a, low, d), (c, ridge, d), (c, ridge, b)]
        points = np.array(points, dtype=float)
        normal = unit(np.cross(points[1] - points[0], points[3] - points[0]))
        normal = normal if normal[1] > 0 else -normal
        # Tiles above, boards below, and a rim all around
        mesh.add(roof, points + (0, 0.12, 0), [normal] * 4, [[0, 1, 2], [0, 2, 3]], roof_tint)
        mesh.add(kit.WOOD, points, [-normal] * 4, [[0, 1, 2], [0, 2, 3]], (196, 164, 132))
        for i in range(4):
            p, q = points[i], points[(i + 1) % 4]
            out = unit(np.cross(q - p, normal))
            out = out if out @ ((p + q) / 2 - points.mean(0)) > 0 else -out
            mesh.add(roof, [p, q, q + (0, 0.12, 0), p + (0, 0.12, 0)], [out] * 4, [[0, 1, 2], [0, 2, 3]], kit.shade(roof_tint, 0.7))
    if windows:
        for face in kit.around(np.array((x0, y, z0)), np.array((x1, eaves, z1))):
            count = max(1, round((face.end - face.start) / 3))
            for i in range(count):
                a = face.start + (i + 0.5) * (face.end - face.start) / count
                for level in np.arange(y + 1.0, eaves - 1.4, 2.8):
                    face.box(a - 0.55, level - 0.08, a + 0.55, level + 1.38, 0, 0.05, kit.METAL, (228, 224, 214), 0)
                    face.flat(a - 0.45, level, a + 0.45, level + 1.3, 0.055, "window", (118, 130, 138))


def hills(radius, height, tint, seed, y=-1.0, wide=70, gap=None, material=GRASS):
    """Ring of hills far away. gap: (from, to) in degrees that stays open, for example towards the sea."""
    turns = np.linspace(0, 2 * math.pi, wide + 1)
    noise = np.random.default_rng(seed)
    phase = noise.uniform(0, 6.28, 5)
    crest = height * (0.62 + 0.2 * np.sin(turns * 3 + phase[0]) + 0.13 * np.sin(turns * 7 + phase[1]) + 0.08 * np.sin(turns * 13 + phase[2]))
    if gap:
        degrees = np.degrees(turns)
        inside = np.clip(np.minimum(degrees - gap[0], gap[1] - degrees) / 14 + 0.5, 0, 1)
        crest = crest * (1 - inside) - 3 * inside
    rings = [(radius, 0.0), (radius * 1.12, 0.35), (radius * 1.3, 0.75), (radius * 1.55, 1.0)]
    points = np.array([[(math.cos(t) * r, y + c * share, math.sin(t) * r) for t, c in zip(turns, crest)] for r, share in rings])
    across, along = np.gradient(points, axis=0), np.gradient(points, axis=1)
    normals = np.cross(across, along)
    normals /= np.linalg.norm(normals, axis=2, keepdims=True)
    normals *= np.where(normals[..., 1:2] < 0, -1, 1)
    mesh.add(material, points.reshape(-1, 3), normals.reshape(-1, 3), quads(np.arange(points.shape[0] * points.shape[1]).reshape(points.shape[:2])), tint)


def arch(plan, axis, a0, a1, spring, top, d0, d1, material, tint=(255, 255, 255), pointed=0.8):
    """Fills the upper corners of a square opening, so that it becomes an arch. axis: 0 if the wall runs along x, 2 along z.

    a0..a1 is the opening along the wall, d0..d1 the thickness of the wall.
    """
    steps, half, middle = 7, (a1 - a0) / 2, (a0 + a1) / 2
    curve = [(half * (1 - math.cos(t * math.pi / 2)), spring + (top - spring) * math.sin(t * math.pi / 2) ** pointed) for t in np.linspace(0, 1, steps + 1)]
    for side in (-1, 1):
        for (p, y0), (q, y1) in zip(curve, curve[1:]):
            outline = [(middle + side * (p - half), y0), (middle + side * (q - half), y1), (middle + side * (q - half), top + 0.01), (middle + side * (p - half), top + 0.01)]
            mesh.extrude(outline, d0, d1, 2 if axis == 0 else 0, material, tint)
        reach, low = half * 0.32, spring + (top - spring) * 0.5
        p, q = (a0, a0 + reach) if side < 0 else (a1 - reach, a1)
        plan.hidden((p, low, d0) if axis == 0 else (d0, low, p), (q, top, d1) if axis == 0 else (d1, top, q), "round")


def dome(x, z, y, radius, material, tint, height=0.8, tip=True):
    profile = [(math.sin(t) * radius * height, math.cos(t) * radius) for t in np.linspace(0, math.pi / 2 - 0.05, 9)]
    mesh.lathe((x, y, z), (0, 1, 0), profile + [(radius * height + 0.01, 0.02)], material, tint, 24, False)
    if tip:
        mesh.lathe((x, y + radius * height - 0.05, z), (0, 1, 0), [(0, 0.12), (0.2, 0.16), (0.35, 0.05), (0.7, 0.03), (0.75, 0.01)], kit.METAL, (150, 128, 84), 10)
