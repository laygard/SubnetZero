"""Everything that grows: trees with limbs and twigs, bushes, blades of grass, and simple trees for the distance.

Leaves are small pictures of twigs (see leaf_sheet.py). They start at a branch and follow it, so a crown gets its shape from the
wood below it. Their normals point away from the middle of the crown, which makes its light soft and its inside dark.

The game lets leaves and blades move a little in the wind: pictures of leaves more towards their tips, "fronds" as far as the
second texture coordinate says, 0 at the root and 1 at the tip.
"""
import math

import numpy as np

import map_kit as kit
from geometry import linear, quads, unit
from leaf_sheet import window
from map_kit import mesh

BARK = (128, 102, 78)
BARE = "base:bark"
PALE = 0.24  # how far the green of the maps is moved towards grey
WILD = 0.3  # how uneven the outline of a crown is


def own_numbers(x, z, more=0):
    """Every plant has its own numbers, so that a change to one leaves all others as they are."""
    return np.random.default_rng([round(abs(x) * 100), round(abs(z) * 100), (x > 0) * 2 + (z > 0), more])


def rows(values):
    return values / np.maximum(np.linalg.norm(values, axis=-1, keepdims=True), 1e-6)


def colored(material, positions, normals, faces, tints, uv=None):
    mesh.add(material, positions, normals, faces, uv=uv)
    mesh.pieces[-1]["tint"] = linear(np.clip(tints, 0, 255))


# ---------- Leaves ----------

def sprays(starts, ways, sizes, kind, tint, light, middle, rng, wide=1.0, up=0.25, lowest=None, soft=1.0):
    """Pictures of twigs that start at a branch and point in a direction.

    light: brightness of each one. middle: middle of the crown, one or one for each twig. lowest: no leaf hangs below this height.
    """
    count = len(starts)
    if count == 0:
        return
    ways = rows(np.asarray(ways, dtype=float))
    out = rows(starts - middle)
    # The flat side of a twig looks away from the crown, but never exactly.
    face = rows(out + (0, 0.35, 0) + rng.normal(0, 0.55, (count, 3)))
    side = rows(np.cross(ways, face))
    length, half = sizes[:, None], (sizes * wide * rng.uniform(0.8, 1.1, count) / 2)[:, None]
    ends = starts + ways * length - np.array((0, 1, 0)) * length * rng.uniform(0.0, 0.16, count)[:, None]
    corners = np.stack([starts - side * half, starts + side * half, ends + side * half, ends - side * half], 1)
    if lowest is not None:
        shift = np.maximum(lowest - corners[..., 1].min(1), 0)
        corners[..., 1] += shift[:, None]
    u0, v0, u1, v1 = window(kind)
    uv = np.tile([(u0, v1), (u1, v1), (u1, v0), (u0, v0)], (count, 1))
    flip = rng.random(count) < 0.5
    uv = uv.reshape(count, 4, 2)
    uv[flip, :, 0] = u0 + u1 - uv[flip, :, 0]
    normals = rows(rows(corners - np.asarray(middle).reshape(-1, 1, 3) if np.ndim(middle) > 1 else corners - middle) * soft + (0, up, 0) + rng.normal(0, 0.1, (count, 1, 3)))
    # Old leaves are darker and bluer, young ones at the tips light and yellow.
    tint = np.array(tint, dtype=float)
    tint = (tint + (tint.mean() - tint) * PALE) * 0.94
    # Neighbours have nearly the same shade, it changes slowly from one side of the crown to the other.
    drift = kit.soft_noise(ends, max(float(np.mean(sizes)) * 2.5, 0.8), 61)[:, None]
    tone = tint * light[:, None] * (1 + 0.07 * drift) + (drift * 0.7 + rng.normal(0, 0.3, (count, 1))) * (6, 1, -4) * light[:, None]
    tints = np.stack([tone * 0.88, tone * 0.88, tone * (1.1, 1.08, 1.03), tone * (1.1, 1.08, 1.03)], 1)
    first = np.arange(count) * 4
    faces = np.concatenate([np.stack([first, first + 1, first + 2], 1), np.stack([first, first + 2, first + 3], 1)])
    colored("leaves", corners.reshape(-1, 3), normals.reshape(-1, 3), faces, tints.reshape(-1, 3), uv.reshape(-1, 2))


# ---------- Wood ----------

