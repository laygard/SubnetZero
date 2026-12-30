"""Small farm tractor of the early sixties, 35 hp, without a cab.

Real ones of this class: 2.97 m long, 1.61 m wide, 1.37 m high at the steering wheel, wheelbase 1.82 m, front axle 0.52 m above the ground,
tyres 6.00-16 in front and 11-28 behind.
"""
from vehicle_kit import *  # noqa: F403

FRONT, REAR = 1.0, -0.82
SMALL, BIG = 0.36, 0.635
HOOD = RoundBox((-0.265, 0.04, 0.88), (0.265, 1.40, 1.275), 0.085)


def slim(p):
    """The bonnet gets narrower and lower towards the front."""
    t = np.clip((p[..., 1] - 0.04) / 1.36, 0, 1)
    result = np.array(p, float)
    result[..., 0] *= 1 - 0.10 * t
    result[..., 2] -= 0.050 * t * t * np.clip((p[..., 2] - 0.7) / 0.5, 0, 1)
    result[..., 1] -= 0.045 * t * (p[..., 0] / 0.26) ** 2
    return result


def side(b, m):
    wheel(b, m, (0.61, FRONT, SMALL), SMALL, 0.165, 0.212, part="wheel_front_{}", style="plain", sides=32, bolts=6, rim_material="rim", hub="rim")
    wheel(b, m, (0.635, REAR, BIG), BIG, 0.285, 0.365, part="wheel_rear_{}", style="holes", sides=40, bolts=6, lugs=True, rim_material="rim", hub="rim")
    # Mudguard: round sheet with an upright side towards the driver
    angles = np.linspace(8, 152, 20)
    ring_ = lambda r: np.array([(REAR + r * math.cos(math.radians(a)), BIG + r * math.sin(math.radians(a))) for a in angles])  # noqa: E731
    outer = ring_(0.715)
    path = np.column_stack((np.full(20, 0.62), outer))
    b.sweep(path, [(-0.17, -0.004), (0.150, -0.004), (0.160, -0.022), (0.168, -0.022), (0.160, 0.002), (0.150, 0.006), (-0.17, 0.006)], m["paint"], outward=np.repeat([[1.0, 0, 0]], 20, 0), crease=50)
    sheet_ = Face("x", lambda y, z: np.full_like(y, 0.452))
    outline = clean(np.concatenate((ring_(0.717), ring_(0.40)[::-1])))
    b.panel(sheet_, outline, m["paint"], gap=0, lip=0.004, grid=0.3)
    b.panel(Face("x", lambda y, z: np.full_like(y, 0.448), -1), outline, m["paint"], gap=0, lip=0, grid=0.3)
    # Grab rail on the mudguard
    b.pipe([(0.55, -0.62, 1.325), (0.55, -0.64, 1.42), (0.55, -0.98, 1.42), (0.55, -1.00, 1.325)], 0.010, m["paint"], 7)
    # Axles
    b.turned((0, REAR, BIG), [(0.12, 0.165), (0.17, 0.150), (0.22, 0.105), (0.46, 0.085), (0.48, 0.13), (0.53, 0.13), (0.53, 0)], m["block"], "x", 18)
    b.pipe([(0.10, FRONT, 0.470), (0.40, FRONT, 0.500), (0.52, FRONT, 0.505)], 0.036, m["block"], 8)
    b.pipe([(0.515, FRONT, 0.56), (0.525, FRONT, 0.31)], 0.030, m["block"], 12)
    b.pipe([(0.48, FRONT, SMALL), (0.60, FRONT, SMALL)], 0.028, m["block"], 10)
    b.pipe([(0.515, FRONT, 0.575), (0.45, FRONT - 0.13, 0.585), (0.30, 0.10, 0.66), (0.20, -0.02, 0.70)], 0.013, m["steel"], 8)
    # Radius rod of the front axle
    b.pipe([(0.42, FRONT - 0.02, 0.475), (0.16, 0.20, 0.44)], 0.022, m["block"], 8)
    # Lamps
    face = Face("y", lambda x, z: np.full_like(x, 1.255))
    round_lamp(b, m, face, (0.375, 1.00), 0.078, "glass_lamp_{}", "chrome")
    b.turned((0.375, 1.240, 1.00), [(0.012, 0.084), (-0.03, 0.082), (-0.075, 0.062), (-0.100, 0.03), (-0.102, 0)], m["paint"], "y", 22)
    b.pipe([(0.375, 1.20, 0.93), (0.36, 1.20, 0.885), (0.24, 1.19, 0.875)], 0.012, m["steel"], 7)
    # Footrest with ribs
    b.block((0.325, -0.18, 0.545), (0.23, 0.46, 0.018), m["steel"], 0.004)
    b.block((0.325, 0.065, 0.585), (0.23, 0.016, 0.09), m["steel"], 0.004, (-25, 0, 0))
    for k in range(7):
        b.block((0.325, -0.36 + k * 0.06, 0.557), (0.21, 0.010, 0.006), m["steel"], 0)
    b.block((0.21, -0.18, 0.51), (0.05, 0.30, 0.05), m["block"], 0.006)
    # Arms behind that carry tools, with their rods
    b.pipe([(0.20, -1.00, 0.44), (0.30, -1.30, 0.43), (0.40, -1.50, 0.43)], 0.019, m["steel"], 8)
    b.turned((0.405, -1.525, 0.43), [(-0.022, 0.018), (-0.022, 0.040), (0.022, 0.040), (0.022, 0.018)], m["steel"], "x", 14)
    b.pipe([(0.13, -1.02, 1.00), (0.25, -1.22, 1.01)], 0.022, m["block"], 8)
    b.pipe([(0.25, -1.22, 1.01), (0.31, -1.30, 0.45)], 0.014, m["steel"], 8)
    b.turned((0.275, -1.253, 0.76), [(-0.06, 0.024), (0.06, 0.024)], m["steel"], "z", 10)
    b.block((0.60, -1.505, 0.98), (0.065, 0.045, 0.085), m["plastic"], 0.008)
    b.block((0.60, -1.532, 0.98), (0.050, 0.018, 0.070), m["red"], 0.008)
    b.block((0.60, -1.465, 0.98), (0.03, 0.06, 0.03), m["steel"], 0.004)


