"""Diesel forklift for 2.5 t with a crate on its fork.

Real ones of this class: 2.52 m long up to the fork, 1.15 m wide, 2.12 m high at the guard over the seat, 2.17 m at the mast, wheelbase
1.60 m, tyres 7.00-12 in front and 6.00-9 behind, fork 1.07 m long.
"""
from vehicle_kit import *  # noqa: F403

FRONT, REAR = 0.25, -1.35
BIG, SMALL = 0.335, 0.27
TAIL = -1.79
FACE = 0.735  # of the fork


def side(b, m):
    wheel(b, m, (0.475, FRONT, BIG), BIG, 0.19, 0.160, part="wheel_front_{}", style="plain", sides=30, lugs=True, rim_material="rim", bolts=6, hub="rim")
    wheel(b, m, (0.455, REAR, SMALL), SMALL, 0.16, 0.120, part="wheel_rear_{}", style="plain", sides=28, lugs=True, rim_material="rim", bolts=5, hub="rim")
    # Frame between the wheels with the step
    b.block((0.50, -0.55, 0.42), (0.10, 0.70, 0.36), m["paint"], 0.02)
    b.block((0.49, -0.13, 0.36), (0.14, 0.24, 0.035), m["steel"], 0.006)
    b.block((0.46, -0.13, 0.47), (0.04, 0.26, 0.22), m["under"], 0.01)
    for k in range(5):
        b.block((0.49, -0.22 + k * 0.045, 0.379), (0.12, 0.012, 0.006), m["steel"], 0.001)
    # Mudguard over the front wheel
    around = np.array([(-0.17, 0.52), (-0.14, 0.62), (-0.05, 0.705), (0.08, 0.735), (0.36, 0.735), (0.46, 0.715), (0.53, 0.66)])
    path = np.column_stack((np.full(len(around), 0.47), around))
    b.sweep(path, [(-0.115, -0.006), (0.095, -0.006), (0.107, 0.000), (0.107, 0.016), (0.095, 0.024), (-0.115, 0.024)], m["paint"], outward=np.repeat([[1.0, 0, 0]], len(path), 0), crease=40)
    b.block((0.40, 0.16, 0.56), (0.03, 0.62, 0.34), m["under"], 0.01)
    # Guard over the seat: strong square tubes
    bar = [(-0.028, -0.022), (-0.022, -0.028), (0.022, -0.028), (0.028, -0.022), (0.028, 0.022), (0.022, 0.028), (-0.022, 0.028), (-0.028, 0.022)]
    path = np.array([(0.500, 0.500, 0.72), (0.498, 0.480, 0.95), (0.470, 0.225, 1.95), (0.467, 0.195, 2.02), (0.464, 0.145, 2.068), (0.462, 0.08, 2.085), (0.460, -0.45, 2.092), (0.462, -0.98, 2.085), (0.464, -1.04, 2.066), (0.467, -1.085, 2.02), (0.470, -1.105, 1.95), (0.490, -1.21, 1.02)])
    b.sweep(path, bar, m["dark_paint"], outward=np.repeat([[1.0, 0, 0]], len(path), 0), crease=50)
    b.pipe([(0.505, 0.455, 1.10), (0.535, 0.43, 1.12), (0.505, 0.30, 1.62), (0.475, 0.315, 1.62)], 0.011, m["rubber"], 7)
    # Lamp at the front post
    b.block((0.555, 0.40, 1.42), (0.05, 0.03, 0.03), m["dark_paint"], 0.006)
    face = Face("y", lambda x, z: np.full_like(x, 0.47))
    round_lamp(b, m, face, (0.575, 1.42), 0.062, "glass_lamp_{}", "plastic")
    b.turned((0.575, 0.445, 1.42), [(0.02, 0.068), (-0.02, 0.066), (-0.045, 0.045), (-0.05, 0)], m["plastic"], "y", 20)
    # Lamps behind
    b.block((0.485, -1.245, 1.32), (0.075, 0.05, 0.17), m["plastic"], 0.01)
    b.block((0.485, -1.274, 1.36), (0.06, 0.02, 0.07), m["amber"], 0.008)
    b.block((0.485, -1.274, 1.28), (0.06, 0.02, 0.07), m["red"], 0.008)
    # Mast: outer and inner rail, rollers
    for x, y, high, wide in ((0.355, 0.585, 2.13, 0.045), (0.300, 0.600, 2.17, 0.040)):
        rail = [(-0.02, -0.075), (wide, -0.075), (wide, -0.055), (0.0, -0.055), (0.0, 0.055), (wide, 0.055), (wide, 0.075), (-0.02, 0.075)]
        b.sweep([(x, y, 0.10), (x, y, high)], [(-a, c) for a, c in rail], m["dark_paint"], up=(0, 1, 0), crease=30)
    b.turned((0.210, 0.555, 0), [(0.16, 0.036), (1.52, 0.036), (1.54, 0.030), (1.55, 0.022), (2.06, 0.022)], m["dark_paint"], "z", 14)
    b.turned((0.210, 0.555, 0), [(1.55, 0.0215), (1.56, 0.0217), (2.05, 0.0217)], m["chrome"], "z", 14)
    b.block((0.105, 0.625, 1.35), (0.028, 0.018, 1.45), m["steel"], 0.003)
    for k in range(30):
        b.block((0.105, 0.625, 0.66 + k * 0.047), (0.036, 0.022, 0.012), m["under"], 0)
    b.turned((0.105, 0.600, 2.06), [(-0.022, 0.0), (-0.022, 0.050), (0.022, 0.050), (0.022, 0)], m["steel"], "x", 16)
    # Cylinder that tilts the mast
    b.pipe([(0.31, -0.02, 0.60), (0.33, 0.36, 0.72)], 0.035, m["dark_paint"], 12)
    b.pipe([(0.33, 0.36, 0.72), (0.335, 0.54, 0.777)], 0.019, m["chrome"], 10)
    # Fork
    b.block((0.26, FACE - 0.022, 0.40), (0.115, 0.042, 0.62), m["dark_paint"], 0.006)
    b.objects(fork(m["steel"]), Matrix.Translation((0.26, FACE - 0.04, 0.095)))
    # Bars that hold the load, on the carriage
    for x in (0.06, 0.18, 0.30, 0.42):
        b.block((x, FACE - 0.055, 0.98), (0.022, 0.022, 0.62), m["dark_paint"], 0.003)
    b.block((0.505, FACE - 0.055, 0.86), (0.035, 0.030, 0.90), m["dark_paint"], 0.005)