def limb(points, radii, sides, tint, material=BARE, ridges=0.0, seed=0.0, flare=0.0):
    """Branch that becomes thinner. ridges: depth of the bark, flare: how far roots stand out at its lower end."""
    points, radii = np.asarray(points, dtype=float), np.asarray(radii, dtype=float)
    ways = rows(np.gradient(points, axis=0))
    side = np.cross(ways[0], (0, 0, 1) if abs(ways[0][2]) < 0.9 else (1, 0, 0))
    turn = np.linspace(0, 2 * math.pi, sides, endpoint=False)
    along = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(points, axis=0), axis=1))])
    grid, normals, tones = [], [], []
    for point, way, radius, far in zip(points, ways, radii, along):
        side = unit(side - way * (side @ way))
        ring = np.cos(turn)[:, None] * side + np.sin(turn)[:, None] * np.cross(way, side)
        bark = np.sin(turn * 5 + seed + 0.8 * math.sin(far * 2.3)) * 0.6 + np.sin(turn * 3 - seed + far * 0.9) * 0.4
        root = flare * math.exp(-far / 0.26) * (0.5 + 0.5 * np.sin(turn * 4 + seed))
        grid.append(point + ring * (radius * (1 + ridges * bark) + root)[:, None])
        normals.append(rows(ring + way * (flare * math.exp(-far / 0.26) / 0.26)))
        tones.append(np.array(tint)[None] * ((0.9 + 0.16 * bark * (ridges > 0)) * (1 - 0.3 * math.exp(-far / 0.3) * (flare > 0)))[:, None])
    index = np.arange(len(points) * sides).reshape(-1, sides)
    colored(material, np.concatenate(grid), np.concatenate(normals), quads(np.concatenate([index, index[:, :1]], 1)), np.concatenate(tones))


def bent(start, way, length, parts, rng, lift=0.0, wild=0.12):
    """Line of a branch that turns towards the light."""
    points, way = [np.asarray(start, dtype=float)], unit(way)
    for _ in range(parts):
        way = unit(way + rng.normal(0, wild, 3) + (0, lift, 0))
        points.append(points[-1] + way * length / parts)
    return np.array(points)


# ---------- Trees ----------

def outline(way, seed, wild):
    """How far a crown reaches in a direction, about 0.6 to 1.25: large lobes and deep gaps."""
    a, b, c = way[..., 0], way[..., 1], way[..., 2]
    return 1 + wild * (0.55 * np.sin(2.6 * a + seed) * np.cos(2.2 * c - seed) + 0.5 * np.sin(4.4 * b + 2 * seed + 2.2 * a) + 0.35 * np.sin(6.8 * c + 5.3 * a + 3 * seed))


