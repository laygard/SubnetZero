"""The compact car after a fire: no glass, no plastic, no rubber. It sits on its rims, the metal is bare, rusty and warped.

What a fire leaves of a car: the paint is gone and the hot places rust within days (bright red-brown), soot stays around the openings,
the tyres leave ash and rings of thin wire, of the seats only the springs and tubes, the roof sinks in, the bonnet bends.
"""
from vehicle_compact import *  # noqa: F403
from vehicle_compact import RADIUS, compact

RIM = 0.178
DOWN = RADIUS - RIM - 0.004
GONE = {"glass", "lens", "plastic", "rubber", "amber", "red_lamp", "white_lamp", "cloth", "number_plate", "ink", "tyre", "mirror", "plate"}


def buckle(p):
    """Heat bends the thin sheets, most of all the roof."""
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    result = np.array(p, float)
    roof = np.clip((z - 1.05) / 0.25, 0, 1)
    middle_ = np.clip(1 - ((y + 0.62) / 0.85) ** 2, 0, 1) * np.clip(1 - (x / 0.62) ** 2, 0, 1)
    result[..., 2] -= roof * middle_ * (0.085 + 0.030 * np.sin(5.1 * x + 1.0) * np.sin(4.3 * y))
    result[..., 2] -= roof * 0.018 * np.clip(x, 0, 1)
    side = np.clip((np.abs(x) - 0.6) / 0.2, 0, 1) * np.clip((z - 0.3) / 0.2, 0, 1)
    result[..., 0] += np.sign(x) * side * 0.009 * (np.sin(6.3 * y + 2.0 * np.sign(x)) * np.sin(7.0 * z + 1.3 * y) - 0.6)
    front = np.clip((y - 0.95) / 0.3, 0, 1) * np.clip((z - 0.6) / 0.15, 0, 1)
    result[..., 2] += front * 0.016 * np.sin(6.0 * x + 0.8) * np.sin(5.2 * y)
    return result


def springs(b, m, x, y, z, width):
    """What is left of a seat."""
    lean = math.radians(22)

    def back(u, v):
        return (x + u, y - 0.24 - math.sin(lean) * v, z + 0.10 + math.cos(lean) * v)
    w = width / 2
    b.pipe([(x - w, y + 0.22, z + 0.10), (x - w, y - 0.24, z + 0.08), back(-w, 0.45), back(-w * 0.8, 0.56), back(w * 0.8, 0.56), back(w, 0.45), (x + w, y - 0.24, z + 0.08), (x + w, y + 0.22, z + 0.10)], 0.011, m["steel"], 6, closed=True)
    for k in range(5):
        t = 0.06 + k * 0.105
        b.pipe([back(-w, t), back(-w * 0.4, t + 0.03), back(0, t - 0.02), back(w * 0.4, t + 0.03), back(w, t)], 0.004, m["steel"], 5)
        d = y - 0.18 + k * 0.09
        b.pipe([(x - w, d, z + 0.09), (x - w * 0.4, d + 0.02, z + 0.05), (x, d - 0.01, z + 0.07), (x + w * 0.4, d + 0.02, z + 0.05), (x + w, d, z + 0.09)], 0.004, m["steel"], 5)
    for s in (-0.16, 0.16):
        b.block((x + s, y, z), (0.03, 0.46, 0.03), m["steel"], 0.004)
        b.block((x + s, y + 0.15, z - 0.03), (0.025, 0.03, 0.12), m["steel"], 0.003)
        b.block((x + s, y - 0.18, z - 0.03), (0.025, 0.03, 0.12), m["steel"], 0.003)