def fork(material):
    """Blade of the fork, thinner towards its tip."""
    item = box((0, 0.555, 0), (0.115, 1.11, 0.042), material, 0.005, 0, 1)
    for v in item.data.vertices:
        t = max(0.0, (v.co.y - 0.1) / 1.01)
        if v.co.z > 0:
            v.co.z -= 0.026 * t
        v.co.x *= 1 - 0.35 * max(0.0, t - 0.8) / 0.2
    return item


def body(b, m):
    # Weight at the rear: cast, with round edges and room for the wheels
    r = Body(1)
    weight = RoundBox((-0.565, TAIL, 0.27), (0.565, -0.94, 1.03), 0.10)
    arch_ = np.array(arc((REAR, SMALL), 0.335, 0, 180, 18)[::-1])
    for s in (1, -1):
        rim = weight.rim("x")
        low = np.concatenate((resample([(rim[-1][0], 0.27), (REAR - 0.335, 0.27)], 0.12, False)[1:-1], arch_))
        r.panel(weight.face("x", s), clean(np.concatenate((rim, low))), m["cast"], joined=rim, fine=17)
        r.turned((0, REAR, SMALL), [(s * 0.55, 0.337), (s * 0.30, 0.337), (s * 0.299, 0)], m["dark"], "x", 18, start=0, sweep=180, bowl=True)
    for sign in (1, -1):
        rim = weight.rim("y")
        closed = np.concatenate((rim, resample([rim[-1], rim[0]], 0.13, False)[1:-1]))
        slots = [rounded([(-0.33, 0.62 + k * 0.075), (-0.33, 0.655 + k * 0.075), (0.33, 0.655 + k * 0.075), (0.33, 0.62 + k * 0.075)], 0.012, 0.12) for k in range(4)] if sign < 0 else []
        r.panel(weight.face("y", sign), closed, m["cast"], slots, joined=rim, fine=17, lip=0.05)
    r.panel(weight.face("y", -1), rounded([(-0.38, 0.58), (-0.38, 0.94), (0.38, 0.94), (0.38, 0.58)], 0.01), m["dark"], depth=0.055, lip=0, gap=0)
    top = weight.rim("z")
    r.panel(weight.face("z"), top, m["cast"], joined=top, fine=17)
    warp(r, lambda p: np.stack((p[..., 0], p[..., 1] + 0.16 * np.clip((-1.3 - p[..., 1]) / 0.49, 0, 1) * (p[..., 0] / 0.565) ** 2 + 0.05 * np.clip((-1.3 - p[..., 1]) / 0.49, 0, 1) * np.clip((0.55 - p[..., 2]) / 0.3, 0, 1) ** 2, p[..., 2]), -1))
    # Cover of the engine, the seat stands on it
    hood = RoundBox((-0.50, -1.02, 0.50), (0.50, -0.22, 1.00), 0.06)
    for axis in ("x", "y"):
        for s in (1, -1):
            rim = hood.rim(axis)
            r.panel(hood.face(axis, s), np.concatenate((rim, resample([rim[-1], rim[0]], 0.13, False)[1:-1])), m["paint"], joined=rim, fine=17)
    top = hood.rim("z")
    r.panel(hood.face("z"), top, m["paint"], joined=top, fine=17)
    for name, items in r.parts.items():
        b.parts.setdefault(name, []).extend(items)
    for s in (1, -1):
        for k in range(5):
            b.block((s * 0.502, -0.62 + k * 0.05, 0.80), (0.008, 0.022, 0.16), m["dark"], 0.002)
        letters(b, "2.5 t", (s * 0.5665, -1.52, 0.86), 0.13, m["plate"], 90 * s)
    b.turned((0, TAIL - 0.006, 0.44), [(0.02, 0.055), (0.0, 0.055), (-0.004, 0.045), (0.02, 0.042)], m["dark"], "y", 16)
    b.pipe([(0, TAIL - 0.03, 0.36), (0, TAIL - 0.03, 0.56)], 0.014, m["steel"], 8)
    b.block((0, -0.60, 0.36), (0.80, 1.1, 0.26), m["under"], 0.03)
    # Seat with raised sides
    b.block((0, -0.56, 1.045), (0.46, 0.46, 0.10), m["cloth"], 0.035, (3, 0, 0), segments=3)
    b.block((0, -0.815, 1.29), (0.44, 0.11, 0.46), m["cloth"], 0.045, (10, 0, 0), segments=3)
    for x in (-0.24, 0.24):
        b.pipe([(x, -0.72, 1.07), (x, -0.70, 1.17), (x, -0.56, 1.17), (x, -0.52, 1.07)], 0.011, m["plastic"], 6)
    # Floor, dashboard, wheel and levers
    b.block((0, 0.12, 0.575), (0.80, 0.68, 0.03), m["rubber"], 0.005)
    b.block((0, 0.435, 0.80), (0.92, 0.10, 0.46), m["paint"], 0.03, (12, 0, 0))
    b.block((0, 0.385, 1.045), (0.88, 0.20, 0.09), m["plastic"], 0.03, (14, 0, 0))
    b.block((0.0, 0.32, 1.10), (0.24, 0.10, 0.10), m["plastic"], 0.02, (30, 0, 0))
    steering_wheel(b, m, (0, 0.13, 1.17), 0.165, 58)
    for k in range(3):
        b.pipe([(0.26 + k * 0.055, 0.33, 1.05), (0.26 + k * 0.055, 0.27, 1.26)], 0.006, m["chrome"], 6)
        b.turned((0.26 + k * 0.055, 0.268, 1.27), [(-0.025, 0.0), (-0.02, 0.014), (0.01, 0.018), (0.025, 0.0)], m["rubber"], "z", 10)
    for x in (-0.18, 0.12, 0.24):
        b.block((x, 0.33, 0.66), (0.07, 0.02, 0.09), m["rubber"], 0.006, (35, 0, 0))
    # Roof bars
    for y in np.linspace(-1.02, 0.12, 9):
        b.block((0, y, 2.093), (0.90, 0.030, 0.034), m["dark_paint"], 0.006)
    b.block((0, 0.255, 1.86), (0.92, 0.045, 0.045), m["dark_paint"], 0.008, (14, 0, 0))
    b.block((0, -1.165, 1.44), (0.94, 0.045, 0.045), m["dark_paint"], 0.008)
    # Warning lamp
    b.turned((-0.30, -0.86, 2.11), [(0, 0.055), (0.03, 0.055), (0.035, 0.046)], m["plastic"], "z", 16)
    b.turned((-0.30, -0.86, 2.11), [(0.035, 0.046), (0.105, 0.042), (0.125, 0.030), (0.130, 0)], m["amber"], "z", 16)
    # Gas pipe up at the rear post
    b.pipe([(-0.40, -1.25, 0.95), (-0.40, -1.27, 1.10), (-0.42, -1.21, 1.75), (-0.42, -1.24, 1.84)], 0.025, m["steel"], 10)
    # Mast: beams
    b.block((0, 0.545, 2.10), (0.72, 0.045, 0.08), m["dark_paint"], 0.006)
    b.block((0, 0.600, 2.135), (0.60, 0.10, 0.06), m["dark_paint"], 0.006)
    b.block((0, 0.520, 1.12), (0.72, 0.035, 0.12), m["dark_paint"], 0.006)
    b.block((0, 0.545, 0.20), (0.72, 0.045, 0.14), m["dark_paint"], 0.006)
    b.pipe([(-0.42, FRONT, BIG), (0.42, FRONT, BIG)], 0.075, m["under"], 12)
    b.pipe([(-0.40, REAR, SMALL), (0.40, REAR, SMALL)], 0.05, m["under"], 10)
    # Carriage
    for z in (0.20, 0.60):
        b.block((0, FACE - 0.062, z), (1.05, 0.036, 0.11), m["dark_paint"], 0.006)
    for x in (-0.23, 0.23):
        b.block((x, FACE - 0.095, 0.40), (0.05, 0.04, 0.50), m["dark_paint"], 0.004)
    b.block((0, FACE - 0.055, 1.30), (1.045, 0.032, 0.035), m["dark_paint"], 0.005)
    # Hoses
    for x in (-0.06, -0.03):
        b.pipe([(x, 0.60, 0.55), (x, 0.605, 1.95), (x, 0.58, 2.05), (x, 0.545, 1.95), (x, 0.545, 1.1)], 0.009, m["rubber"], 6)
    load(b, m)


