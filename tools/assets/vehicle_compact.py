"""Compact car with five doors, as they were built around 1990.

Real cars of this class: 3.99 to 4.07 m long, 1.67 to 1.69 m wide, 1.41 m high, wheelbase 2.47 m, track 1.43 m, tyres 175/70 R13,
overhang 0.80 m in front and 0.76 m behind, ground clearance 0.12 m, windscreen about 32 degrees.
"""
from vehicle_kit import *  # noqa: F403

FRONT, REAR = 1.21, -1.265  # axles
RADIUS = 0.2875
ARCH = 0.335

belt = soft([(-2.0, 0.945), (-1.0, 0.938), (0.80, 0.915), (1.95, 0.735)], 0.22)
_low = soft([(0.15, 0.768), (0.30, 0.806), (0.50, 0.830), (0.62, 0.836), (1.0, 0.828)], 0.06)
_high = soft([(-0.3, 0.0), (-0.010, 0.0), (0.020, 0.022), (0.5, 0.022 + 0.48 * 0.36)], 0.02)


def _side(y, z):
    ends = 0.040 * np.clip((y - 0.9) / 0.95, 0, None) ** 2 + 0.050 * np.clip((-0.9 - y) / 0.9, 0, None) ** 2
    above = np.clip((z - belt(y)) / 0.4, 0, None)
    return _low(z) - _high(z - belt(y)) - ends - above * 0.035 * np.clip((-0.3 - y) / 1.2, 0, None) ** 2


_bow = 0.050
_front = soft([(0.2, 1.935), (0.55, 1.925), (0.75, 1.897)], 0.05)
_bonnet = soft([(0.5, 0.995), (0.90, 0.938), (1.45, 0.868), (1.835, 0.775), (1.90, 0.700), (2.0, 0.58)], 0.035)
_cap = soft([(-1.75, 1.245), (-1.545, 1.338), (-1.30, 1.368), (-0.55, 1.385), (-0.05, 1.372), (0.150, 1.330), (0.880, 0.905), (1.2, 0.72)], 0.10)
_rear = soft([(0.2, -1.900), (0.60, -1.905), (0.925, -1.868), (1.335, -1.560), (1.5, -1.43)], 0.03)

SIDE = Face("x", _side)
NOSE = Face("y", lambda x, z: _front(z) - _bow * (x / 0.75) ** 2)
BONNET = Face("z", lambda x, y: _bonnet(y + _bow * (x / 0.75) ** 2) + 0.022 * (1 - (x / 0.74) ** 2))
CAP = Face("z", lambda x, y: _cap(y + np.where(y > -0.5, 0.075, 0.05) * (x / 0.65) ** 2 * np.clip(np.abs(y + 0.5) / 0.6, 0, 1)) + 0.028 * (1 - (x / 0.6) ** 2))
TAIL = Face("y", lambda x, z: _rear(z) + 0.05 * (x / 0.72) ** 2, -1)


def pillar(y):
    """Upper edge of the side along the windscreen."""
    return 0.925 + (0.905 - y) * 0.520


