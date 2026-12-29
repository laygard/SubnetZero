"""Panel van of the eighties with round headlights.

Real vans of this class: 4.65 to 4.80 m long, 1.84 to 1.88 m wide, 1.94 to 2.00 m high, wheelbase 2.92 m, tyres 195/70 R15,
ground clearance 0.18 m, windscreen about 44 degrees.
"""
from vehicle_kit import *  # noqa: F403

FRONT, REAR = 1.55, -1.37
RADIUS, ARCH, LOW = 0.327, 0.385, 0.29

_wide = soft([(0.25, 0.875), (0.50, 0.915), (0.78, 0.925), (1.10, 0.918), (2.0, 0.795)], 0.07)
_nose = soft([(0.2, 2.345), (0.68, 2.330), (1.0, 2.255)], 0.05)
_hood = soft([(1.3, 1.345), (1.62, 1.225), (2.14, 1.030), (2.290, 0.925), (2.33, 0.85)], 0.05)
_top = soft([(-2.42, 1.885), (-2.28, 1.925), (-1.6, 1.948), (0.2, 1.955), (0.74, 1.925), (0.98, 1.835), (1.70, 1.160), (2.0, 0.88)], 0.13)
_tail = soft([(0.2, -2.352), (1.05, -2.352), (1.90, -2.305)], 0.1)
BOW = 0.085


def _side(y, z):
    front = 0.085 * np.clip((y - 1.35) / 0.85, 0, None) ** 2
    return _wide(z) - front - 0.03 * np.clip((-1.5 - y) / 0.8, 0, None) ** 2


SIDE = Face("x", _side)
NOSE = Face("y", lambda x, z: _nose(z) - BOW * (x / 0.8) ** 2)
HOOD = Face("z", lambda x, y: _hood(y + BOW * (x / 0.8) ** 2) + 0.03 * (1 - (x / 0.8) ** 2) * np.clip((2.33 - y - BOW * (x / 0.8) ** 2) / 0.3, 0, 1))
CAP = Face("z", lambda x, y: _top(y + BOW * (x / 0.8) ** 2 * np.clip((y - 0.2) / 0.6, 0, 1)) + 0.035 * (1 - (x / 0.72) ** 2))
TAIL = Face("y", lambda x, z: _tail(z) + 0.03 * (x / 0.8) ** 2, -1)

CREASE = np.array([(y, z) for z in (0.34, 0.43, 0.57, 0.70, 0.86, 1.03, 1.17) for y in np.arange(-2.2, 2.2, 0.12)])