def tree(x, z, y=0.0, height=6.5, radius=2.4, tint=(150, 186, 104), trunk=0.17, leaves=1100, plan=None, bark=BARK, size=0.62, kind="broad"):
    """Broad-leaved tree: a trunk with roots, limbs that leave it on all sides, branches on the limbs and twigs with leaves on those.

    leaves: number of leaf pictures, size: their size in meters. With a plan the trunk stops players and shots.
    kind: picture of its leaves, "broad" or "small".
    """
    rng = own_numbers(x, z)
    seed, detail = rng.uniform(0, 6.28), leaves >= 500
    wide = max(trunk, 0.25)
    lean = rng.uniform(-0.3, 0.3, 2)
    fork = min(max(3.1, height - radius * 1.9), height * 0.62)
    middle = np.array((x + lean[0], y + (fork + 0.35 + height) / 2, z + lean[1]))
    reach = np.array((radius, (height - fork - 0.35) / 2 * 1.04, radius))
    # The trunk stays straight as high as somebody can touch it, then it goes on through the crown.
    steps = np.array((0.0, 0.12, 0.3, 0.6, 1.2, 2.2) if detail else (0.0, 0.2, 1.4))
    upper = np.linspace(fork, height * 0.86, 5 if detail else 3)
    levels = np.concatenate([steps[steps < fork - 0.3], upper])
    share = np.clip((levels - 2.4) / max(height - 2.4, 1), 0, 1)
    wander = 0.09 * radius * np.sin(levels[:, None] * (1.1, 0.8) + (seed, seed * 2)) * (share > 0)[:, None] * np.minimum(share * 4, 1)[:, None]
    stem = np.stack([x + lean[0] * share + wander[:, 0], y - 0.06 + levels, z + lean[1] * share + wander[:, 1]], 1)
    thick = trunk * (1.0 - 0.24 * np.clip(levels / fork, 0, 1)) * np.where(levels > fork, np.clip(1 - (levels - fork) / (height * 0.95 - fork), 0.12, 1) ** 0.8, 1)
    limb(stem, thick, 26 if detail else 11, bark, ridges=0.07, seed=seed, flare=min(trunk * 0.95, wide + 0.12 - trunk * 1.08))

    def at(level):
        return np.array([np.interp(level, levels, stem[:, i]) for i in range(3)])

    starts, ways, inside = [], [], []

    def twigs(points, first, every):
        """Notes where leaves sit along a branch: alternately on both sides, and at its end."""
        way = rows(np.gradient(points, axis=0))
        for t in np.arange(first, 1.001, every):
            place = t * (len(points) - 1)
            k = min(int(place), len(points) - 2)
            p, w = points[k] + (points[k + 1] - points[k]) * (place - k), way[k]
            turn = unit(np.cross(w, rng.normal(size=3)))
            starts.append(p)
            ways.append(w * (1.0 if t > 0.93 else rng.uniform(0.35, 0.8)) + turn * (0.25 if t > 0.93 else rng.uniform(0.5, 1.0)) + (0, 0.12, 0))
            inside.append(t)

    def inside_crown(points):
        """Shortens a branch at the outline of the crown and keeps it above the heads."""
        for _ in range(6):
            offset = points - middle
            if (np.linalg.norm(offset / reach, axis=1) / outline(rows(offset), seed, WILD)).max() < 0.95:
                break
            points = points[0] + (points - points[0]) * 0.86
        points[1:, 1] = np.maximum(points[1:, 1], y + 3.3)
        return points

    count = max(6, round(radius * 4.2)) if detail else 7
    turn = rng.uniform(0, 6.28)
    for i in range(count):
        level = fork + (height * 0.82 - fork) * ((i + 0.3) / count) ** 1.15
        turn += 2.4 + rng.uniform(-0.35, 0.35)
        # The lower limbs reach far out, the upper ones go up.
        high = (level - fork) / max(height * 0.86 - fork, 0.1)
        rise = 0.38 + 0.9 * high + rng.uniform(-0.12, 0.2)
        way = np.array((math.cos(turn), rise, math.sin(turn)))
        length = radius * (1.4 - 0.55 * high) * rng.uniform(0.75, 1.12)
        root = at(level)
        points = inside_crown(bent(root, way, length, 5 if detail else 3, rng, 0.05))
        strong = trunk * (0.5 - 0.2 * high)
        limb(points, np.linspace(strong, strong * 0.28, len(points)), 9 if detail else 5, kit.shade(bark, 0.94))
        twigs(points, 0.42, 0.14)
        for k in range(8 if detail else 4):
            t = 0.28 + 0.7 * (k + rng.uniform(0, 0.6)) / (8 if detail else 4)
            place = t * (len(points) - 1)
            j = min(int(place), len(points) - 2)
            start, along = points[j] + (points[j + 1] - points[j]) * (place - j), unit(points[j + 1] - points[j])
            across = unit(np.cross(along, (0, 1, 0))) * (1 if k % 2 else -1)
            branch = inside_crown(bent(start, along * 0.75 + across * rng.uniform(0.6, 1.1) + (0, rng.uniform(-0.1, 0.5), 0), length * rng.uniform(0.34, 0.6) * (1.2 - 0.5 * t), 3 if detail else 2, rng, 0.04, 0.16))
            limb(branch, np.linspace(strong * 0.36, strong * 0.1, len(branch)), 4 if detail else 3, kit.shade(bark, 0.86))
            twigs(branch, 0.22, 0.13)
            # The finest twigs are only places for leaves, nobody would see their wood.
            for end in branch[1:]:
                for _ in range(2):
                    fine = inside_crown(np.array([end, end + unit(end - middle + rng.normal(0, 0.9, 3)) * radius * rng.uniform(0.1, 0.24)]))
                    twigs(fine, 0.5, 0.5)
    starts, ways, inside = np.array(starts), np.array(ways), np.array(inside)
    # Twigs at the ends carry most of the leaves, some limbs are nearly bare.
    offset = starts - middle
    deep = np.clip(np.linalg.norm(offset / reach, axis=1) / outline(rows(offset), seed, WILD), 0, 1.1)
    # Many small pictures at the edge, few inside, and holes through which one sees the sky
    leaves, size = round(leaves * (2.3 if detail else 2.0)), size * 0.68
    hole = kit.soft_noise(starts + seed, radius * 0.42, 62)
    chance = (0.05 + np.clip(deep, 0, 1) ** 3.2) * (0.5 + 0.5 * inside) * np.where(hole < -0.26, 0.02, 1)
    pick = rng.choice(len(starts), leaves, p=chance / chance.sum())
    spread = 0.13 * radius / 2.4 if detail else 0.07 * radius
    places = starts[pick] + rng.normal(0, spread, (leaves, 3))
    way = ways[pick] + rng.normal(0, 0.34, (leaves, 3)) + rows(offset[pick]) * 0.55
    deep = deep[pick]
    below = (offset[pick][:, 1] / reach[1]) * 0.5 + 0.5
    light = (0.46 + 0.52 * np.clip(deep, 0, 1) ** 1.7) * (0.76 + 0.24 * np.clip(below, 0, 1)) * rng.uniform(0.95, 1.05, leaves)
    sprays(places, way, size * rng.uniform(1.0, 1.5, leaves) * (1.25 - 0.4 * np.clip(deep, 0, 1)), kind, tint, light, middle - (0, reach[1] * 0.35, 0), rng, 0.95, lowest=y + 2.9)
    if plan is not None:
        # A little wider than the trunk, so that bots do not get caught on it
        plan.hidden((x - wide, y - 0.05, z - wide), (x + wide, y + 3.2, z + wide), "round")


