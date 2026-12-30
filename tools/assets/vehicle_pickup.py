"""Old pickup of the seventies with a separate bed.

Real ones of this class: 4.29 to 4.61 m long, 1.58 to 1.61 m wide, 1.53 to 1.58 m high, wheelbase 2.53 to 2.79 m, tyres 6.50-14,
bed 1.85 m long.
"""
from vehicle_kit import *  # noqa: F403

FRONT, REAR = 1.53, -1.24
RADIUS, ARCH, LOW = 0.322, 0.375, 0.33
BOW = 0.045

_line = soft([(-3, 1.012), (0.9, 1.012), (2.3, 0.922)], 0.3)
_low = soft([(0.25, 0.748), (0.45, 0.782), (0.72, 0.802), (0.85, 0.806), (1.2, 0.804)], 0.05)
_high = soft([(-0.5, 0.0), (0.0, 0.0), (0.030, 0.018), (0.6, 0.018 + 0.57 * 0.27)], 0.022)
_nose = soft([(0.2, 2.235), (0.62, 2.235), (0.93, 2.215)], 0.05)
_hood = soft([(0.5, 1.115), (1.0, 1.078), (1.9, 1.010), (2.165, 0.975), (2.232, 0.905)], 0.035)
_top = soft([(-0.55, 1.42), (-0.365, 1.512), (-0.15, 1.538), (0.22, 1.538), (0.440, 1.495), (0.980, 1.035), (1.3, 0.76)], 0.075)
_back = soft([(0.3, -0.425), (1.03, -0.425), (1.53, -0.350)], 0.05)


def _side(y, z):
    return _low(z) - _high(z - _line(y)) - 0.035 * np.clip((y - 1.1) / 1.1, 0, None) ** 2


SIDE = Face("x", _side)
NOSE = Face("y", lambda x, z: _nose(z) - BOW * (x / 0.75) ** 2)
HOOD = Face("z", lambda x, y: _hood(y + BOW * (x / 0.75) ** 2) + 0.026 * (1 - (x / 0.72) ** 2) * np.clip((2.24 - y) / 0.3, 0, 1))
CAP = Face("z", lambda x, y: _top(y + BOW * (x / 0.65) ** 2 * np.clip(y / 0.4, 0, 1)) + 0.026 * (1 - (x / 0.6) ** 2))
BACK = Face("y", lambda x, z: _back(z) + 0.02 * (x / 0.7) ** 2, -1)
_bed = soft([(0.30, 0.758), (0.50, 0.785), (0.72, 0.800), (0.85, 0.804), (1.1, 0.800)], 0.04)
BED = Face("x", lambda y, z: _bed(z))

CREASE = np.concatenate([[(y, _line(y) + t) for y in np.arange(-0.4, 2.2, 0.07)] for t in (-0.05, -0.022, -0.004, 0.012, 0.030, 0.054)] + [[(y, z) for y in np.arange(-0.4, 2.2, 0.12)] for z in (0.40, 0.50, 0.67, 0.77, 0.90)])
GATE = -2.235


def pillar(y):
    return 1.055 + (0.905 - y) * 0.845