def body_side(b, m):
    # ----- Edges -----
    # Fender: corner at the lamps, then along the top
    f_side = np.concatenate((lines([(1.830, 0.415), (1.830, 0.560), (1.830, 0.672)], [2, 5]), [(1.8265, 0.690), (1.817, 0.707), (1.803, 0.7195), (1.785, 0.728)],
                             [(y, belt(y) - 0.004) for y in np.linspace(1.74, 0.745, 22)]))
    f_side[10:12, 1] = [belt(1.803) - 0.0065, belt(1.785) - 0.0045]
    lamp = 8
    f_nose = lines([(0.742, 0.415), (0.742, 0.560), (0.742, 0.672)], [2, 5])
    top = np.concatenate(([1.8905, 1.872, 1.850, 1.825], np.linspace(1.79, 0.745, 22)))
    f_top = np.array([(0.744, y - _bow * (0.744 / 0.75) ** 2) for y in top[:6]] + [(0.744, y) for y in np.linspace(1.70, 0.745, 20)])
    side = edge_of(SIDE, f_side, (0.3, 1))
    nose = edge_of(NOSE, f_nose, (1, 0))
    hood = edge_of(BONNET, f_top, (1, 0))
    other = together(nose, hood)
    pick = lambda e, i, j: tuple(v[i:j] for v in e)  # noqa: E731
    # The front corner is the indicator, the metal begins above it.
    b.strip(pick(side, 2, lamp), pick(other, 2, lamp), m["amber"], 5)
    b.strip(pick(side, 0, 3), pick(other, 0, 3), m["paint"], 5)
    b.strip(pick(side, lamp - 1, None), pick(other, lamp - 1, None), m["paint"], 7)
    b.hem(pick(other, lamp, None), m["paint"])
    b.strip(side, other, m["dark"], 4, offset=0.016)

    # Pillar, roof and rear corner
    s1 = lines([(0.905, pillar(0.905)), (0.200, pillar(0.200))], [12])
    s2 = [(0.150, 1.3115), (0.105, 1.3215), (0.050, 1.3275), (-0.02, 1.330)]
    s3 = lines([(-0.10, 1.3315), (-0.75, 1.3305), (-1.25, 1.312)], [7, 6])
    s4 = [(-1.33, 1.305), (-1.385, 1.292), (-1.43, 1.267), (-1.465, 1.234)]
    s5 = lines([(-1.485, 1.208), (-1.715, 0.965)], [7])
    s6 = [(-1.742, 0.930), (-1.761, 0.895), (-1.773, 0.855)]
    s7 = lines([(-1.782, 0.80), (-1.790, 0.60), (-1.790, 0.415)], [4, 4])
    r_side = np.concatenate((s1, s2, s3, s4, s5, s6, s7))
    t1 = lines([(0.700, 0.840), (0.588, 0.170)], [12])
    t2 = [(0.583, 0.12), (0.580, 0.07), (0.578, 0.02), (0.577, -0.04)]
    t3 = lines([(0.577, -0.11), (0.575, -0.75), (0.566, -1.25)], [7, 6])
    t4 = [(0.566, -1.33), (0.568, -1.40), (0.572, -1.465)]
    u4 = [(0.578, 1.318)]
    u5 = lines([(0.588, 1.285), (0.690, 0.985)], [7])
    u6 = [(0.704, 0.940), (0.714, 0.900), (0.721, 0.860)]
    u7 = lines([(0.728, 0.80), (0.735, 0.60), (0.735, 0.415)], [4, 4])
    c_side = edge_of(SIDE, r_side, (0, 1))
    # Behind the roof the sheet ends towards the rear.
    c_side = edge_of(SIDE, r_side, np.array([(1, 1.5)] * 13 + [(0, 1)] * 21 + [(-1, 0.6)] * (len(r_side) - 34)))
    c_cap = edge_of(CAP, np.concatenate((t1, t2, t3, t4)), (1, 0))
    c_tail = edge_of(TAIL, np.concatenate((u4, u5, u6, u7)), (1, 0))
    cap = together(c_cap, c_tail)
    lamp_from, lamp_to = len(r_side) - 10, len(r_side) - 3
    b.strip(pick(c_side, 0, lamp_from), pick(cap, 0, lamp_from), m["paint"], 7)
    b.strip(pick(c_side, lamp_from - 1, lamp_to), pick(cap, lamp_from - 1, lamp_to), m["red"], 5)
    b.strip(pick(c_side, lamp_to - 1, None), pick(cap, lamp_to - 1, None), m["paint"], 5)
    b.hem(pick(cap, 0, lamp_from), m["paint"])
    b.strip(c_side, cap, m["dark"], 4, offset=0.018, both=True)

    # ----- Panels -----
    axle = RADIUS
    arch_front = arc((FRONT, axle), ARCH, 0, 180, 28)
    low = 0.205
    start = math.degrees(math.asin((low - axle) / ARCH))
    arch_front = arc((FRONT, axle), ARCH, start, 180 - start, 30)
    fender = np.concatenate((f_side[2:], resample([(0.745, 0.905), (0.745, low)], 0.12, False), arch_front[::-1], resample([(1.60, low), (1.79, 0.24), (1.830, 0.30), (1.830, 0.49)], 0.1, False)))
    fender = clean(fender)
    b.panel(SIDE, fender, m["paint"], joined=f_side[lamp - 1:])
    arch_rear = arc((REAR, axle), ARCH, start, 180 - start, 30)
    # Doors: the rear one goes around the wheel.
    split = -0.300
    line = lambda y, o: (y, pillar(y) - o)  # noqa: E731
    front_door = rounded([(0.745, 0.245, 0.03), (0.745, pillar(0.745) - 0.045, 0.0), (*line(0.170, 0.045), 0.05), (0.05, 1.291, 0.10), (split, 1.293, 0.012), (split, 0.245, 0.03)], 0.02, 0.09)
    around = arc((REAR, axle), ARCH + 0.045, 4, 58, 10)
    rear_door = rounded([(split, 0.245, 0.03), (split, 1.293, 0.012), (-1.00, 1.286, 0.055), (-1.105, 0.96, 0.10), (-1.120, 0.80, 0.10), *[(*p, 0) for p in around[::-1]], (around[0][0], 0.245, 0.03)], 0.02, 0.09)
    opening = np.concatenate((lines([(0.745, 0.245), (around[0][0] + 0.03, 0.245)], [14]),
                              rounded([(around[0][0] + 0.05, 0.245), (around[0][0], 0.245, 0.03), *[(*p, 0) for p in around], (-1.120, 0.80, 0.10), (-1.105, 0.96, 0.10), (-1.00, 1.286, 0.055), (-0.9, 1.2872)], 0.02, 0.09, False)[1:],
                              rounded([(-0.88, 1.2875), (split, 1.293, 0), (0.05, 1.291, 0.10), (*line(0.170, 0.045), 0.05), (0.745, pillar(0.745) - 0.045)], 0.02, 0.09, False)))
    flap = rounded([(-1.52, 0.70), (-1.52, 0.83), (-1.37, 0.83), (-1.37, 0.70)], 0.02, 0.06)
    shell = np.concatenate((r_side, resample([(-1.790, 0.40), (-1.790, 0.30), (-1.74, 0.235), (-1.62, low)], 0.1, False), arch_rear[::-1], resample([(-0.90, low), (0.745, low)], 0.14, False), opening, [(0.745, 0.932), (0.83, 0.9225)]))
    b.panel(SIDE, clean(shell), m["paint"], [flap], joined=r_side)
    b.panel(SIDE, flap, m["paint"], lip=0.008)
    # Windows
    w1 = rounded([(*line(0.625, 0.088), 0.012), (*line(0.195, 0.088), 0.05), (0.06, 1.250, 0.10), (split + 0.048, 1.252, 0.02), (split + 0.048, 0.972, 0.012), (0.625, 0.968, 0.012)], 0.02, 0.09)
    w2 = rounded([(split - 0.048, 0.972, 0.012), (split - 0.048, 1.252, 0.02), (-0.980, 1.246, 0.04), (-1.066, 0.974, 0.025)], 0.02, 0.09)
    b.panel(SIDE, front_door, m["paint"], [w1])
    b.panel(SIDE, rear_door, m["paint"], [w2])
    for name, hole in (("glass_front_{}", w1), ("glass_rear_{}", w2)):
        seal = shrink(hole, 0.014)
        b.panel(SIDE, shrink(hole, -0.003), m["rubber"], [seal], depth=0.003, gap=0, lip=0.007, round_=0.0015)
        b.panel(SIDE, shrink(seal, -0.004), m["glass"], depth=0.008, lip=0, gap=0, part=name)
    # Fixed glass at the rear end, black corner for the mirror in front
    b.panel(SIDE, rounded([(-0.915, 0.978), (-0.900, 1.247), (-0.918, 1.247), (-0.933, 0.978)], 0.002), m["rubber"], depth=0.001, gap=0, lip=0.01, round_=0.002)
    b.panel(SIDE, rounded([(0.632, 0.972), (*line(0.62, 0.092),), (*line(0.505, 0.092),), (0.505, 0.972)], 0.008), m["plastic"], depth=-0.003, gap=0, lip=0.014)
    # Behind the gaps everything is dark, and from inside this is the lining.
    windows = [shrink(w1, 0.004), shrink(w2, 0.004)]
    b.panel(SIDE, clean(np.concatenate((r_side, [(-1.79, 0.3), (-1.60, 0.3)], arc((REAR, axle), ARCH + 0.02, 0, 180, 16)[::-1], [(0.80, 0.225), (0.80, 0.93)]))), m["dark"], windows, depth=0.02, lip=0, gap=0, both=True)
    b.panel(SIDE, clean(np.concatenate((f_side, [(0.72, 0.9), (0.72, 0.225)], arc((FRONT, axle), ARCH + 0.02, 0, 180, 16)[::-1], [(1.78, 0.3)]))), m["dark"], depth=0.02, lip=0, gap=0, both=True)

    # ----- Things on the side -----
    # Folded edge around the wheels
    for y in (FRONT, REAR):
        ring_ = np.array(arc((y, axle), ARCH - 0.001, start, 180 - start, 30))
        spot = SIDE.points(ring_)
        out = np.repeat([[1.0, 0, 0]], len(spot), 0)
        b.sweep(spot, [(-0.03, -0.001), (0.0055, -0.001), (0.0075, 0.004), (0.006, 0.013), (0.000, 0.021), (-0.03, 0.021)], m["paint"], outward=out, up=(0, 0, 1), caps=False)
        b.turned((0, y, axle), [(0.46, ARCH + 0.015), (0.80, ARCH + 0.004)], m["dark"], sides=22, start=-20, sweep=220)
        b.turned((0, y, axle), [(0.80, ARCH + 0.005), (0.46, ARCH + 0.016), (0.459, 0.0)], m["dark"], sides=22, start=-20, sweep=220)
        flip(b)
    rub = [(0.0, -0.022), (0.009, -0.020), (0.013, -0.012), (0.013, 0.012), (0.009, 0.020), (0.0, 0.022)]
    for a, c in ((0.720, split + 0.018), (split - 0.018, around[-1][0] + 0.190)):
        ys = np.linspace(a, c, 8)
        b.sweep(SIDE.points(np.stack((ys, np.full(8, 0.515)), 1)), rub, m["plastic"])
    ys = np.linspace(0.86, 0.782, 3)
    b.sweep(SIDE.points(np.stack((ys, np.full(3, 0.515)), 1)), rub, m["plastic"])
    # Handles: a shell in the metal and the flap in it
    for y in (split + 0.150, -1.105 + 0.155):
        z = 0.838
        x = float(SIDE.points([(y, z)])[0, 0])
        b.panel(SIDE, rounded([(y - 0.085, z - 0.022), (y - 0.085, z + 0.022), (y + 0.085, z + 0.022), (y + 0.085, z - 0.022)], 0.012, 0.05), m["plastic"], depth=-0.004, gap=0, lip=0.006)
        b.block((x + 0.011, y, z + 0.005), (0.016, 0.142, 0.021), m["plastic"], 0.006)
    x = float(SIDE.points([(split + 0.040, 0.838)])[0, 0])
    b.turned((x, split + 0.040, 0.836), [(-0.005, 0.011), (0.002, 0.011), (0.0035, 0.009), (0.0035, 0)], m["steel"], sides=14)
    # Mirror
    b.block((0.822, 0.560, 0.998), (0.05, 0.05, 0.036), m["plastic"], 0.010)
    b.block((0.915, 0.560, 1.030), (0.185, 0.085, 0.118), m["plastic"], 0.028, (0, 0, -6), segments=3)
    b.block((0.914, 0.518, 1.030), (0.160, 0.006, 0.096), m["mirror"], 0.002, (0, 0, -6))
    # Side indicator
    x = float(SIDE.points([(0.95 + 0.07, 0.735)])[0, 0])
    b.block((x + 0.003, 1.02, 0.735), (0.016, 0.055, 0.024), m["amber"], 0.005)
    # Drip rail over the doors
    # Wheels
    wheel(b, m, (0.716, FRONT, RADIUS), RADIUS, 0.175, 0.178, part="wheel_front_{}")
    wheel(b, m, (0.712, REAR, RADIUS), RADIUS, 0.175, 0.178, part="wheel_rear_{}")