def conifer(x, z, y=0.0, height=9.0, radius=2.4, tint=(112, 146, 98), leaves=340, bark=(112, 88, 70)):
    """Spruce: a straight trunk and tiers of branches that hang, longer the lower they are."""
    rng = own_numbers(x, z, 1)
    limb([(x, y - 0.1, z), (x, y + 0.5, z), (x, y + height * 0.96, z)], (height * 0.026, height * 0.021, 0.012), 7, bark, ridges=0.06, seed=x, flare=0.08)
    tiers = max(6, round(height * 1.15))
    share = (np.arange(leaves) + rng.uniform(0, 1, leaves)) / leaves
    tier = np.clip((np.round(share ** 0.72 * tiers) + rng.uniform(-0.38, 0.38, leaves)) / tiers, 0, 1)
    turn = np.arange(leaves) * 2.39996 + rng.uniform(-0.3, 0.3, leaves)
    long = radius * (1.06 - tier) ** 0.85 * rng.uniform(0.72, 1.12, leaves) * (0.9 + 0.16 * np.sin(turn * 2 + x))
    out = np.stack([np.cos(turn), np.zeros(leaves), np.sin(turn)], 1)
    # Two pictures on each long branch, one close to the trunk and one at the end
    second = rng.random(leaves) < 0.5
    starts = np.array((x, y, z)) + out * (long * np.where(second, 0.42, 0.02))[:, None] + np.stack([np.zeros(leaves), height * (0.13 + 0.85 * tier) - long * np.where(second, 0.2, 0.0), np.zeros(leaves)], 1)
    ways = out + np.stack([np.zeros(leaves), 0.55 * tier - 0.38 + rng.normal(0, 0.07, leaves), np.zeros(leaves)], 1)
    light = (0.62 + 0.42 * second) * (0.72 + 0.34 * tier) * rng.uniform(0.86, 1.1, leaves)
    middle = np.stack([np.full(leaves, x), starts[:, 1] - 0.5, np.full(leaves, z)], 1)
    sprays(starts, ways, np.maximum(long * 0.82, 0.45), "needle", tint, light, middle, rng, 1.05, up=0.7)


def bush(x, z, y=0.0, radius=0.8, height=1.1, tint=(132, 164, 92), leaves=60, size=0.5, kind="bush", bark=(116, 94, 74)):
    """Wild bush: many thin stems from one place, with leaves along them."""
    rng = own_numbers(x, z, 2)
    starts, ways, share = [], [], []
    count = max(5, round(radius * 9))
    for i in range(count):
        turn, out = i * 2.4 + rng.uniform(-0.3, 0.3), rng.uniform(0.15, 1.0)
        foot = np.array((x + math.cos(turn) * 0.1 * radius, y - 0.03, z + math.sin(turn) * 0.1 * radius))
        way = np.array((math.cos(turn) * out * radius, height * rng.uniform(0.6, 0.95) * (1.15 - 0.45 * out), math.sin(turn) * out * radius))
        points = bent(foot, way, np.linalg.norm(way) * 0.86, 3, rng, 0.02, 0.1)
        limb(points, (0.017, 0.013, 0.009, 0.004), 3, bark)
        for t in np.linspace(0.18, 1, 6):
            k = min(int(t * 3), 2)
            starts.append(points[k] + (points[k + 1] - points[k]) * (t * 3 - k))
            ways.append(unit(way) + rng.normal(0, 0.5, 3))
            share.append(t)
    pick = rng.integers(0, len(starts), leaves)
    starts, ways, share = np.array(starts)[pick], np.array(ways)[pick], np.array(share)[pick]
    light = (0.5 + 0.52 * share) * rng.uniform(0.84, 1.12, leaves)
    sprays(starts, ways, size * rng.uniform(0.75, 1.25, leaves), kind, tint, light, np.array((x, y - 0.1, z)), rng, 0.95, lowest=y - 0.04)