def body_side(b, m):
    lamp = lines([(2.135, 0.50), (2.135, 0.62), (2.135, 0.845)], [2, 4])
    bend = np.array([(2.130, 0.876), (2.118, 0.899), (2.098, 0.916)])
    fender = np.array([(y, _line(y) - 0.006) for y in np.linspace(2.06, 0.80, 16)])
    side = np.concatenate((lamp, bend, fender))
    curve = lambda x: BOW * (x / 0.75) ** 2  # noqa: E731
    nose = lines([(0.722, 0.50), (0.722, 0.62), (0.722, 0.845)], [2, 4])
    hood = np.array([(0.720, v - curve(0.72)) for v in (2.222, 2.200, 2.168)] + [(0.720, y) for y in np.linspace(2.06, 0.80, 16)])
    a, c = edge_of(SIDE, side, (0.3, 1)), together(edge_of(NOSE, nose, (1, 0)), edge_of(HOOD, hood, (1, 0)))
    b.strip(a, c, m["paint"], 6)
    b.hem(pick(c, 6, None), m["paint"])
    b.strip(a, c, m["dark"], 4, shift=(-0.018, -0.02, -0.018), both=True)
    # Cab
    up = lines([(0.905, pillar(0.905)), (0.445, pillar(0.445))], [10])
    turn_ = np.array([(0.412, 1.466), (0.370, 1.481), (0.320, 1.4885), (0.26, 1.490)])
    rail = lines([(0.18, 1.490), (-0.19, 1.488)], [6])
    back = np.array([(-0.245, 1.482), (-0.285, 1.466), (-0.312, 1.440), (-0.326, 1.408)])
    down = lines([(-0.332, 1.36), (-0.385, 1.04), (-0.388, 0.80), (-0.388, 0.40)], [5, 3, 3])
    side_b = np.concatenate((up, turn_, rail, back, down))
    screen = np.concatenate((lines([(0.688, 0.905), (0.600, 0.425)], [10]), [(0.596, 0.385), (0.593, 0.345), (0.591, 0.30), (0.590, 0.25)], lines([(0.590, 0.18), (0.590, -0.19)], [6]), [(0.591, -0.245), (0.594, -0.29), (0.598, -0.325)]))
    rear = np.concatenate(([(0.604, 1.478)], lines([(0.615, 1.36), (0.690, 1.04), (0.720, 0.80), (0.720, 0.40)], [5, 3, 3])))
    a = edge_of(SIDE, side_b, np.array([(1, 1)] * 12 + [(0, 1)] * 10 + [(-1, 0.5)] * (len(side_b) - 22)))
    c = together(edge_of(CAP, screen, (1, 0)), edge_of(BACK, rear, (1, 0)))
    b.strip(a, c, m["paint"], 7)
    b.hem(pick(c, 0, 24), m["paint"])
    b.strip(pick(a, 0, 14), pick(c, 0, 14), m["dark"], 4, shift=(-0.018, -0.03, -0.018), both=True)
    b.strip(pick(a, 13, None), pick(c, 13, None), m["dark"], 4, shift=(-0.018, 0.02, -0.018), both=True)

    axle = RADIUS
    start = math.degrees(math.asin((LOW - axle) / ARCH))
    arch_ = arc((FRONT, axle), ARCH, start, 180 - start, 26)[::-1]
    edge = 0.875  # between fender and door
    fender_ = clean(np.concatenate((side[2:-1], resample([(edge, 0.995), (edge, LOW)], 0.12, False), arch_, resample([(1.93, LOW), (2.08, 0.36), (2.135, 0.44), (2.135, 0.56)], 0.1, False))))
    b.panel(SIDE, fender_, m["paint"], joined=side[2:-1], creases=CREASE)
    door = rounded([(edge, 0.385, 0.03), (edge, pillar(edge) - 0.045, 0.0), (0.425, pillar(0.425) - 0.052, 0.05), (0.33, 1.450, 0.07), (-0.285, 1.450, 0.05), (-0.330, 1.10, 0.2), (-0.330, 0.385, 0.03)], 0.03, 0.08)
    cab = clean(np.concatenate((side_b, [(-0.388, LOW), (edge, LOW), (edge, 0.385 + 0.03)], shrink(door, 0)[:0], lines([(edge, 0.385), (0.75, 0.385)], [1])[:0])))
    # The cab is what is left around the door.
    bottom = np.array([p for p in door if p[1] < 0.42 and p[0] < edge - 0.031])
    ring_ = np.roll(door, -int(np.argmin(np.abs(door[:, 0] - edge) + np.abs(door[:, 1] - 0.42))), axis=0)
    notch = ring_[::-1]
    cab = clean(np.concatenate((side_b, resample([(-0.388, LOW), (edge, LOW)], 0.15, False), notch, [(edge, 1.008), (0.89, 1.03)])))
    b.panel(SIDE, cab, m["paint"], joined=side_b, creases=CREASE)
    glass_ = rounded([(0.775, 1.052, 0.02), (0.402, pillar(0.402) - 0.100, 0.045), (0.32, 1.405, 0.07), (-0.235, 1.405, 0.05), (-0.272, 1.058, 0.03)], 0.03, 0.08)
    b.panel(SIDE, door, m["paint"], [glass_], creases=CREASE)
    window(b, m, SIDE, glass_, "glass_front_{}", 0.013)
    # Little window in front that turns
    b.panel(SIDE, rounded([(0.520, 1.055), (0.497, 1.325), (0.478, 1.342), (0.500, 1.055)], 0.002), m["chrome"], depth=-0.001, gap=0, lip=0.01, round_=0.002)
    b.panel(SIDE, shrink(clean(np.concatenate((side_b, [(-0.388, LOW + 0.02), (0.85, LOW + 0.02), (0.85, 1.0)]))), 0.02), m["dark"], [shrink(glass_, 0.004)], depth=0.022, lip=0, gap=0, both=True, fine=0, grid=0.4)
    b.panel(SIDE, shrink(clean(np.concatenate((side, [(0.84, 0.9), (0.84, 0.36)], arc((FRONT, axle), ARCH, 170, 10, 14), [(2.10, 0.42)]))), 0.016), m["dark"], depth=0.02, lip=0, gap=0, both=True, fine=0, grid=0.4)
    wheel_arch(b, m, SIDE, FRONT, axle, ARCH, LOW, 0.44)
    # Chrome strip along the crease, broken by the door
    strip_ = [(0.0, -0.009), (0.006, -0.008), (0.0085, 0.0), (0.006, 0.008), (0.0, 0.009)]
    for y0, y1 in ((-0.316, edge - 0.014), (edge + 0.014, 2.09)):
        ys = np.linspace(y0, y1, 8)
        b.sweep(SIDE.points(np.stack((ys, _line(ys) - 0.105), 1)), strip_, m["chrome"])
    # Handle with a button
    x = float(SIDE.points([(-0.20, 0.955)])[0, 0])
    b.pipe([(x - 0.004, -0.125, 0.955), (x + 0.026, -0.140, 0.955), (x + 0.028, -0.235, 0.955), (x - 0.004, -0.262, 0.955)], 0.0075, m["chrome"], 7)
    b.turned((x, -0.285, 0.955), [(-0.004, 0.012), (0.012, 0.012), (0.014, 0.009), (0.014, 0)], m["chrome"], sides=12)
    # Mirror on the door
    foot = Vector(SIDE.points([(0.70, 1.02)])[0])
    head = foot + Vector((0.135, 0.03, 0.150))
    b.pipe([foot, foot + Vector((0.05, 0.01, 0.045)), head + Vector((-0.02, 0.0, -0.045))], 0.0065, m["chrome"], 7)
    b.turned(foot, [(-0.006, 0.02), (0.006, 0.018), (0.012, 0.008), (0.012, 0)], m["chrome"], sides=12)
    b.turned(head, [(-0.012, 0.0), (-0.0115, 0.060), (-0.004, 0.066), (0.010, 0.058), (0.028, 0.030), (0.033, 0.0)], m["chrome"], "y", 20)
    b.turned(head + Vector((0, -0.0125, 0)), [(0.0, 0.058), (-0.0005, 0.0)], m["mirror"], "y", 20)
    # Step under the door and indicator on the fender
    x = float(SIDE.points([(1.98, 0.78)])[0, 0])
    b.block((x + 0.002, 1.985, 0.735), (0.018, 0.05, 0.032), m["amber"], 0.006)

    # ----- Bed -----
    top = 0.985
    arch_ = arc((REAR, axle), ARCH, start, 180 - start, 26)[::-1]
    wall = clean(np.concatenate((resample([(-0.455, 0.40), (-0.455, top), (GATE + 0.012, top), (GATE + 0.012, 0.46), (GATE + 0.07, LOW + 0.03)], 0.15, False), [(p[0], p[1]) for p in arch_], resample([(REAR + ARCH + 0.04, LOW), (-0.50, LOW)], 0.12, False))))
    lines_ = np.array([(y, z) for z in (0.41, 0.54, 0.67, 0.76, 0.81, 0.90) for y in np.arange(-2.2, -0.45, 0.12)])
    b.panel(BED, wall, m["paint"], creases=lines_)
    b.sweep(BED.points(np.stack((np.linspace(GATE + 0.02, -0.465, 8), np.full(8, 0.907)), 1)), strip_, m["chrome"])
    b.panel(BED, shrink(wall, 0.01), m["paint"], depth=0.020, lip=0, gap=0, both=True, fine=0, grid=0.4)
    wheel_arch(b, m, BED, REAR, axle, ARCH, LOW, 0.44)
    # Round rail on top
    b.sweep([(0.800, GATE + 0.012, top), (0.800, -1.2, top), (0.800, -0.455, top)], [(-0.050, -0.012), (-0.050, 0.010), (-0.042, 0.020), (0.004, 0.020), (0.012, 0.010), (0.012, -0.010), (0.004, -0.018), (-0.02, -0.018)], m["paint"], crease=50)
    for y in np.arange(-2.05, -0.5, 0.31):
        low = 0.80 if abs(y - REAR) < 0.46 else 0.60
        b.block((0.767, y, (low + 0.98) / 2), (0.024, 0.045, 0.98 - low), m["paint"], 0.004)
    # Hooks for a rope
    for y in (-1.95, -1.24, -0.62):
        x = float(BED.points([(y, 0.865)])[0, 0])
        b.pipe([(x - 0.004, y - 0.035, 0.875), (x + 0.02, y - 0.03, 0.862), (x + 0.02, y + 0.03, 0.862), (x - 0.004, y + 0.035, 0.875)], 0.005, m["steel"], 6)
    # House of the wheel inside of the bed
    b.block((0.655, REAR, 0.68), (0.21, 0.86, 0.26), m["paint"], 0.05, segments=3)
    b.block((0.738, GATE + 0.035, 0.72), (0.112, 0.07, 0.53), m["paint"], 0.008)
    # Lamps at the end of the walls
    b.block((0.752, GATE - 0.008, 0.70), (0.072, 0.034, 0.17), m["chrome"], 0.012)
    b.block((0.752, GATE - 0.022, 0.672), (0.056, 0.03, 0.094), m["red"], 0.010)
    b.block((0.752, GATE - 0.022, 0.751), (0.056, 0.03, 0.050), m["amber"], 0.010)
    # Chain of the tailgate
    wheel(b, m, (0.700, FRONT, RADIUS), RADIUS, 0.165, 0.187, part="wheel_front_{}", style="plain", bolts=6)
    wheel(b, m, (0.700, REAR, RADIUS), RADIUS, 0.165, 0.187, part="wheel_rear_{}", style="plain", bolts=6)