def body_side(b, m):
    right = b.side > 0
    # Edge of the side and of what it meets, piece by piece
    lamp = lines([(2.195, 0.42), (2.195, 0.70), (2.190, 0.885)], [2, 4])
    bend = np.array([(2.184, 0.915), (2.168, 0.943), (2.143, 0.965)])
    fender = lines([(2.11, 0.982), (1.62, 1.172)], [10])
    pillar = lines([(1.585, 1.198), (0.985, 1.762)], [12])
    turn_ = np.array([(0.945, 1.795), (0.895, 1.825), (0.83, 1.846), (0.75, 1.857)])
    rail = lines([(0.66, 1.862), (-2.05, 1.858)], [16])
    back = np.array([(-2.13, 1.853), (-2.195, 1.836), (-2.24, 1.805), (-2.262, 1.765)])
    down = lines([(-2.268, 1.70), (-2.280, 1.10), (-2.282, 0.72), (-2.282, 0.42)], [6, 4, 3])
    side_a = np.concatenate((lamp, bend, fender))
    side_b = np.concatenate((pillar, turn_, rail, back, down))
    curve = lambda x: BOW * (x / 0.8) ** 2  # noqa: E731
    nose = lines([(0.785, 0.42), (0.785, 0.70), (0.785, 0.885)], [2, 4])
    hood = np.array([(0.785, v - curve(0.785)) for v in (2.318, 2.300, 2.265)] + [(0.785 - 0.0, y) for y in np.linspace(2.13, 1.60, 11)])
    a, c = edge_of(SIDE, side_a, (0.4, 1)), together(edge_of(NOSE, nose, (1, 0)), edge_of(HOOD, hood, (1, 0)))
    b.strip(a, c, m["paint"], 7)
    b.hem(pick(c, 6, None), m["paint"])
    b.strip(a, c, m["dark"], 4, shift=(-0.02, -0.02, -0.02), both=True)
    screen = np.concatenate((lines([(0.790, 1.560), (0.700, 0.945)], [12]), [(0.695, 0.90), (0.691, 0.85), (0.688, 0.79), (0.686, 0.72)], lines([(0.685, 0.63), (0.685, -2.05)], [16]), [(0.686, -2.13), (0.688, -2.20), (0.692, -2.265)]))
    tail = np.concatenate(([(0.696, 1.905)], lines([(0.708, 1.72), (0.770, 1.10), (0.790, 0.72), (0.792, 0.42)], [6, 4, 3])))
    a = edge_of(SIDE, side_b, np.array([(1, 1)] * 14 + [(0, 1)] * 19 + [(-1, 0.7)] * (len(side_b) - 33)))
    c = together(edge_of(CAP, screen, (1, 0)), edge_of(TAIL, tail, (1, 0)))
    n = len(side_b)
    lamp_ = n - 8, n - 3
    b.strip(pick(a, 0, lamp_[0] + 1), pick(c, 0, lamp_[0] + 1), m["paint"], 7)
    b.strip(pick(a, lamp_[0], lamp_[0] + 3), pick(c, lamp_[0], lamp_[0] + 3), m["amber"], 5)
    b.strip(pick(a, lamp_[0] + 2, lamp_[1] + 1), pick(c, lamp_[0] + 2, lamp_[1] + 1), m["red"], 5)
    b.strip(pick(a, lamp_[1], None), pick(c, lamp_[1], None), m["paint"], 5)
    b.hem(pick(c, 0, lamp_[0] + 1), m["paint"])
    b.strip(pick(a, 0, 17), pick(c, 0, 17), m["dark"], 4, shift=(-0.022, -0.035, -0.022), both=True)
    b.strip(pick(a, 16, None), pick(c, 16, None), m["dark"], 4, shift=(-0.02, 0.022, -0.022), both=True)

    axle = RADIUS
    start = math.degrees(math.asin((LOW - axle) / ARCH))
    front_arch, rear_arch = (arc((y, axle), ARCH, start, 180 - start, 26)[::-1] for y in (FRONT, REAR))
    around = arc((FRONT, axle), ARCH + 0.05, 178, 128, 9)
    door = rounded([(around[0][0], 0.375, 0.03), *[(*p, 0) for p in around[1:]], (1.385, 0.86, 0.15), (1.455, 1.215, 0.10), (0.925, 1.722, 0.13), (0.70, 1.800, 0.12), (0.215, 1.806, 0.03), (0.215, 0.375, 0.03)], 0.03, 0.09)
    door[:, 0] = np.minimum(door[:, 0], 1.45)
    glass_ = rounded([(1.300, 1.150, 0.03), (1.285, 1.265, 0.03), (0.870, 1.660, 0.10), (0.680, 1.722, 0.10), (0.285, 1.728, 0.05), (0.285, 1.125, 0.05)], 0.03, 0.09)
    slide = rounded([(0.185, 0.375, 0.03), (0.185, 1.806, 0.03), (-0.865, 1.806, 0.06), (-0.865, 0.375, 0.06)], 0.03, 0.12)
    holes = [door] + ([slide] if right else [])
    outline = clean(np.concatenate((side_a, [(1.60, 1.182)], side_b, resample([(-2.282, 0.36), (-2.22, 0.30), (-2.10, LOW), (REAR - ARCH - 0.02, LOW)], 0.12, False), rear_arch, resample([(REAR + ARCH + 0.03, LOW), (FRONT - ARCH - 0.03, LOW)], 0.15, False), front_arch, resample([(1.96, LOW), (2.13, 0.31), (2.195, 0.36)], 0.12, False))))
    b.panel(SIDE, outline, m["paint"], holes, joined=np.concatenate((side_a, side_b, [(1.60, 1.182)])), creases=CREASE)
    b.panel(SIDE, door, m["paint"], [glass_], creases=CREASE)
    window(b, m, SIDE, glass_, "glass_front_{}")
    b.panel(SIDE, rounded([(1.03, 1.14), (1.03, 1.50), (1.008, 1.525), (1.008, 1.14)], 0.002), m["rubber"], depth=0.0, gap=0, lip=0.01, round_=0.002)
    if right:
        b.panel(SIDE, slide, m["paint"], creases=CREASE)
        # Rail of the sliding door
        ys = np.linspace(-2.18, -0.90, 6)
        b.sweep(SIDE.points(np.stack((ys, np.full(6, 1.075)), 1)), [(-0.01, -0.024), (0.004, -0.024), (0.009, -0.020), (0.009, -0.013), (-0.002, -0.010), (-0.002, 0.010), (0.009, 0.013), (0.009, 0.020), (0.004, 0.024), (-0.01, 0.024)], m["paint"], crease=20)
        handle(b, m, SIDE, 0.06, 1.02)
    # Pressed field in the wall, as in every van
    field = [rounded([(-1.98, 1.20), (-1.98, 1.70), (-0.99, 1.70), (-0.99, 1.20)], 0.07, 0.12)]
    field.append(rounded([(-0.76, 1.20), (-0.76, 1.70), (0.09, 1.70), (0.09, 1.20)], 0.07, 0.12))
    for f in field:
        points = SIDE.points(f)
        b.sweep(points, [(-0.004, -0.013), (0.0035, -0.005), (0.0035, 0.005), (-0.004, 0.013)], m["paint"], closed=True, crease=60, outward=SIDE.normals(f), up=(0, 0, 1))
    # Lining
    b.panel(SIDE, shrink(clean(np.concatenate((side_a[2:], side_b, [(-2.28, 0.42), (REAR - ARCH, 0.42)], arc((REAR, axle), ARCH, 170, 10, 14), arc((FRONT, axle), ARCH, 170, 10, 14)))), 0.02), m["dark"], [shrink(glass_, 0.004)], depth=0.022, lip=0, gap=0, both=True, fine=0, grid=0.4)
    for y in (FRONT, REAR):
        wheel_arch(b, m, SIDE, y, axle, ARCH, LOW, 0.50)
    handle(b, m, SIDE, 0.355, 1.02)
    x = float(SIDE.points([(0.25, 1.02)])[0, 0])
    # Broad strip against scratches
    rub = [(0.0, -0.045), (0.010, -0.042), (0.014, -0.030), (0.014, 0.030), (0.010, 0.042), (0.0, 0.045)]
    pieces = [(0.235, 1.105)] + ([(-0.845, 0.165), (REAR + ARCH + 0.055, -0.885)] if right else [(REAR + ARCH + 0.055, 0.195)]) + [(-2.20, REAR - ARCH - 0.05)]
    for start_, end in pieces:
        ys = np.linspace(start_, end, 6)
        b.sweep(SIDE.points(np.stack((ys, np.full(6, 0.60)), 1)), rub, m["plastic"])
    # Mirror on two arms
    base = SIDE.points([(1.23, 1.20), (1.20, 1.10)])
    head = Vector((1.045, 1.20, 1.285))
    b.pipe([Vector(base[0]), head + Vector((-0.02, 0.0, 0.06))], 0.009, m["plastic"], 7)
    b.pipe([Vector(base[1]), head + Vector((-0.02, 0.0, -0.09))], 0.009, m["plastic"], 7)
    b.block(head, (0.155, 0.055, 0.25), m["plastic"], 0.022, (0, 0, -8))
    b.block(head + Vector((-0.003, -0.027, 0)), (0.13, 0.006, 0.222), m["mirror"], 0.002, (0, 0, -8))
    # Indicator on the fender
    x = float(SIDE.points([(1.98, 0.80)])[0, 0])
    b.block((x + 0.002, 1.98, 0.80), (0.018, 0.07, 0.035), m["amber"], 0.006)
    # Fresh air for the load
    if not right:
        flap = rounded([(-1.93, 0.76), (-1.93, 0.90), (-1.77, 0.90), (-1.77, 0.76)], 0.02, 0.06)
        b.panel(SIDE, flap, m["paint"], depth=-0.003, gap=0, lip=0.006)
    wheel(b, m, (0.795, FRONT, RADIUS), RADIUS, 0.195, 0.200, part="wheel_front_{}", style="slots", bolts=5)
    wheel(b, m, (0.795, REAR, RADIUS), RADIUS, 0.195, 0.200, part="wheel_rear_{}", style="slots", bolts=5)