# ---------- Grass ----------

def tuft(place, size, tint, random):
    """A few blades of grass. Every blade is narrow, bends over and has its own shade, one or two are dry."""
    points, normals, faces, tints, sway = [], [], [], [], []
    for i in range(int(random.integers(6, 11))):
        turn, lean = random.uniform(0, 6.28), random.uniform(0.15, 0.8)
        long = size * random.uniform(0.6, 1.0)
        out = np.array((math.cos(turn), 0, math.sin(turn)))
        # Blades turn their flat side anywhere, not all to the middle.
        twist = turn + random.uniform(-0.9, 0.9)
        side = np.array((-math.sin(twist), 0, math.cos(twist))) * min(size * 0.034, 0.014)
        root = np.array(place) + out * size * random.uniform(0.02, 0.1)
        middle = root + out * long * lean * 0.28 + (0, long * 0.62, 0)
        tip = root + out * long * lean * 0.85 + (0, long * (1.04 - 0.42 * lean), 0)
        start = len(points)
        points += [root - side, root + side, middle + side * 0.75, middle - side * 0.75, tip]
        normals += [unit(out * 0.35 + (0, 1, 0))] * 5
        faces += [[start, start + 1, start + 2], [start, start + 2, start + 3], [start + 3, start + 2, start + 4]]
        dry = random.random() < 0.16
        tone = np.array((178, 160, 104) if dry else tint) * random.uniform(0.72, 1.1)
        tints += [tone * 0.5, tone * 0.5, tone, tone, np.minimum(tone * (1.2, 1.12, 0.95), 255)]
        phase = random.uniform(0, 1)
        sway += [(phase, 0), (phase, 0), (phase, 0.45), (phase, 0.45), (phase, 1)]
    colored("fronds", points, normals, faces, np.array(tints), sway)


# ---------- Far away ----------

# Trees that are pictures: (x, y, z, size, conifer, tint). map_plan.py writes them into the file of the map.
FOREST = []


def land():
    """Height of the land around the map, as a function of x and z."""
    from scipy.interpolate import LinearNDInterpolator
    widest = max((p for p in mesh.pieces if p["material"] == "far"), key=lambda p: len(p["positions"]))["positions"]
    return LinearNDInterpolator(widest[:, [0, 2]], widest[:, 1], -1000)


def far_trees(places, tints, random, conifer=0.0, sides=6, twigs=16, airy=False):
    """Trees on slopes that are far away: (x, y, z, size). They are pictures of real trees, see FarTrees.cs. airy: made of triangles."""
    if airy:
        return modelled_trees(places, tints, random, conifer, sides, twigs, airy)
    # The numbers are drawn as before, so that everything else on a map stays where it is.
    first = len(mesh.pieces)
    modelled_trees(places, tints, random, conifer, sides, twigs)
    del mesh.pieces[first:]
    ground = land()
    for x, y, z, size in places:
        own = own_numbers(x, z, 9)
        needles = own.random() < conifer
        FOREST.append((x, y - 0.1, z, size * 1.2, needles, tuple(tints[int(own.integers(0, len(tints)))])))
        # Most of them stand in groves, younger ones around an old one.
        for _ in range(int(own.integers(0, 4))):
            turn, away = own.uniform(0, 2 * math.pi), size * own.uniform(0.5, 1.4)
            a, b = x + math.cos(turn) * away, z + math.sin(turn) * away
            level = ground(a, b)
            # Not on a cliff, and not on a roof
            if abs(level - y) < away * 0.8:
                FOREST.append((a, level - 0.1, b, size * own.uniform(0.65, 1.1), needles, tuple(tints[int(own.integers(0, len(tints)))])))