def wreck(paint=None):
    metal = {"fade": 0.0, "rust": 1.0, "burnt": 1.35, "bump": 0.0015, "bump_scale": 60}
    m = {name: skin(old, (0.2, 0.15, 0.12), 0.9) for name, old in (("rubber", "rubber"), ("tyre", "tyre"), ("plastic", "plastic"), ("amber", "amber"), ("red", "red_lamp"), ("white", "white_lamp"), ("cloth", "cloth"), ("plate", "number_plate"), ("ink", "ink"), ("mirror", "mirror"))}
    m |= {"glass": glass("glass"), "lens": glass("lens")}
    m["paint"] = skin("paint", (0.205, 0.090, 0.044), 0.93, 0.1, **metal)
    m["dark"] = skin("dark", (0.060, 0.034, 0.022), 0.95, burnt=0.8)
    m["under"] = skin("under", (0.050, 0.032, 0.022), 0.95, 0.1, rust=0.9, burnt=0.8)
    m["steel"] = skin("steel", (0.150, 0.085, 0.055), 0.9, 0.2, **metal)
    m["chrome"] = skin("chrome", (0.13, 0.085, 0.06), 0.85, 0.3, **metal)
    m["reflector"] = skin("reflector", (0.17, 0.13, 0.11), 0.85, 0.2, burnt=0.7)
    m["ash"] = skin("ash", (0.17, 0.165, 0.16), 1.0, bump=0.004, bump_scale=60, burnt=0.8)
    b = compact(m=m)
    for part in list(b.parts):
        kept = [item for item in b.parts[part] if item[3].name.split(".")[0] not in GONE]
        if part.startswith("glass") or not kept:
            del b.parts[part]
        else:
            b.parts[part] = kept
    warp(b, buckle)
    # The bonnet has come loose on one side.
    turn_ = np.array(Matrix.Rotation(math.radians(7.0), 3, "X") @ Matrix.Rotation(math.radians(-2.5), 3, "Y"))
    hinge = np.array((-0.6, 0.94, 0.93))
    for k, (points, faces, corner, material, uv) in enumerate(b.parts["body"]):
        low, high = points.min(0), points.max(0)
        if material is m["paint"] and high[0] - low[0] > 1.3 and low[1] > 0.85 and low[2] > 0.6:
            b.parts["body"][k] = ((points - hinge) @ turn_.T + hinge, faces, corner @ turn_.T, material, uv)
            b.parts["body"].append(((points - hinge + (0, 0, -0.012)) @ turn_.T + hinge, faces[:, ::-1], -(corner[:, ::-1] @ turn_.T), m["dark"], uv))
    # Without seats and lining the houses of the wheels are seen from inside, too.
    for points, faces, corner, material, uv in list(b.parts["body"]):
        if material is m["dark"] and np.ptp(points[:, 1]) < 0.75 and abs(points[:, 0].mean()) > 0.4 and points[:, 2].max() < 0.68:
            b.parts["body"].append((points, faces[:, ::-1], -corner[:, ::-1], material, uv))
    # Engine and what is around it, seen through the gap and the empty grille
    b.block((0.05, 1.36, 0.55), (0.52, 0.42, 0.34), m["under"], 0.03)
    b.block((0.02, 1.34, 0.745), (0.44, 0.20, 0.07), m["steel"], 0.02)
    b.turned((-0.28, 1.36, 0.60), [(-0.06, 0), (-0.06, 0.10), (0.02, 0.10), (0.02, 0)], m["steel"], "x", 16)
    b.block((0, 1.79, 0.49), (0.62, 0.045, 0.36), m["steel"], 0.006)
    for k in range(14):
        b.block((0, 1.816, 0.34 + k * 0.023), (0.56, 0.006, 0.006), m["dark"], 0)
    # Steel beams that were behind the bumpers
    for y, wide in ((1.895, 1.40), (-1.915, 1.30)):
        b.block((0, y, 0.475), (wide, 0.045, 0.105), m["steel"], 0.012)
        for s in (1, -1):
            b.block((s * 0.48, y - math.copysign(0.07, y), 0.475), (0.09, 0.12, 0.08), m["steel"], 0.006)
    # Inside: seats, column, crossbar of the dashboard
    for x in (-0.35, 0.35):
        springs(b, m, x, 0.02, 0.36, 0.44)
    springs(b, m, 0, -0.88, 0.34, 1.16)
    b.pipe([(-0.70, 0.60, 0.80), (0, 0.61, 0.78), (0.70, 0.60, 0.80)], 0.024, m["steel"], 8)
    turn = Matrix.Translation((-0.35, 0.255, 0.825)) @ Matrix.Rotation(math.radians(66), 4, "X")
    b.pipe([turn @ Vector((0.18 * math.cos(a), 0.18 * math.sin(a), 0)) for a in (2 * math.pi * k / 18 for k in range(18))], 0.006, m["steel"], 6, closed=True)
    for a in (200, 340, 90):
        b.pipe([turn @ Vector((0, 0, -0.02)), turn @ Vector((0.18 * math.cos(math.radians(a)), 0.18 * math.sin(math.radians(a)), 0))], 0.006, m["steel"], 5)
    b.pipe([turn @ Vector((0, 0, 0)), turn @ Vector((0, 0, -0.42))], 0.022, m["steel"], 8)
    b.pipe([(0, 0.18, 0.34), (0.02, 0.13, 0.56)], 0.007, m["steel"], 6)
    # Down to the rims
    for part, items in b.parts.items():
        b.parts[part] = [(points - (0, 0, DOWN), faces, corner, material, uv) for points, faces, corner, material, uv in items]
    # Ash and wire of the tyres
    for k, (x, y) in enumerate(((0.75, 1.21), (-0.75, 1.21), (0.75, -1.265), (-0.75, -1.265))):
        rough = [1 + 0.16 * math.sin(3 * a + k) + 0.10 * math.sin(7 * a + 2 * k) for a in (2 * math.pi * i / 22 for i in range(22))]
        rings = [(0.36, 0.0015), (0.27, 0.014), (0.13, 0.030), (0.0, 0.036)]
        points = [(x + r * 0.62 * q * math.cos(2 * math.pi * i / 22), y + r * 1.05 * q * math.sin(2 * math.pi * i / 22), h) for r, h in rings for i, q in enumerate(rough)]
        faces = []
        for r in range(3):
            for i in range(22):
                j = (i + 1) % 22
                faces += [(r * 22 + i, r * 22 + j, r * 22 + 22 + j), (r * 22 + i, r * 22 + 22 + j, r * 22 + 22 + i)]
        b.add(points, faces, m["ash"], crease=60)
        for i in range(3):
            tilt = 0.05 + 0.05 * i
            ring_ = [(x + math.copysign(0.05 + 0.02 * i, x) + math.sin(3 * a + i + k) * 0.02 + tilt * math.sin(a), y + 0.02 * i + (0.205 + 0.02 * i) * math.cos(a), max(0.012, 0.20 + (0.20 + 0.012 * i) * math.sin(a))) for a in (2 * math.pi * t / 26 for t in range(26))]
            b.pipe(ring_, 0.0035, m["steel"], 4, closed=True)
    return b


if __name__ == "__main__":
    main_(wreck, "wreck", target=(0, 0, 0.55))