def middle(b, m):
    curve = lambda x: BOW * (x / 0.8) ** 2  # noqa: E731
    # Short bonnet
    edge = 0.785
    right = [(0.1, 1.675), (0.4, 1.655), (0.72, 1.60), *[(edge, y) for y in np.linspace(1.60, 2.13, 8)], *[(edge, v - curve(edge)) for v in (2.265, 2.300, 2.318)]]
    front = [(x, 2.320 - curve(x)) for x in (0.7, 0.55, 0.4, 0.25, 0.1)]
    b.panel(HOOD, clean(mirrored(right + front)), m["paint"], grid=0.12, fine=5)
    b.panel(HOOD, clean(mirrored([(0.1, 1.62), (0.76, 1.56), (0.77, 2.13), (0.1, 2.22)])), m["dark"], depth=0.024, lip=0, gap=0)
    # Two flat ribs along the bonnet
    for x in (-0.42, 0.42):
        ys = np.linspace(1.74, 2.17, 8)
        b.sweep(HOOD.points(np.stack((x * (1 - (ys - 1.74) * 0.05), ys), 1)), [(-0.022, -0.004), (-0.012, 0.005), (0.012, 0.005), (0.022, -0.004)], m["paint"], crease=60)
    # Black band with the headlights
    z0, z1 = 0.690, 0.876
    lamps = [np.array(arc((s * 0.635, 0.783), 0.092, 0, 360, 26)[:-1]) for s in (1, -1)]
    grille = rounded([(-0.480, z0 + 0.018), (-0.480, z1 - 0.018), (0.480, z1 - 0.018), (0.480, z0 + 0.018)], 0.012, 0.08)
    b.panel(NOSE, rounded([(-0.782, z0), (-0.782, z1), (0.782, z1), (0.782, z0)], 0.014, 0.08), m["plastic"], [grille, *lamps], depth=0.0, gap=0.004, lip=0.03)
    for s, name in ((1, "glass_lamp_r"), (-1, "glass_lamp_l")):
        round_lamp(b, m, NOSE, (s * 0.635, 0.783), 0.083, name)
    b.panel(NOSE, mirrored([(0.1, 0.5), (0.77, 0.5), (0.77, 0.88), (0.1, 0.88)]), m["dark"], depth=0.075, lip=0, gap=0)
    for k in range(4):
        z = z0 + 0.018 + (k + 1) * (z1 - z0 - 0.036) / 5
        xs = np.linspace(0.485, -0.485, 11)
        b.sweep(NOSE.points(np.stack((xs, np.full(11, z)), 1), 0.006), [(-0.035, -0.002), (0.0, -0.007), (0.004, 0.0), (0.0, 0.007), (-0.035, 0.009)], m["plastic"])
    for x in (-0.24, 0.0, 0.24):
        b.block((x, float(NOSE.points([(x, 0.78)])[0, 1]) - 0.026, 0.783), (0.012, 0.03, 0.15), m["plastic"], 0.001)
    # Metal between the band and the bumper
    b.panel(NOSE, rounded([(-0.785, 0.46), (-0.785, z0 - 0.0), (0.785, z0 - 0.0), (0.785, 0.46)], 0.003, 0.1), m["paint"], gap=0.003)
    # Bumpers
    half = rounded([(0.915, 1.985), (0.905, 2.12), (0.845, 2.265, 0.10), (0.700, 2.330, 0.10), (0.40, 2.372, 0.3), (0.0, 2.392)], 0.05, 0.08, False, 14)
    b_section = [(-0.06, 0.330), (0.000, 0.330), (0.012, 0.340), (0.018, 0.360), (0.022, 0.500), (0.016, 0.532), (0.004, 0.545), (-0.06, 0.550)]
    bumper(b, m, half, b_section, "plastic")
    for s in (1, -1):
        b.block((s * 0.60, 2.3655, 0.452), (0.20, 0.03, 0.062), m["amber"], 0.008, (0, 0, -s * 8))
        b.block((s * 0.60, 2.359, 0.452), (0.224, 0.03, 0.084), m["dark"], 0.008, (0, 0, -s * 8))
    b.block((0, 2.398, 0.375), (0.78, 0.03, 0.045), m["dark"], 0.008)
    b.block((0, 2.20, 0.30), (1.45, 0.26, 0.08), m["plastic"], 0.03)
    number_plate(b, m, "MU 82 VA", (0, 2.4145, 0.462), True)
    # Roof with pressed ribs
    right = [(0.1, 0.915 - 0.002), *[(x, 0.915 - curve(x)) for x in (0.3, 0.5, 0.62)], (0.688, 0.80), *[(0.681, y) for y in (0.70, 0.5, 0.2, -0.2, -0.7, -1.2, -1.7, -2.05)], (0.684, -2.20), (0.688, -2.262), *[(x, -2.283) for x in (0.6, 0.4, 0.2, 0.1)]]
    b.panel(CAP, clean(mirrored(right)), m["paint"], grid=0.2, fine=5, gap=0.003)
    b.panel(CAP, clean(mirrored([(0.1, 0.87), (0.62, 0.80), (0.64, -2.18), (0.1, -2.2)])), m["dark"], depth=0.03, lip=0, gap=0, both=True)
    for y in np.arange(-1.95, 0.4, 0.34):
        xs = np.linspace(0.58, -0.58, 9)
        b.sweep(CAP.points(np.stack((xs, np.full(9, y)), 1)), [(-0.030, -0.003), (-0.018, 0.006), (0.018, 0.006), (0.030, -0.003)], m["paint"], crease=60)
    # Windscreen
    def bent(x, y):
        return (x, y - curve(x))
    outer = rounded([(0.782, 1.555, 0.04), (0.695, 0.945, 0.05), *[(*bent(x, 1.000), 0.3) for x in (0.5, 0.25, 0, -0.25, -0.5)], (-0.695, 0.945, 0.05), (-0.782, 1.555, 0.04), *[(*bent(x, 1.640), 0.3) for x in (-0.5, -0.25, 0, 0.25, 0.5)]], 0.03, 0.09)
    window(b, m, CAP, outer, "glass_windscreen", 0.022, 0.14)
    frame = clean(mirrored([(0.1, 0.918), *[(x, 0.918 - curve(x)) for x in (0.3, 0.5, 0.62)], (0.689, 0.806), (0.694, 0.86), (0.698, 0.935), (0.5, 0.985 - curve(0.5)), (0.1, 0.988)]))
    b.panel(CAP, frame, m["paint"], gap=0.002, lip=0.01, fine=5)
    b.panel(CAP, frame, m["dark"], depth=0.02, gap=0, lip=0, both=True, fine=5)
    # Cowl
    b.panel(HOOD, clean(mirrored([(0.1, 1.55), (0.5, 1.52), (0.80, 1.46), (0.80, 1.595), (0.4, 1.652), (0.1, 1.672)])), m["plastic"], depth=0.012, gap=0, lip=0.01, both=True)
    for x in (0.62, -0.06):
        wiper(b, m, CAP, (x, 1.60 - curve(x)), None, [(x - 0.62 * k / 6, 1.535 - 0.012 * k - curve(x - 0.62 * k / 6)) for k in range(7)])
    # Rear doors with windows
    for s in (1, -1):
        mir = lambda pts: [(p[0] * s, *p[1:]) for p in pts]  # noqa: E731
        wing = rounded(mir([(0.0, 0.565, 0.0), (0.0, 1.944, 0.0), (0.2, 1.941, 0.2), (0.4, 1.932, 0.3), (0.672, 1.910, 0.04), (0.752, 1.150, 0.2), (0.755, 1.125, 0.02), (0.690, 1.105, 0.03), (0.690, 0.565, 0.03)]), 0.02, 0.12)
        pane = rounded(mir([(0.085, 1.180, 0.05), (0.085, 1.720, 0.05), (0.600, 1.710, 0.05), (0.645, 1.180, 0.05)]), 0.03, 0.1)
        b.panel(TAIL, wing, m["paint"], [pane], fine=6)
        window(b, m, TAIL, pane, f"glass_back_{'r' if s > 0 else 'l'}", 0.018)
        b.panel(TAIL, shrink(wing, 0.012), m["dark"], [shrink(pane, 0.002)], depth=0.024, lip=0, gap=0, both=True, fine=0, grid=0.5)
        # Lamps next to the doors
        for z0, z1, colour in ((0.72, 0.91, "red"), (0.91, 1.095, "amber")):
            b.panel(TAIL, rounded(mir([(0.697, z0), (0.697, z1), (0.781 if z1 < 1.0 else 0.770, z1), (0.785, z0)]), 0.004, 0.08), m[colour], depth=-0.003, gap=0.002, lip=0.02)
        b.panel(TAIL, np.array(mir([(0.69, 0.42), (0.69, 1.11), (0.765, 1.11), (0.79, 0.42)])), m["dark"], depth=0.02, lip=0, gap=0)
        b.panel(TAIL, rounded(mir([(0.697, 0.46), (0.697, 0.718), (0.789, 0.718), (0.791, 0.46)]), 0.003, 0.1), m["paint"], gap=0.002)
        corner = rounded(mir([(0.679, 1.915, 0), (0.6935, 1.905, 0), (0.7055, 1.72, 0), (0.770, 1.10, 0.0), (0.758, 1.10, 0.0), (0.7575, 1.15, 0)]), 0, 0.12)
        b.panel(TAIL, corner, m["paint"], gap=0.001, lip=0.012, round_=0.001)
        for z in (0.61, 1.30, 1.80):
            b.turned((s * (0.694 if z < 1.1 else 0.737 - (z - 1.15) * 0.09), float(TAIL.points([(0.7, z)])[0, 1]) - 0.004, z), [(-0.035, 0.010), (0.035, 0.010)], m["paint"], "z", 8)
    b.block((0.055, -2.365, 1.03), (0.03, 0.03, 0.15), m["plastic"], 0.008)
    b.block((-0.35, -2.362, 0.985), (0.56, 0.03, 0.03), m["plastic"], 0.006)
    number_plate(b, m, "MU 82 VA", (-0.35, -2.358, 0.90), False)
    b.panel(TAIL, mirrored([(0.1, 0.44), (0.70, 0.44), (0.70, 0.562), (0.1, 0.562)]), m["paint"], depth=0.01, lip=0, gap=0)
    half = rounded([(0.915, -2.05), (0.905, -2.25), (0.86, -2.40, 0.06), (0.60, -2.415, 0.2), (0.0, -2.420)], 0.05, 0.1, False, 14)
    bumper(b, m, half, [(-0.08, 0.375), (0.0, 0.375), (0.012, 0.390), (0.014, 0.500), (0.004, 0.520), (-0.08, 0.525)], "plastic", False)
    b.block((0, -2.30, 0.34), (1.5, 0.12, 0.10), m["under"], 0.02)
    # Below
    b.block((0, -0.02, 0.33), (1.56, 2.30, 0.12), m["under"], 0.02)
    b.block((0, 1.70, 0.36), (0.98, 1.10, 0.20), m["under"], 0.03)
    b.block((0, -1.62, 0.38), (0.98, 1.20, 0.16), m["under"], 0.03)
    for y in (FRONT, REAR):
        b.pipe([(-0.72, y, RADIUS), (0.72, y, RADIUS)], 0.04, m["under"], 10)
    b.turned((0, REAR, RADIUS), [(-0.12, 0.05), (-0.07, 0.12), (0.07, 0.12), (0.12, 0.05)], m["under"], sides=16)
    b.pipe([(0.45, -1.8, 0.30), (0.45, -2.25, 0.285), (0.45, -2.40, 0.28)], 0.024, m["steel"], 12)
    b.turned((0.45, -2.402, 0.28), [(0, 0.02), (0.001, 0)], m["dark"], "y", 12)
    # Cab
    b.block((0, 0.65, 0.42), (1.66, 1.0, 0.03), m["cloth"], 0.004)
    b.block((0, 0.04, 1.08), (1.60, 0.03, 1.42), m["dark"], 0.005)
    b.block((0, 1.42, 0.80), (1.60, 0.05, 0.75), m["dark"], 0.01)
    b.block((0, 1.24, 1.03), (1.62, 0.40, 0.22), m["plastic"], 0.06, (10, 0, 0), segments=3)
    b.block((-0.42, 1.12, 1.16), (0.42, 0.20, 0.08), m["plastic"], 0.03)
    seat(b, m, -0.44, 0.50, 0.60, 0.50, 14)
    seat(b, m, 0.32, 0.50, 0.60, 0.86, 14, False)
    b.block((0, 0.45, 0.50), (1.5, 0.52, 0.18), m["cloth"], 0.02)
    steering_wheel(b, m, (-0.44, 0.92, 1.08), 0.205, 45)
    top = Vector(CAP.points([(0, 1.05)])[0])
    b.block(top + Vector((0, -0.10, -0.10)), (0.22, 0.03, 0.07), m["plastic"], 0.012)
    b.pipe([top + Vector((0, 0, -0.015)), top + Vector((0, -0.085, -0.085))], 0.008, m["plastic"], 6)


PAINT = {"color": (0.60, 0.60, 0.57), "roughness": 0.34, "dirt": 0.95, "fade": 0.1, "rust": 0.22, "low": 0.25, "high": 0.80}


def van(paint=None):
    m = materials(paint or PAINT)
    b = Body()
    b.mirror(body_side, m)
    middle(b, m)
    return b


if __name__ == "__main__":
    main_(van, "van", target=(0, 0, 0.95), distance=10.8)