def flip(b):
    """The last part that was added is seen from its other side."""
    points, faces, corner, material, uv = b.parts["body"][-1]
    b.parts["body"][-1] = (points, faces[:, ::-1], -corner[:, ::-1], material, uv)


def clean(points):
    """Without points that lie on each other."""
    kept = []
    for p in np.asarray(points, float):
        if not kept or np.linalg.norm(p - kept[-1]) > 0.0008:
            kept.append(p)
    if np.linalg.norm(kept[0] - kept[-1]) < 0.0008:
        kept.pop()
    return np.array(kept)


def mirrored(points):
    """Closed outline from its right half, which begins and ends near the middle."""
    points = np.asarray(points, float)
    return np.concatenate((points, points[::-1] * (-1, 1)))


def middle(b, m):
    """What reaches from one side to the other."""
    edge = 0.744
    # Bonnet
    ys = np.linspace(0.935, 1.80, 10)
    right = [(0.10, 0.935), (0.4, 0.928), (0.68, 0.900), *[(edge, y) for y in np.linspace(0.905, 1.79, 9)], *[(edge, y - _bow * (edge / 0.75) ** 2) for y in (1.868, 1.888)]]
    front = [(x, 1.8925 - _bow * (x / 0.75) ** 2) for x in (0.70, 0.55, 0.40, 0.25, 0.10)]
    b.panel(BONNET, clean(mirrored(right + front)), m["paint"], grid=0.12, fine=5)
    # Two soft lines in the metal would be nice, a hose nozzle has to do.
    for x in (-0.26, 0.26):
        z = float(BONNET.points([(x, 1.02)])[0, 2])
        b.block((x, 1.02, z + 0.006), (0.032, 0.026, 0.016), m["plastic"], 0.005)
    # Under the gaps
    b.panel(BONNET, clean(mirrored([(0.1, 0.87), (0.73, 0.87), (0.73, 1.80), (0.1, 1.83)])), m["dark"], depth=0.022, lip=0, gap=0)
    b.panel(NOSE, mirrored([(0.1, 0.42), (0.74, 0.42), (0.74, 0.70), (0.1, 0.70)]), m["dark"], depth=0.075, lip=0, gap=0)
    for k in (0.565, 0.692):
        b.panel(Face("z", lambda x, y, k=k: np.full_like(x, k), 1 if k < 0.6 else -1), mirrored([(0.1, 1.80), (0.742, 1.79), (0.742, 1.845), (0.4, 1.888), (0.1, 1.898)]), m["dark"], lip=0, gap=0, both=True)
    # Grille: frame and flat bars, a narrow bar in the colour of the car around it
    z0, z1, x1 = 0.567, 0.692, 0.432
    outer, inner_ = rounded([(-x1, z0), (-x1, z1), (x1, z1), (x1, z0)], 0.008, 0.08), rounded([(-x1 + 0.014, z0 + 0.012), (-x1 + 0.014, z1 - 0.012), (x1 - 0.014, z1 - 0.012), (x1 - 0.014, z0 + 0.012)], 0.005, 0.08)
    b.panel(NOSE, outer, m["plastic"], [inner_], depth=0.002, gap=0.003, lip=0.03)
    for k in range(5):
        z = z0 + 0.012 + (k + 1) * (z1 - z0 - 0.024) / 6
        xs = np.linspace(x1 - 0.012, -x1 + 0.012, 13)
        b.sweep(NOSE.points(np.stack((xs, np.full(13, z)), 1), 0.008), [(-0.03, -0.001), (0.0, -0.0035), (0.002, 0.0), (0.0, 0.0035), (-0.03, 0.005)], m["plastic"])
    for x in (-0.15, 0.15):
        b.block((x, float(NOSE.points([(x, 0.63)])[0, 1]) - 0.022, 0.63), (0.008, 0.03, 0.105), m["plastic"], 0.001)
    # Bumpers and what is below them
    for way in (1, -1):
        y0, corner_, end = (1.560, 1.86, 1.995) if way > 0 else (-1.615, -1.85, -1.975)
        half = rounded([(0.830, y0), (0.832, corner_ - way * 0.10), (0.800, corner_ + way * 0.022, 0.09), (0.700, end - way * 0.052, 0.09), (0.40, end - way * 0.014, 0.3), (0.0, end)], 0.05, 0.07, False, 12)
        path = np.concatenate((half, half[-2::-1] * (-1, 1)))
        path = path if way > 0 else path[::-1]
        ring_ = np.column_stack((path, np.zeros(len(path))))
        high = [(-0.05, 0.400), (0.004, 0.400), (0.014, 0.408), (0.020, 0.425), (0.022, 0.470), (0.027, 0.476), (0.027, 0.500), (0.022, 0.506), (0.016, 0.545), (0.008, 0.556), (-0.05, 0.560)]
        b.sweep(ring_, high, m["plastic"], crease=28)
        low_ = np.concatenate((half[3:], half[-2:2:-1] * (-1, 1)))
        low_ = low_ if way > 0 else low_[::-1]
        ring_ = np.column_stack((low_, np.zeros(len(low_))))
        b.sweep(ring_, [(-0.09, 0.215), (-0.062, 0.205), (-0.045, 0.215), (-0.028, 0.29), (-0.022, 0.41), (-0.09, 0.41)], m["paint"], crease=40)
        if way > 0:
            b.block((0, end - 0.036, 0.305), (0.62, 0.05, 0.075), m["dark"], 0.012)
            for k in range(3):
                b.block((0, end - 0.012, 0.283 + k * 0.021), (0.61, 0.012, 0.006), m["plastic"], 0.002)
    number_plate(b, m, "KT 417 N", (0, 2.028, 0.480), True)
    # Roof
    right = [(0.10, 0.128 - 0.002), *[(x, 0.128 - 0.075 * (x / 0.65) ** 2) for x in (0.2, 0.35, 0.48, 0.56)], (0.5835, 0.045), *[(v, y) for y, v in ((-0.1, 0.577), (-0.45, 0.576), (-0.75, 0.575), (-1.0, 0.571), (-1.25, 0.566), (-1.40, 0.568))],
             *[(x, -1.545 + 0.05 * (x / 0.65) ** 2) for x in (0.572, 0.50, 0.35, 0.2, 0.1)]]
    b.panel(CAP, clean(mirrored(right)), m["paint"], grid=0.13, fine=5, gap=0.002)
    b.panel(CAP, clean(mirrored([(0.1, 0.10), (0.56, 0.02), (0.56, -1.44), (0.1, -1.49)])), m["cloth"], depth=0.03, lip=0, gap=0, both=True)
    # Windscreen
    def bent(x, y):
        return (x, y - 0.075 * (x / 0.65) ** 2)
    outer = rounded([bent(x, 0.888) for x in (-0.69, -0.45, -0.2, 0, 0.2, 0.45)] + [(0.699, 0.803, 0.02)] + [(0.5885, 0.068, 0.03)] + [bent(x, 0.130) for x in (0.45, 0.2, 0, -0.2, -0.45)] + [(-0.5885, 0.068, 0.03)] + [(-0.699, 0.803, 0.02)][:1], 0.3, 0.08)
    outer = rounded([(0.699, 0.803, 0.02), (0.5885, 0.066, 0.03), *[(*bent(x, 0.130), 0.3) for x in (0.45, 0.2, 0, -0.2, -0.45)], (-0.5885, 0.066, 0.03), (-0.699, 0.803, 0.02), *[(*bent(x, 0.888), 0.3) for x in (-0.45, -0.2, 0, 0.2, 0.45)]], 0.03, 0.08)
    seal = shrink(outer, 0.017)
    b.panel(CAP, outer, m["rubber"], [seal], depth=-0.001, gap=0.002, lip=0.012, round_=0.002)
    b.panel(CAP, shrink(seal, -0.004), m["glass"], depth=0.005, lip=0, gap=0, part="glass_windscreen", grid=0.14)
    b.panel(CAP, clean(mirrored([(0.1, 0.105), (0.55, 0.04), (0.6, 0.12), (0.1, 0.165)])), m["cloth"], depth=0.016, lip=0, gap=0, both=True)
    # Cowl with wipers
    cowl = Face("z", lambda x, y: 0.918 + 0 * x - (y - 0.86) * 0.12 + 0.022 * (1 - (x / 0.74) ** 2))
    b.panel(cowl, clean(mirrored([(0.1, 0.875), (0.45, 0.835), (0.72, 0.760), (0.745, 0.90), (0.4, 0.955), (0.1, 0.96)])), m["plastic"], depth=0.006, gap=0, lip=0.01)
    for k in range(9):
        b.block((-0.24 + k * 0.06, 0.915, 0.9275), (0.04, 0.03, 0.006), m["dark"], 0.002)
    for x, reach in ((0.44, 0.50), (-0.12, 0.50)):
        a, tip = (x, 0.880), (x - 0.42, 0.815)
        def on(p, up):
            return Vector(CAP.points([p])[0] + CAP.normals([p])[0] * up)
        b.turned(on((x, 0.895), 0.012), [(-0.02, 0.014), (0.006, 0.014), (0.012, 0.009), (0.012, 0)], m["plastic"], "z", 12)
        mid = ((a[0] + tip[0]) / 2 + 0.01, (a[1] + tip[1]) / 2 - 0.006)
        b.pipe([on((x, 0.893), 0.018), on(((a[0] + mid[0]) / 2, 0.868), 0.022), on(mid, 0.013)], 0.0055, m["plastic"], 6)
        blade = [((x - 0.02) - reach * k / 6 + 0.02, 0.835 - 0.005 * k + 0.006) for k in range(7)]
        b.pipe([on(p, 0.008) for p in blade], 0.0045, m["rubber"], 6)
    # Tail: hatch with window, panel with the lamps next to it
    lamp_z0, lamp_z1 = 0.585, 0.800
    def hatch_edge(z):
        return float(np.interp(z, [0.56, 0.80, 0.93, 1.30], [0.545, 0.560, 0.655, 0.572]))
    outline = rounded([(0.545, 0.562, 0.03), (0.547, 0.812, 0.03), (0.690, 0.852, 0.05), (0.672, 0.985, 0.05), (0.572, 1.288, 0.03), (0.560, 1.322, 0.03), (-0.560, 1.322, 0.03), (-0.572, 1.288, 0.03), (-0.672, 0.985, 0.05), (-0.690, 0.852, 0.05), (-0.547, 0.812, 0.03), (-0.545, 0.562, 0.03)], 0.03, 0.09)
    window = rounded([(0.600, 0.968, 0.045), (0.515, 1.268, 0.045), (-0.515, 1.268, 0.045), (-0.600, 0.968, 0.045)], 0.03, 0.09)
    b.panel(TAIL, outline, m["paint"], [window], fine=5)
    seal = shrink(window, 0.017)
    b.panel(TAIL, shrink(window, -0.004), m["rubber"], [seal], depth=-0.002, gap=0, lip=0.011, round_=0.002)
    b.panel(TAIL, shrink(seal, -0.004), m["glass"], depth=0.005, lip=0, gap=0, part="glass_hatch")
    b.panel(TAIL, shrink(outline, 0.012), m["dark"], [shrink(window, 0.002)], depth=0.022, lip=0, gap=0, both=True)
    # Frame around the hatch, in one piece with the rear corner
    edge_ = [(0.735, 0.555), (0.735, 0.60), (0.728, 0.80), (0.721, 0.86), (0.704, 0.94), (0.690, 0.985), (0.588, 1.285), (0.578, 1.318)]
    inner_ = [(0.560, 1.324), (0.5745, 1.29), (0.6745, 0.985), (0.692, 0.850), (0.60, 0.8235)]
    for s in (1, -1):
        shape = np.array(rounded([(0.734, 0.812, 0), (0.7225, 0.86, 0.0), (0.7055, 0.94, 0.03), (0.6915, 0.985, 0.03), (0.5895, 1.285, 0), (0.5795, 1.318, 0), (0.562, 1.324, 0), (0.5735, 1.288, 0.0), (0.6735, 0.985, 0.05), (0.692, 0.852, 0.03), (0.640, 0.8365, 0.0), (0.640, 0.812, 0)], 0, 0.09)) * (s, 1)
        b.panel(TAIL, shape, m["paint"], gap=0.001, lip=0.01, round_=0.001)
        # Lamp in three fields, slightly in front of the metal
        for z0, z1, colour in ((lamp_z0, 0.655, "red"), (0.655, 0.722, "white"), (0.722, 0.806, "amber")):
            field = rounded([(0.553 * s, z0), (0.553 * s, z1), (0.734 * s, z1), (0.734 * s, z0)], 0.004, 0.06)
            b.panel(TAIL, field, m[colour], depth=-0.003, gap=0.002, lip=0.02)
        b.panel(TAIL, np.array([(0.548 * s, 0.58), (0.548 * s, 0.812), (0.736 * s, 0.812), (0.736 * s, 0.58)]), m["dark"], depth=0.015, lip=0, gap=0)
    b.panel(TAIL, mirrored([(0.1, 0.42), (0.735, 0.42), (0.735, 0.582), (0.1, 0.582)]), m["paint"], depth=0.012, lip=0, gap=0)
    # Handle strip and plate
    b.block((0, -1.900, 0.790), (0.42, 0.030, 0.036), m["plastic"], 0.008, (4, 0, 0))
    number_plate(b, m, "KT 417 N", (0, -1.912, 0.680), False, 3)
    b.block((0.40, -1.9035, 0.825), (0.03, 0.02, 0.03), m["steel"], 0.006)
    # Rear wiper
    def back(p, up):
        return Vector(TAIL.points([p])[0] + TAIL.normals([p])[0] * up)
    b.turned(back((0, 0.935), 0.0), [(-0.03, 0.016), (0.012, 0.016), (0.018, 0.01), (0.018, 0)], m["plastic"], "y", 12)
    b.pipe([back((0, 0.94), 0.02), back((0.12, 0.985), 0.026), back((0.24, 1.0), 0.014)], 0.006, m["plastic"], 6)
    b.pipe([back((0.05 + k * 0.06, 0.990 + k * 0.004), 0.008) for k in range(7)], 0.0045, m["rubber"], 6)
    # Lamps in front
    for s in (1, -1):
        cx = 0.588 * s
        y = float(NOSE.points([(cx, 0.63)])[0, 1])
        frame = rounded([(0.440 * s, 0.567), (0.440 * s, 0.692), (0.738 * s, 0.692), (0.738 * s, 0.567)], 0.008, 0.06)
        b.panel(NOSE, frame, m["lens"], depth=0.002, gap=0.003, lip=0, part="glass_lamp_r" if s > 0 else "glass_lamp_l")
        b.panel(NOSE, frame, m["plastic"], [shrink(frame, 0.007)], depth=0.000, gap=0.003, lip=0.012, round_=0.002)
        b.turned((cx, y - 0.004, 0.6295), [(0.0, 0.058), (-0.012, 0.0545), (-0.035, 0.044), (-0.050, 0.026), (-0.054, 0.012), (-0.040, 0.012), (-0.036, 0.0)], m["reflector"], "y", 28)
        flip_if(b, (cx, y + 0.5, 0.63))
        shell = rounded([(0.447 * s, 0.574), (0.447 * s, 0.685), (0.731 * s, 0.685), (0.731 * s, 0.574)], 0.006, 0.06)
        circle = np.array(arc((cx, 0.6295), 0.058, 0, 360, 28)[:-1])
        b.panel(NOSE, shell, m["reflector"], [circle], depth=0.012, gap=0, lip=0)
    # Below
    b.block((0, -0.03, 0.215), (1.50, 1.66, 0.10), m["under"], 0.02)
    b.block((0, 1.35, 0.26), (0.96, 1.10, 0.16), m["under"], 0.03)
    b.block((0, -1.42, 0.27), (0.96, 0.82, 0.16), m["under"], 0.03)
    for y in (FRONT, REAR):
        b.pipe([(-0.66, y, RADIUS), (0.66, y, RADIUS)], 0.035, m["under"], 10)
    b.pipe([(-0.42, -1.55, 0.21), (-0.42, -1.86, 0.20), (-0.42, -1.955, 0.195)], 0.021, m["steel"], 12)
    b.turned((-0.42, -1.957, 0.195), [(0, 0.017), (0.001, 0)], m["dark"], "y", 12)
    b.block((-0.20, -1.72, 0.235), (0.5, 0.20, 0.13), m["under"], 0.05)
    # Inside
    inside_(b, m)
    # Aerial
    root = Vector(CAP.points([(0.0, 0.03)])[0])
    b.turned(root, [(-0.005, 0.016), (0.006, 0.015), (0.016, 0.007), (0.016, 0)], m["plastic"], "z", 12)
    b.pipe([root + Vector((0, 0, 0.01)), root + Vector((0, -0.17, 0.30))], 0.0022, m["rubber"], 5)