def modelled_trees(places, tints, random, conifer=0.0, sides=6, twigs=16, airy=False):
    """airy: only a trunk and twigs, no body. Many simple trees for slopes that are far away: (x, y, z, size). A rough dark body, and twigs that break up its outline."""
    for x, y, z, size in places:
        tone = np.array(tints[int(random.integers(0, len(tints)))]) * random.uniform(0.82, 1.1)
        pointed = random.random() < conifer
        profile = [(0.12, 0.05), (0.16, 0.26), (0.58, 0.1), (0.56, 0.2), (0.98, 0.06), (0.96, 0.12), (1.4, 0.01)] if pointed else [(0.0, 0.035), (0.3, 0.05), (0.44, 0.22), (0.7, 0.31), (0.94, 0.2), (1.04, 0.02)]
        if twigs < 10 and not pointed:
            del profile[-2]
        if airy:
            profile = [(0.0, 0.035), (0.42, 0.026), (0.85, 0.006)]
        turn = np.linspace(0, 2 * math.pi, sides, endpoint=False) + random.uniform(0, 1)
        phase = random.uniform(0, 6.28)
        lobes = 1 + (0.06 if pointed else 0.26) * np.sin(2 * turn + phase + np.arange(len(profile))[:, None] * 1.9)
        bump = lobes * random.uniform(0.76, 1.24, (len(profile), sides))
        up, wide = np.array(profile).T[:, :, None] * size
        points = np.stack([x + np.cos(turn) * wide * bump, y - 0.2 + up * np.where(up > 0.35 * size, random.uniform(0.92, 1.08, bump.shape), 1), z + np.sin(turn) * wide * bump], -1)
        slope = np.linspace(-0.4, 1.6, len(profile))[:, None]
        normal = np.stack([np.broadcast_to(np.cos(turn), bump.shape), np.broadcast_to(slope, bump.shape), np.broadcast_to(np.sin(turn), bump.shape)], -1)
        index = np.arange(points.shape[0] * sides).reshape(-1, sides)
        high = np.clip(up / (size * 1.2), 0, 1) * np.ones(sides)
        colors = tone * (0.38 + 0.26 * high.ravel())[:, None]
        if airy or not pointed:
            colors[:(3 if airy else 2) * sides] = np.array((92, 80, 66)) * 0.8
        colored("far", points.reshape(-1, 3), rows(normal.reshape(-1, 3)), quads(np.concatenate([index, index[:, :1]], 1)), colors)
        if not twigs:
            continue
        around, share = np.arange(twigs) * 2.39996 + phase, (np.arange(twigs) + random.uniform(0, 1, twigs)) / twigs
        out = np.stack([np.cos(around), np.zeros(twigs), np.sin(around)], 1)
        if pointed:
            starts = np.array((x, y, z)) + out * size * 0.06 + np.stack([np.zeros(twigs), size * (0.24 + 1.12 * share), np.zeros(twigs)], 1)
            ways, sizes = out + (0, -0.12, 0), size * (0.56 - 0.38 * share)
            picture, crown = "needle", np.stack([np.full(twigs, x), starts[:, 1], np.full(twigs, z)], 1)
        else:
            level = 0.33 + 0.75 * share
            wide = 0.3 * np.sin(np.pi * np.clip((level - 0.2) / 1.02, 0, 1)) + 0.02
            starts = np.array((x, y, z)) + out * (size * wide * random.uniform(0.7, 1.05, twigs))[:, None] + np.stack([np.zeros(twigs), size * level, np.zeros(twigs)], 1)
            ways, sizes = out * (1.1 - 0.9 * share)[:, None] + (0, 0.5, 0) + random.normal(0, 0.25, (twigs, 3)), size * random.uniform(0.34, 0.5, twigs)
            picture, crown = "broad", np.array((x, y + 0.6 * size, z))
        if airy:
            # The inner twigs are large and dark, they close the crown where the body was.
            deep = np.arange(twigs) % 3 == 0
            middle = np.array((x, y, z)) + (0, size * (0.75 if pointed else 0.66), 0)
            if not pointed:
                starts[deep] = middle + (starts[deep] - middle) * 0.35 - (0, 0.16 * size, 0)
                sizes = np.where(deep, size * 0.56, sizes)
            light = (0.72 + 0.34 * share) * np.where(deep, 0.6, 1.0)
            sprays(starts, ways, sizes, picture, np.minimum(tone * (1.36, 1.24, 1.3), 255), light, crown, random, 1.25, up=0.4)
            continue
        sprays(starts, ways, sizes * (1.15 if twigs < 10 else 1), picture, np.minimum(tone * (1.36, 1.24, 1.3), 255), 0.72 + 0.34 * share, crown, random, 1.25, up=0.4)