def load(b, m):
    """Pallet and a crate for machine parts on it."""
    near, z = FACE + 0.01, 0.045
    far = near + 0.80
    middle = (near + far) / 2
    for x in (-0.50, 0, 0.50):
        b.block((x, middle, z + 0.011), (0.10, 0.80, 0.022), m["planks"], 0.002)
        for y in (near + 0.05, middle, far - 0.05):
            b.block((x, y, z + 0.066), (0.10, 0.10, 0.088), m["planks"], 0.003)
    for k in range(5):
        b.block((0, near + 0.05 + k * 0.175, z + 0.121), (1.16, 0.10, 0.022), m["planks"], 0.002)
    low, high = z + 0.133, z + 0.133 + 0.86
    wide, deep = 1.02, 0.74
    count = 6
    tall = (high - low) / count
    for s in (1, -1):
        for k in range(count):
            h = low + tall * (k + 0.5)
            b.block((s * (wide / 2 - 0.012), middle, h), (0.022, deep, tall - 0.006), m["planks"], 0.002)
            b.block((0, middle + s * (deep / 2 - 0.012), h), (wide - 0.05, 0.022, tall - 0.006), m["planks_x"], 0.002)
        for x in (-wide / 2 + 0.06, wide / 2 - 0.06):
            b.block((x, middle + s * (deep / 2 + 0.010), (low + high) / 2), (0.09, 0.022, high - low), m["planks_z"], 0.002)
        for y in (-deep / 2 + 0.05, deep / 2 - 0.05):
            b.block((s * (wide / 2 + 0.010), middle + y, (low + high) / 2), (0.022, 0.09, high - low), m["planks_z"], 0.002)
        b.block((0, middle + s * (deep / 2 + 0.010), (low + high) / 2), (0.09, 0.020, 1.08), m["planks_z"], 0.002, (0, s * 42, 0))
    for k in range(5):
        b.block((0, middle - deep / 2 + (k + 0.5) * deep / 5, high + 0.012), (wide + 0.03, deep / 5 - 0.006, 0.024), m["planks_x"], 0.002)
    # Steel bands
    for x in (-0.30, 0.30):
        b.block((x, middle, (low + high) / 2 + 0.012), (0.022, deep + 0.050, high - low + 0.030), m["steel"], 0.002)
    letters(b, "PUMPE 3", (0.0, middle + deep / 2 + 0.0005, high - 0.13), 0.085, m["ink"], 180)
    letters(b, "PUMPE 3", (wide / 2 + 0.0005, middle, high - 0.13), 0.085, m["ink"], 90)


PAINT = {"color": (0.52, 0.31, 0.025), "roughness": 0.48, "dirt": 0.9, "fade": 0.25, "rust": 0.7, "low": 0.3, "high": 1.2}


def forklift(paint=None):
    m = materials(paint or PAINT, rust=0.45)
    m["cast"] = skin("cast", (0.055, 0.057, 0.06), 0.62, dirt=0.9, rust=0.45, bump=0.001, bump_scale=120, low=0.25, high=1.0)
    m["dark_paint"] = skin("dark_paint", (0.032, 0.033, 0.035), 0.5, 0.1, dirt=0.7, rust=0.5, low=0.1, high=1.2)
    m["rim"] = skin("rim", (0.42, 0.40, 0.37), 0.55, 0.1, dirt=1.0, rust=0.55, low=0.0, high=0.7)
    for name, way in (("planks", None), ("planks_x", "x"), ("planks_z", "x")):
        m[name] = skin(name, (0.36, 0.26, 0.15), 0.85, grain=0.7, dirt=0.25, bump=0.0015, planks=way)
    b = Body(1)
    b.mirror(side, m)
    body(b, m)
    return b


if __name__ == "__main__":
    main_(forklift, "forklift", target=(0, 0, 0.95), distance=9.0)