def bonnet(b, m):
    # Bonnet with slots, open below
    for s in (1, -1):
        rim = HOOD.rim("x")
        slots = [rounded([(0.42 + k * 0.045, 1.02), (0.42 + k * 0.045, 1.15), (0.438 + k * 0.045, 1.15), (0.438 + k * 0.045, 1.02)], 0.006, 0.08) for k in range(9)]
        b.panel(HOOD.face("x", s), np.concatenate((rim, resample([rim[-1], rim[0]], 0.13, False)[1:-1])), m["paint"], slots, joined=rim, fine=15, lip=0.012)
    b.block((0, 0.70, 1.05), (0.46, 1.22, 0.32), m["dark"], 0.03)
    rim = HOOD.rim("y")
    closed = np.concatenate((rim, resample([rim[-1], rim[0]], 0.13, False)[1:-1]))
    grille = rounded([(-0.195, 0.905), (-0.195, 1.205, 0.06), (0.195, 1.205, 0.06), (0.195, 0.905)], 0.02, 0.1)
    b.panel(HOOD.face("y"), closed, m["paint"], [grille], joined=rim, fine=15, lip=0.03)
    b.panel(HOOD.face("y", -1), closed, m["paint"], joined=rim, fine=15)
    for k in range(17):
        x = -0.180 + k * 0.0225
        b.block((x, 1.382, 1.055), (0.007, 0.014, 0.30), m["chrome"] if k % 4 == 0 else m["steel"], 0.001)
    b.block((0, 1.388, 1.055), (0.030, 0.02, 0.31), m["paint"], 0.005)
    top = HOOD.rim("z")
    b.panel(HOOD.face("z"), top, m["paint"], joined=top, fine=15)
    ys = np.linspace(0.14, 1.32, 9)
    b.sweep(HOOD.face("z").points(np.stack((np.zeros(9), ys), 1)), [(-0.022, -0.004), (-0.010, 0.010), (0.010, 0.010), (0.022, -0.004)], m["paint"], crease=60)
    b.turned((0, 1.10, 1.272), [(0, 0.040), (0.018, 0.040), (0.024, 0.030), (0.024, 0)], m["steel"], "z", 16)
    b.turned((0, 0.30, 1.272), [(0, 0.034), (0.016, 0.034), (0.020, 0.024), (0.020, 0)], m["steel"], "z", 16)
    # Name plate without a name
    for s in (1, -1):
        b.block((s * 0.268, 0.96, 1.165), (0.008, 0.30, 0.035), m["chrome"], 0.003)