def flip_if(b, eye):
    """A bowl is seen from its open side."""
    points, faces, corner, material, uv = b.parts["body"][-1]
    middle_ = points[faces].mean(1)
    if ((np.asarray(eye) - middle_) * corner.mean(1)).sum(1).mean() < 0:
        flip(b)


def inside_(b, m):
    b.block((0, -0.15, 0.28), (1.44, 1.9, 0.03), m["cloth"], 0.005)
    b.block((0, 0.70, 0.60), (1.42, 0.05, 0.62), m["dark"], 0.01)
    b.block((0, 0.555, 0.80), (1.40, 0.34, 0.20), m["plastic"], 0.05, (8, 0, 0), segments=3)
    b.block((-0.35, 0.47, 0.915), (0.40, 0.20, 0.07), m["plastic"], 0.03)
    b.block((-0.35, 0.385, 0.890), (0.32, 0.03, 0.10), m["dark"], 0.01, (-15, 0, 0))
    b.block((0, 0.42, 0.62), (0.26, 0.18, 0.30), m["plastic"], 0.03)
    for x in (-0.35, 0.35):
        seat(b, m, x, 0.02, 0.32)
    b.block((0, -0.80, 0.40), (1.24, 0.50, 0.20), m["cloth"], 0.05, (4, 0, 0), segments=3)
    b.block((0, -1.10, 0.68), (1.22, 0.14, 0.50), m["cloth"], 0.05, (18, 0, 0), segments=3)
    b.block((0, -1.47, 0.905), (1.24, 0.60, 0.02), m["cloth"], 0.006)
    b.block((0, 0.10, 0.36), (0.12, 0.7, 0.10), m["plastic"], 0.03)
    b.pipe([(0, 0.18, 0.40), (0, 0.14, 0.56)], 0.008, m["rubber"], 6)
    b.block((0, 0.14, 0.575), (0.04, 0.04, 0.05), m["rubber"], 0.015)
    steering_wheel(b, m, (-0.35, 0.255, 0.835), 0.185, 24)
    mirror_ = Vector(CAP.points([(0, 0.24)])[0])
    b.block(mirror_ + Vector((0, -0.075, -0.075)), (0.22, 0.03, 0.06), m["plastic"], 0.012, (12, 0, 0))
    b.pipe([mirror_ + Vector((0, 0, -0.01)), mirror_ + Vector((0, -0.065, -0.07))], 0.008, m["plastic"], 6)
    b.block((0, 0.07, 1.352), (1.0, 0.04, 0.01), m["cloth"], 0.003)


PAINT = {"color": (0.075, 0.19, 0.30), "roughness": 0.30, "dirt": 0.85, "fade": 0.35, "rust": 0.12, "low": 0.16, "high": 0.50}


def compact(paint=None):
    m = materials(paint or PAINT)
    b = Body()
    b.mirror(body_side, m)
    middle(b, m)
    return b


if __name__ == "__main__":
    main_(compact, "compact")