def middle(b, m):
    curve = lambda x: BOW * (x / 0.75) ** 2  # noqa: E731
    edge = 0.720
    right = [(0.1, 0.965), (0.4, 0.95), (0.62, 0.92), *[(edge, y) for y in np.linspace(0.895, 2.06, 9)], *[(edge, v - curve(edge)) for v in (2.168, 2.200, 2.222)]]
    front = [(x, 2.226 - curve(x)) for x in (0.65, 0.5, 0.35, 0.2, 0.1)]
    b.panel(HOOD, clean(mirrored(right + front)), m["paint"], grid=0.12, fine=5)
    b.panel(HOOD, clean(mirrored([(0.1, 0.93), (0.70, 0.88), (0.70, 2.06), (0.1, 2.14)])), m["dark"], depth=0.024, lip=0, gap=0)
    ys = np.linspace(1.02, 2.14, 10)
    b.sweep(HOOD.points(np.stack((np.zeros(10), ys), 1)), [(-0.035, -0.004), (-0.012, 0.008), (0.012, 0.008), (0.035, -0.004)], m["paint"], crease=60)
    # Face: pressed frame in the colour of the car, chrome grille, round lamps
    z0, z1 = 0.625, 0.888
    grille = rounded([(-0.445, z0 + 0.030), (-0.445, z1 - 0.026), (0.445, z1 - 0.026), (0.445, z0 + 0.030)], 0.02, 0.08)
    lamps = [np.array(arc((s * 0.580, 0.762), 0.099, 0, 360, 26)[:-1]) for s in (1, -1)]
    b.panel(NOSE, rounded([(-0.718, 0.47), (-0.718, z1), (0.718, z1), (0.718, 0.47)], 0.01, 0.08), m["paint"], [grille, *lamps], gap=0.004, lip=0.03)
    b.panel(NOSE, mirrored([(0.1, 0.5), (0.70, 0.5), (0.70, 0.88), (0.1, 0.88)]), m["dark"], depth=0.080, lip=0, gap=0)
    for s, name in ((1, "glass_lamp_r"), (-1, "glass_lamp_l")):
        round_lamp(b, m, NOSE, (s * 0.580, 0.762), 0.088, name)
    frame = NOSE.points(grille)
    b.sweep(frame, [(-0.012, -0.007), (0.006, -0.006), (0.009, 0.0), (0.006, 0.006), (-0.012, 0.007)], m["chrome"], closed=True, crease=50, outward=NOSE.normals(grille), up=(0, 0, 1))
    for k in range(6):
        z = z0 + 0.030 + (k + 1) * (z1 - z0 - 0.056) / 7
        xs = np.linspace(0.44, -0.44, 9)
        b.sweep(NOSE.points(np.stack((xs, np.full(9, z)), 1), 0.012), [(-0.02, -0.004), (0.0, -0.005), (0.004, 0.0), (0.0, 0.005), (-0.02, 0.004)], m["chrome"])
    for x in (-0.22, 0.0, 0.22):
        b.block((x, float(NOSE.points([(x, 0.75)])[0, 1]) - 0.018, 0.757), (0.010, 0.02, 0.20), m["steel"], 0.001)
    for s in (1, -1):
        b.block((s * 0.60, 2.192, 0.622 - 0.03), (0.13, 0.03, 0.05), m["amber"], 0.010, (0, 0, -s * 4))
    # Steel bumpers
    half = rounded([(0.800, 2.02), (0.800, 2.18, 0.07), (0.70, 2.262, 0.08), (0.4, 2.292, 0.3), (0.0, 2.302)], 0.06, 0.08, False, 14)
    bumper(b, m, half, [(-0.012, 0.415), (0.0, 0.420), (0.014, 0.445), (0.014, 0.525), (0.0, 0.550), (-0.012, 0.555), (0.004, 0.523), (0.004, 0.447)], "chrome", crease=40)
    for s in (1, -1):
        b.block((s * 0.32, 2.315, 0.487), (0.045, 0.045, 0.17), m["chrome"], 0.014)
        b.block((s * 0.36, 2.21, 0.47), (0.06, 0.18, 0.05), m["under"], 0.006)
    number_plate(b, m, "FD 53 OS", (0, 2.323, 0.470), True)
    # Roof
    right = [(0.1, 0.395), *[(x, 0.396 - curve(x) * 1.33) for x in (0.3, 0.48, 0.56)], (0.5915, 0.33), *[(0.586, y) for y in (0.20, 0.0, -0.19)], (0.590, -0.29), (0.594, -0.325), *[(x, -0.352) for x in (0.5, 0.3, 0.1)]]
    b.panel(CAP, clean(mirrored(right)), m["paint"], grid=0.13, fine=5, gap=0.003)
    b.panel(CAP, clean(mirrored([(0.1, 0.36), (0.54, 0.31), (0.54, -0.28), (0.1, -0.31)])), m["cloth"], depth=0.028, lip=0, gap=0, both=True, fine=4)

    def bent(x, y):
        return (x, y - BOW * (x / 0.65) ** 2)
    frame = rounded([(0.6800, 0.895, 0.02), (0.5945, 0.385, 0.0), *[(*bent(x, 0.398), 0) for x in (0.54, 0.4, 0.2, 0, -0.2, -0.4, -0.54)], (-0.5945, 0.385, 0.0), (-0.6800, 0.895, 0.02), *[(*bent(x, 0.955), 0.3) for x in (-0.45, -0.2, 0, 0.2, 0.45)]], 0.02, 0.08)
    outer = rounded([(0.655, 0.868, 0.06), (0.572, 0.432, 0.06), *[(*bent(x, 0.448), 0.3) for x in (0.4, 0.2, 0, -0.2, -0.4)], (-0.572, 0.432, 0.06), (-0.655, 0.868, 0.06), *[(*bent(x, 0.918), 0.3) for x in (-0.4, -0.2, 0, 0.2, 0.4)]], 0.03, 0.08)
    b.panel(CAP, frame, m["paint"], [outer], gap=0.003, lip=0.01, fine=6)
    b.panel(CAP, shrink(frame, 0.004), m["dark"], [shrink(outer, 0.002)], depth=0.016, gap=0, lip=0, both=True, fine=6)
    window(b, m, CAP, outer, "glass_windscreen", 0.018, 0.14)
    # Cowl with slots
    b.panel(HOOD, clean(mirrored([(0.1, 0.86), (0.5, 0.83), (0.73, 0.78), (0.722, 0.89), (0.4, 0.948), (0.1, 0.963)])), m["paint"], depth=0.004, gap=0, lip=0.01)
    for x in (0.40, -0.16):
        wiper(b, m, CAP, (x, 0.925), None, [(x + 0.03 - 0.42 * k / 6, 0.872 - 0.004 * k) for k in range(7)])
    # Rear wall of the cab
    wall = rounded([(0.712, 0.42), (0.713, 0.80), (0.684, 1.04), (0.612, 1.36), (0.600, 1.482, 0.02), (-0.600, 1.482, 0.02), (-0.612, 1.36), (-0.684, 1.04), (-0.713, 0.80), (-0.712, 0.42)], 0.05, 0.12)
    wall = rounded([(0.712, 0.42, 0), (0.713, 0.80, 0.1), (0.684, 1.04, 0.1), (0.609, 1.36, 0.1), (0.598, 1.480, 0), (0.4, 1.494, 0), (0.2, 1.503, 0), (0, 1.506, 0), (-0.2, 1.503, 0), (-0.4, 1.494, 0), (-0.598, 1.480, 0), (-0.609, 1.36, 0.1), (-0.684, 1.04, 0.1), (-0.713, 0.80, 0.1), (-0.712, 0.42, 0)], 0.0, 0.12)
    pane = rounded([(0.545, 1.110, 0.05), (0.490, 1.405, 0.05), (-0.490, 1.405, 0.05), (-0.545, 1.110, 0.05)], 0.03, 0.1)
    b.panel(BACK, wall, m["paint"], [pane], gap=0.003, fine=6)
    b.panel(BACK, shrink(wall, 0.01), m["dark"], [shrink(pane, 0.002)], depth=0.022, lip=0, gap=0, both=True, fine=0, grid=0.5)
    window(b, m, BACK, pane, "glass_back", 0.016)
    # ----- Bed -----
    near, far = -0.480, GATE + 0.045
    b.block((0, (near + far) / 2, 0.61), (1.20, near - far, 0.03), m["planks"], 0.004)
    for s in (1, -1):
        # Next to the wheels there is no floor, but their houses.
        for y0, y1 in ((near, REAR + 0.41), (REAR - 0.41, far)):
            b.block((s * 0.677, (y0 + y1) / 2, 0.61), (0.154, y0 - y1, 0.03), m["planks"], 0.004)
    for k in range(-3, 4):
        b.block((k * 0.150, (near + far) / 2, 0.628), (0.045, near - far, 0.012), m["paint"], 0.003)
    front = Face("y", lambda x, z: np.full_like(x, -0.452))
    plain = rounded([(-0.78, 0.44), (-0.78, 1.0), (0.78, 1.0), (0.78, 0.44)], 0.01, 0.2)
    b.panel(front, plain, m["paint"], gap=0, lip=0.02)
    b.panel(Face("y", lambda x, z: np.full_like(x, -0.474), -1), plain, m["paint"], gap=0, lip=0.02)
    b.sweep([(0.76, -0.463, 1.0), (0, -0.463, 1.0), (-0.76, -0.463, 1.0)], [(-0.022, -0.015), (-0.022, 0.012), (0.022, 0.012), (0.022, -0.015)], m["paint"], crease=50)
    # Tailgate with a pressed frame
    face = Face("y", lambda x, z: np.full_like(x, GATE - 0.004), -1)
    outline = rounded([(-0.690, 0.485), (-0.690, 0.980), (0.690, 0.980), (0.690, 0.485)], 0.012, 0.1)
    b.panel(face, outline, m["paint"], lip=0.03)
    ring_ = rounded([(-0.630, 0.560), (-0.630, 0.905), (0.630, 0.905), (0.630, 0.560)], 0.05, 0.12)
    b.sweep(face.points(ring_), [(-0.004, -0.016), (0.006, -0.007), (0.006, 0.007), (-0.004, 0.016)], m["paint"], closed=True, crease=60, outward=face.normals(ring_), up=(0, 0, 1))
    b.panel(Face("y", lambda x, z: np.full_like(x, GATE + 0.032)), outline, m["paint"], gap=0, lip=0.03)
    b.sweep([(0.688, GATE + 0.014, 0.98), (0, GATE + 0.014, 0.98), (-0.688, GATE + 0.014, 0.98)], [(-0.020, -0.012), (-0.022, 0.008), (-0.012, 0.018), (0.012, 0.018), (0.022, 0.008), (0.020, -0.012)], m["paint"], crease=50)
    for s in (1, -1):
        b.turned((s * 0.705, GATE - 0.004, 0.945), [(-0.02, 0.013), (0.018, 0.013)], m["steel"], "x", 10)
        b.pipe([(s * 0.700, GATE - 0.006, 0.93), (s * 0.716, GATE + 0.0, 0.88), (s * 0.722, GATE + 0.005, 0.80)], 0.006, m["steel"], 6)
        b.turned((s * 0.50, GATE - 0.012, 0.485), [(-0.05, 0.014), (0.05, 0.014)], m["steel"], "x", 10)
    number_plate(b, m, "FD 53 OS", (-0.36, GATE - 0.045, 0.425), False)
    b.block((-0.36, GATE - 0.030, 0.425), (0.54, 0.02, 0.13), m["under"], 0.004)
    b.sweep([(0.60, GATE - 0.075, 0.49), (0, GATE - 0.075, 0.49), (0.0, GATE - 0.075, 0.49)][:2], [(-0.02, -0.045), (0.02, -0.045), (0.02, 0.045), (-0.02, 0.045)], m["chrome"]) if False else None
    b.block((0, GATE + 0.05, 0.445), (1.42, 0.05, 0.08), m["paint"], 0.008)
    # Load: a spare wheel and a few boards
    spare = Body()
    wheel(spare, m, (0, 0, 0), RADIUS, 0.165, 0.187, style="plain", bolts=6)
    turn_ = np.array([[0, 0, -1], [0, 1, 0], [1, 0, 0]], float)
    for points, faces, corner, material, uv in spare.parts["body"]:
        b.parts["body"].append((points @ turn_.T + np.array((-0.18, -0.90, 0.722)), faces, corner @ turn_.T, material, uv))
    for k, (x, y, turned_) in enumerate(((0.36, -1.32, 1.5), (0.485, -1.36, -1.0), (0.42, -1.30, 3.0))):
        b.block((x, y, 0.650 + (0.026 if k == 2 else 0)), (0.115, 1.55, 0.024), m["planks"], 0.003, (0, 0, turned_))
    # Frame, axles, exhaust
    for s in (1, -1):
        b.block((s * 0.37, 0.0, 0.42), (0.07, 4.3, 0.10), m["under"], 0.01)
        for k in range(3):
            b.block((s * 0.50, REAR, 0.375 - k * 0.012), (0.055, 1.15 - k * 0.24, 0.010), m["under"], 0.001)
    b.block((0, 1.50, 0.46), (0.60, 0.75, 0.30), m["under"], 0.05)
    b.block((0, 0.25, 0.375), (1.40, 1.15, 0.06), m["under"], 0.01)
    b.pipe([(0, 1.2, 0.42), (0, REAR, 0.33)], 0.032, m["under"], 10)
    b.turned((0, REAR, RADIUS), [(-0.13, 0.05), (-0.08, 0.125), (0.08, 0.125), (0.13, 0.05)], m["under"], sides=16)
    for y in (FRONT, REAR):
        b.pipe([(-0.66, y, RADIUS), (0.66, y, RADIUS)], 0.038, m["under"], 10)
    b.block((-0.55, -0.62, 0.42), (0.26, 0.24, 0.16), m["under"], 0.03)
    b.pipe([(0.22, 0.6, 0.33), (0.22, -0.8, 0.33), (0.26, -1.5, 0.42), (0.52, -1.95, 0.35), (0.52, -2.24, 0.33)], 0.02, m["steel"], 10)
    # Cab inside
    b.block((0, 0.25, 0.44), (1.44, 1.2, 0.03), m["cloth"], 0.004)
    b.block((0, 0.93, 0.72), (1.42, 0.04, 0.58), m["dark"], 0.01)
    b.block((0, 0.76, 0.95), (1.44, 0.26, 0.16), m["paint"], 0.05, (8, 0, 0), segments=3)
    b.block((-0.34, 0.66, 0.985), (0.34, 0.12, 0.09), m["plastic"], 0.02)
    b.block((0, 0.02, 0.62), (1.34, 0.52, 0.18), m["cloth"], 0.05, (4, 0, 0), segments=3)
    b.block((0, -0.235, 0.89), (1.34, 0.13, 0.50), m["cloth"], 0.05, (10, 0, 0), segments=3)
    b.pipe([(0.02, 0.60, 0.46), (0.0, 0.46, 0.86)], 0.008, m["chrome"], 6)
    b.block((0.0, 0.455, 0.87), (0.045, 0.045, 0.045), m["rubber"], 0.02)
    steering_wheel(b, m, (-0.35, 0.44, 0.985), 0.205, 32)
    top = Vector(CAP.points([(0, 0.46)])[0])
    b.block(top + Vector((0, -0.07, -0.075)), (0.20, 0.025, 0.055), m["plastic"], 0.01)
    b.pipe([top + Vector((0, 0, -0.015)), top + Vector((0, -0.06, -0.065))], 0.007, m["chrome"], 6)


PAINT = {"color": (0.095, 0.20, 0.165), "roughness": 0.50, "dirt": 1.0, "fade": 0.55, "rust": 0.85, "low": 0.25, "high": 0.85}


def pickup(paint=None):
    m = materials(paint or PAINT, rust=0.55)
    m["planks"] = skin("planks", (0.30, 0.22, 0.14), 0.85, grain=0.8, dirt=0.4, bump=0.002)
    b = Body()
    b.mirror(body_side, m)
    middle(b, m)
    return b


if __name__ == "__main__":
    main_(pickup, "pickup", target=(0, 0, 0.72), distance=10.0)