def middle(b, m):
    # Radiator, engine with its parts, gearbox
    b.block((0, 1.29, 0.86), (0.42, 0.10, 0.26), m["dark"], 0.01)
    b.block((0, 1.20, 0.66), (0.30, 0.46, 0.20), m["block"], 0.03, segments=2)
    b.block((0, 0.62, 0.70), (0.33, 0.82, 0.30), m["block"], 0.035, segments=2)
    b.block((0, 0.60, 0.50), (0.27, 0.72, 0.14), m["block"], 0.04, segments=2)
    b.block((0, 0.62, 0.885), (0.28, 0.76, 0.09), m["block"], 0.02)
    for k in range(4):
        b.pipe([(0.13, 0.33 + k * 0.19, 0.83), (0.215, 0.33 + k * 0.19, 0.84)], 0.022, m["steel"], 8)
        b.pipe([(-0.16, 0.36 + k * 0.17, 0.74), (-0.235, 0.36 + k * 0.17, 0.78), (-0.16, 0.36 + k * 0.17, 0.90)], 0.0045, m["steel"], 5)
    b.pipe([(0.225, 0.28, 0.84), (0.225, 0.95, 0.84)], 0.028, m["steel"], 10)
    b.block((-0.215, 0.62, 0.70), (0.09, 0.30, 0.13), m["alloy"], 0.012)
    b.turned((-0.205, 0.92, 0.70), [(-0.07, 0), (-0.07, 0.040), (0.06, 0.044), (0.07, 0.034), (0.07, 0)], m["block"], "z", 14)
    b.turned((0.21, 0.42, 0.64), [(-0.11, 0), (-0.11, 0.042), (0.10, 0.042), (0.12, 0.028), (0.12, 0)], m["block"], "y", 14)
    b.turned((-0.22, 0.13, 0.80), [(-0.12, 0), (-0.12, 0.062), (0.04, 0.066), (0.055, 0.050), (0.07, 0.024), (0.07, 0)], m["steel"], "z", 16)
    # Exhaust: up beside the bonnet
    b.pipe([(0.225, 0.62, 0.85), (0.300, 0.62, 0.90), (0.318, 0.62, 0.98), (0.318, 0.62, 1.16)], 0.022, m["rusty"], 10)
    b.turned((0.318, 0.62, 0), [(1.14, 0.024), (1.16, 0.046), (1.54, 0.046), (1.56, 0.024), (1.90, 0.022), (1.90, 0.019), (1.80, 0.018)], m["rusty"], "z", 16)
    b.block((0.318, 0.612, 1.918), (0.052, 0.062, 0.005), m["rusty"], 0.001, (28, 0, 0))
    # Gearbox, axle, lifting gear
    b.block((0, -0.06, 0.62), (0.34, 0.62, 0.36), m["block"], 0.05, segments=2)
    b.block((0, -0.66, 0.68), (0.36, 0.78, 0.46), m["block"], 0.06, segments=2)
    b.block((0, -0.82, 0.93), (0.30, 0.44, 0.10), m["block"], 0.03)
    b.pipe([(-0.17, -1.02, 1.00), (0.17, -1.02, 1.00)], 0.034, m["block"], 12)
    b.pipe([(0, -1.03, 0.90), (0, -1.36, 0.80)], 0.018, m["steel"], 8)
    b.turned((0, -1.06, 0.56), [(0.02, 0.050), (-0.02, 0.050), (-0.025, 0.018), (-0.10, 0.018), (-0.10, 0)], m["steel"], "y", 14)
    b.block((0, -1.24, 0.335), (0.09, 0.50, 0.022), m["steel"], 0.004)
    b.pipe([(0, -1.45, 0.30), (0, -1.45, 0.43)], 0.013, m["steel"], 8)
    b.block((0, FRONT, 0.485), (0.20, 0.10, 0.10), m["block"], 0.02)
    b.pipe([(-0.46, FRONT - 0.14, 0.575), (0.46, FRONT - 0.14, 0.575)], 0.010, m["steel"], 7)
    # Dashboard, column, levers
    b.block((0, -0.005, 1.055), (0.44, 0.10, 0.36), m["paint"], 0.035, segments=2)
    b.block((0, -0.062, 1.135), (0.32, 0.02, 0.12), m["plastic"], 0.008, (-12, 0, 0))
    for x in (-0.095, 0, 0.095):
        b.turned((x, -0.074, 1.138), [(0.01, 0.036), (-0.008, 0.036), (-0.010, 0.030)], m["chrome"], "y", 16)
        b.turned((x, -0.0825, 1.138), [(0, 0.030), (-0.0004, 0)], m["plate"], "y", 16)
    steering_wheel(b, m, (0, -0.265, 1.335), 0.205, 34)
    for x, y, high in ((0.04, -0.30, 1.05), (-0.09, -0.34, 0.98), (0.17, -0.45, 1.06)):
        b.pipe([(x, y, 0.78), (x + 0.01, y - 0.05, high)], 0.008, m["steel"], 7)
        b.turned((x + 0.01, y - 0.05, high), [(-0.012, 0), (-0.010, 0.014), (0.012, 0.020), (0.026, 0.012), (0.028, 0)], m["rubber"], "z", 10)
    for x in (-0.30, 0.26, 0.36):
        b.pipe([(x * 0.6, -0.10, 0.60), (x, -0.06, 0.66), (x, -0.03, 0.70)], 0.010, m["steel"], 7)
        b.block((x, -0.02, 0.705), (0.075, 0.055, 0.012), m["steel"], 0.003, (30, 0, 0))
    # Seat: a pressed pan with holes on a flat spring
    count_x, count_y = 11, 9
    points = []
    for j in range(count_y):
        for i in range(count_x):
            u, v = i / (count_x - 1) * 2 - 1, j / (count_y - 1)
            wide = 0.235 * (1 - 0.35 * max(0, v - 0.55) / 0.45 * v) * (0.86 + 0.14 * math.sin(math.pi * min(1, v * 1.4)))
            back = max(0.0, v - 0.55) / 0.45
            points.append((u * wide, -0.52 - 0.40 * v + 0.05 * back * u * u, 1.035 + 0.055 * abs(u) ** 2.4 + 0.235 * back ** 1.7 + 0.03 * max(0, 0.15 - v) / 0.15 * -1))
    faces = []
    for j in range(count_y - 1):
        for i in range(count_x - 1):
            a = j * count_x + i
            faces += [(a, a + 1, a + count_x + 1), (a, a + count_x + 1, a + count_x)]
    b.add(points, faces, m["paint"], crease=80, both=True)
    edge = [points[i] for i in range(count_x)] + [points[j * count_x + count_x - 1] for j in range(1, count_y)] + [points[(count_y - 1) * count_x + i] for i in range(count_x - 2, -1, -1)] + [points[j * count_x] for j in range(count_y - 2, 0, -1)]
    b.pipe(edge, 0.007, m["paint"], 6, closed=True)
    b.block((0, -0.70, 1.062), (0.36, 0.32, 0.045), m["cloth"], 0.02, (-3, 0, 0), segments=2)
    b.pipe([(0, -0.70, 1.02), (0, -0.74, 0.97), (0, -0.98, 0.985)], 0.018, m["steel"], 8)
    # Box for tools
    b.block((-0.28, -0.44, 0.72), (0.14, 0.30, 0.14), m["paint"], 0.012)


PAINT = {"color": (0.050, 0.145, 0.065), "roughness": 0.52, "dirt": 1.0, "fade": 0.55, "rust": 0.9, "low": 0.5, "high": 1.45}


def tractor(paint=None):
    m = materials(paint or PAINT, rust=0.5)
    m["block"] = skin("block", (0.085, 0.088, 0.085), 0.7, 0.2, dirt=1.0, rust=0.75, bump=0.001, bump_scale=120, low=0.3, high=1.1)
    m["rim"] = skin("rim", (0.42, 0.075, 0.03), 0.6, 0.05, dirt=1.0, rust=0.75, low=0.0, high=1.3)
    m["alloy"] = skin("alloy", (0.40, 0.40, 0.39), 0.5, 0.7, dirt=1.0, low=0.2, high=1.1)
    m["rusty"] = skin("rusty", (0.14, 0.065, 0.035), 0.9, 0.2, rust=1.0, bump=0.001, bump_scale=120)
    b = Body(1)
    bonnet(b, m)
    warp(b, slim)
    b.mirror(side, m)
    middle(b, m)
    return b


if __name__ == "__main__":
    main_(tractor, "tractor", target=(0, 0, 0.85), distance=8.0)
