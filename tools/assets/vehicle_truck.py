"""Light flatbed truck of the seventies with a square cab above the front axle and wooden drop sides.

Real ones of this class (6 to 7.5 t): wheelbase 3.50 m, about 6.1 m long, 2.1 to 2.2 m wide, 2.4 m high, tyres 7.50-16 (0.80 m across),
twin wheels at the rear, loading height about 1 m, drop sides 0.4 m high.
"""
from vehicle_kit import *  # noqa: F403

FRONT, REAR = 2.05, -1.45
RADIUS, ARCH, LOW = 0.40, 0.485, 0.64
CAB = RoundBox((-1.03, 1.42, LOW), (1.03, 3.06, 2.40), 0.105)
SIDE, NOSE, ROOF, BACK = CAB.face("x"), CAB.face("y"), CAB.face("z"), CAB.face("y", -1)
_lean = soft([(0, 0), (1.36, 0), (2.4, 1.0), (3, 1.57)], 0.09)
_narrow = soft([(0, 0.02), (1.0, 0), (1.42, 0), (2.4, 0.075), (3, 0.12)], 0.12)
FLOOR = 1.02
END, HEAD = -3.05, 1.25  # of the bed
WALL = 1.085


def shape(p):
    """The square box gets its form: windscreen that leans back, narrower roof, bent front."""
    ahead = np.clip((p[..., 1] - 1.75) / 1.25, 0, 1.1)
    ahead = ahead * ahead * (3 - 2 * np.minimum(ahead, 1))
    result = np.array(p, float)
    result[..., 0] = p[..., 0] * (1 - _narrow(p[..., 2]))
    result[..., 1] = p[..., 1] - ahead * (0.19 * _lean(p[..., 2]) + 0.075 * p[..., 0] ** 2)
    return result


def cab_side(b, m):
    rim = CAB.rim("x")
    axle = RADIUS
    start = math.degrees(math.asin((LOW - axle) / ARCH))
    arch_ = np.array(arc((FRONT, axle), ARCH, start, 180 - start, 22)[::-1])
    bottom = clean(np.concatenate((resample([(CAB.low[1] + 0.031, LOW), (FRONT - ARCH * math.cos(math.radians(start)), LOW)], 0.12, False)[1:], arch_, resample([(FRONT + ARCH * math.cos(math.radians(start)), LOW), (rim[0][0], LOW)], 0.12, False)[1:-1])))
    door = rounded([(1.60, 0.955, 0.05), (1.60, 2.270, 0.07), (2.790, 2.270, 0.09), (2.790, 1.32, 0.10), (2.690, 0.955, 0.08)], 0.05, 0.10)
    pane = rounded([(1.685, 1.420, 0.05), (1.685, 2.185, 0.06), (2.705, 2.185, 0.07), (2.705, 1.420, 0.05)], 0.05, 0.10)
    b.panel(SIDE, np.concatenate((rim, bottom)), m["paint"], [door], joined=rim, fine=17)
    b.panel(SIDE, door, m["paint"], [pane])
    window(b, m, SIDE, pane, "glass_front_{}", 0.018)
    b.panel(SIDE, rounded([(2.415, 1.43), (2.415, 2.175), (2.392, 2.175), (2.392, 1.43)], 0.002), m["rubber"], depth=-0.002, gap=0, lip=0.012, round_=0.002)
    b.panel(SIDE, shrink(np.concatenate((rim, bottom)), 0.015), m["dark"], [shrink(pane, 0.004)], depth=0.025, lip=0, gap=0, both=True, fine=26, grid=0.4)
    wheel_arch(b, m, SIDE, FRONT, axle, ARCH, LOW, 0.55, lip=0.012)
    # Two pressed lines below the window go around the cab.
    for z in (1.20, 1.245):
        ys = np.linspace(1.50, 2.94, 14)
        ys = ys[(ys < 1.58) | (ys > 2.80) | ((ys > 1.62) & (ys < 2.76))]
        for part_ in (ys[ys < 1.59], ys[(ys > 1.6) & (ys < 2.78)], ys[ys > 2.79]):
            if len(part_) > 1:
                b.sweep(SIDE.points(np.stack((part_, np.full(len(part_), z)), 1)), [(-0.003, -0.012), (0.005, -0.005), (0.005, 0.005), (-0.003, 0.012)], m["paint"], crease=60)
    handle(b, m, SIDE, 1.725, 1.33, 0.15)
    b.block((1.034, 2.90, 1.10), (0.02, 0.10, 0.055), m["amber"], 0.008)
    # Hinges
    for z in (1.10, 1.36):
        b.turned((1.034, 2.795, z), [(-0.035, 0.011), (0.035, 0.011)], m["paint"], "z", 8)
    # Step in front of the wheel arch and rubber on it
    b.block((0.93, 1.50, 0.62), (0.20, 0.15, 0.045), m["under"], 0.01)
    b.block((0.93, 2.80, 0.575), (0.17, 0.32, 0.03), m["steel"], 0.006)
    # Mirror on a bow
    b.pipe([(1.035, 2.80, 2.06), (1.16, 2.90, 2.08), (1.20, 2.92, 2.05), (1.20, 2.92, 1.56), (1.16, 2.90, 1.52), (1.035, 2.80, 1.38)], 0.010, m["plastic"], 7)
    b.block((1.215, 2.905, 1.82), (0.185, 0.045, 0.33), m["plastic"], 0.018, (0, 0, -10))
    b.block((1.212, 2.882, 1.82), (0.158, 0.006, 0.295), m["mirror"], 0.002, (0, 0, -10))


def cab_middle(b, m):
    rim = CAB.rim("y")
    closed = np.concatenate((rim, resample([rim[-1], rim[0]], 0.13, False)[1:-1]))
    screen = rounded([(-0.915, 1.395, 0.07), (-0.905, 2.225, 0.09), (0.905, 2.225, 0.09), (0.915, 1.395, 0.07)], 0.07, 0.10)
    lamps = [np.array(arc((s * 0.765, 0.895), 0.112, 0, 360, 26)[:-1]) for s in (1, -1)]
    grille = rounded([(-0.565, 0.775), (-0.565, 1.015), (0.565, 1.015), (0.565, 0.775)], 0.03, 0.1)
    b.panel(NOSE, closed, m["paint"], [screen, grille, *lamps], joined=rim, fine=17)
    b.panel(NOSE, shrink(closed, 0.015), m["dark"], [shrink(screen, 0.004)], depth=0.085, lip=0, gap=0, both=True, fine=26, grid=0.4)
    window(b, m, NOSE, screen, "glass_windscreen", 0.026)
    for s, name in ((1, "glass_lamp_r"), (-1, "glass_lamp_l")):
        round_lamp(b, m, NOSE, (s * 0.765, 0.895), 0.100, name)
    frame = NOSE.points(grille)
    b.sweep(frame, [(-0.02, -0.010), (0.008, -0.008), (0.011, 0.0), (0.008, 0.008), (-0.02, 0.010)], m["plastic"], closed=True, crease=50, outward=NOSE.normals(grille), up=(0, 0, 1))
    for k in range(7):
        z = 0.775 + (k + 1) * 0.24 / 8
        b.block((0, 3.040, z), (1.12, 0.032, 0.011), m["plastic"], 0.003, (18, 0, 0))
    for x in (-0.28, 0, 0.28):
        b.block((x, 3.030, 0.895), (0.012, 0.03, 0.23), m["plastic"], 0.002)
    for z in (1.20, 1.245):
        xs = np.linspace(0.90, -0.90, 13)
        b.sweep(NOSE.points(np.stack((xs, np.full(13, z)), 1)), [(-0.003, -0.012), (0.005, -0.005), (0.005, 0.005), (-0.003, 0.012)], m["paint"], crease=60)
    for s in (1, -1):
        b.block((s * 0.765, 3.062, 1.085), (0.17, 0.03, 0.055), m["amber"], 0.012)
        # Handles for cleaning the windscreen
        b.pipe([(s * 0.52, 3.055, 1.315), (s * 0.52, 3.095, 1.325), (s * 0.30, 3.095, 1.325), (s * 0.30, 3.055, 1.315)], 0.008, m["plastic"], 6)
    for x in (0.55, -0.20):
        b.turned((x, 3.065, 1.36), [(-0.02, 0.016), (0.012, 0.016), (0.018, 0.01), (0.018, 0)], m["plastic"], "y", 10)
        b.pipe([(x, 3.078, 1.36), (x - 0.16, 3.082, 1.415), (x - 0.30, 3.072, 1.455)], 0.0065, m["plastic"], 6)
        b.pipe([(x - 0.03 - 0.09 * k, 3.066, 1.430 + 0.009 * k) for k in range(7)], 0.006, m["rubber"], 6)
    top = CAB.rim("z")
    b.panel(ROOF, top, m["paint"], joined=top, fine=17, grid=0.2)
    b.panel(ROOF, shrink(top, 0.015), m["cloth"], depth=0.03, lip=0, gap=0, both=True, fine=26, grid=0.4)
    for x in (-0.6, -0.3, 0, 0.3, 0.6):
        ys = np.linspace(1.62, 2.80, 6)
        b.sweep(ROOF.points(np.stack((np.full(6, x), ys), 1)), [(-0.03, -0.003), (-0.018, 0.007), (0.018, 0.007), (0.03, -0.003)], m["paint"], crease=60)
    rim = CAB.rim("y")
    closed = np.concatenate((rim, resample([rim[-1], rim[0]], 0.13, False)[1:-1]))
    pane = rounded([(-0.60, 1.56), (-0.60, 2.12), (0.60, 2.12), (0.60, 1.56)], 0.06, 0.12)
    b.panel(BACK, closed, m["paint"], [pane], joined=rim, fine=17)
    b.panel(BACK, shrink(closed, 0.015), m["dark"], [shrink(pane, 0.004)], depth=0.025, lip=0, gap=0, both=True, fine=26, grid=0.4)
    window(b, m, BACK, pane, "glass_back", 0.018)
    # Inside
    b.block((0, 2.24, 0.93), (1.94, 1.52, 0.03), m["cloth"], 0.004)
    b.block((0, 2.20, 1.08), (0.62, 1.30, 0.32), m["plastic"], 0.06, segments=3)
    b.block((0, 2.84, 1.27), (1.90, 0.28, 0.20), m["plastic"], 0.05, (6, 0, 0), segments=3)
    b.block((-0.50, 2.72, 1.375), (0.42, 0.15, 0.09), m["plastic"], 0.03)
    for x in (-0.53, 0.53):
        seat(b, m, x, 1.98, 1.02, 0.50, 10, False, 0.62)
    steering_wheel(b, m, (-0.53, 2.50, 1.42), 0.235, 62)


def chassis_side(b, m):
    b.block((0.40, -0.15, 0.68), (0.075, 6.0, 0.19), m["under"], 0.012)
    # Springs
    for y, long in ((FRONT, 1.15), (REAR, 1.35)):
        for k in range(4):
            b.block((0.47, y, 0.52 - k * 0.018), (0.075, long - k * 0.24, 0.015), m["under"], 0.001)
        for t in (-0.05, 0.05):
            b.pipe([(0.47, y + t, 0.38), (0.47, y + t, 0.58)], 0.012, m["steel"], 6)
    wheel(b, m, (0.90, FRONT, RADIUS), RADIUS, 0.215, 0.215, part="wheel_front_{}", bolts=6, rim_material="rim")
    wheel(b, m, (0.955, REAR, RADIUS), RADIUS, 0.205, 0.215, part="wheel_rear_{}", bolts=6, rim_material="rim")
    # The inner one of the twin wheels is only rubber that nobody sees well.
    b.turned((0.715, REAR, RADIUS), [(-0.09, 0.215), (-0.10, 0.30), (-0.085, 0.385), (0, 0.40), (0.085, 0.385), (0.10, 0.30), (0.09, 0.215)], m["tyre"], sides=24)
    # Mudguard behind the cab and around the rear wheels
    around = np.array(arc((REAR, RADIUS), 0.475, 12, 168, 14))
    b.sweep(np.column_stack((np.full(15, 0.86), around)), [(-0.24, -0.003), (0.22, -0.003), (0.22, 0.003), (-0.24, 0.003)], m["plastic"], outward=np.repeat([[1.0, 0, 0]], 15, 0))
    b.block((0.86, REAR - 0.475, 0.33), (0.44, 0.012, 0.36), m["rubber"], 0.003)
    # Bed: rails, side walls of boards between steel posts
    b.block((WALL - 0.03, (HEAD + END) / 2, FLOOR - 0.055), (0.07, HEAD - END, 0.10), m["steel"], 0.008)
    for k in range(2):
        for y0, y1 in ((HEAD - 0.05, -0.885), (-0.935, END + 0.05)):
            b.block((WALL, (y0 + y1) / 2, FLOOR + 0.102 + k * 0.198), (0.026, y0 - y1, 0.190), m["planks"], 0.005)
    for y in (HEAD - 0.026, -0.91, END + 0.026):
        b.block((WALL - 0.002, y, FLOOR + 0.17), (0.055, 0.05, 0.46), m["steel"], 0.006)
    for y in (0.95, 0.15, -0.60, -1.25, -2.0, -2.75):
        b.block((WALL + 0.016, y, FLOOR + 0.18), (0.010, 0.055, 0.40), m["steel"], 0.002)
        b.turned((WALL + 0.018, y, FLOOR - 0.030), [(-0.045, 0.016), (0.045, 0.016)], m["steel"], "y", 8)
        for z in (0.09, 0.30):
            b.turned((WALL + 0.021, y, FLOOR + z), [(0, 0.010), (0.005, 0.008), (0.005, 0)], m["steel"], "x", 6)
    # Latches at the posts
    for y in (HEAD - 0.026, -0.91, END + 0.026):
        for t in ((-1, 1) if y == -0.91 else (-1,) if y > 0 else (1,)):
            b.pipe([(WALL + 0.032, y, FLOOR + 0.33), (WALL + 0.036, y + t * 0.035, FLOOR + 0.33), (WALL + 0.036, y + t * 0.045, FLOOR + 0.24)], 0.008, m["steel"], 6)
    # Reflector and lamps
    b.block((WALL + 0.008, 0.45, FLOOR - 0.055), (0.012, 0.09, 0.04), m["amber"], 0.004)
    b.block((0.80, END - 0.03, 0.80), (0.34, 0.05, 0.14), m["plastic"], 0.012)
    b.block((0.89, END - 0.058, 0.80), (0.13, 0.02, 0.105), m["amber"], 0.01)
    b.block((0.74, END - 0.058, 0.80), (0.15, 0.02, 0.105), m["red"], 0.01)


def chassis(b, m):
    half = rounded([(1.02, 2.66), (1.02, 2.94, 0.10), (0.86, 3.085, 0.10), (0.45, 3.125, 0.3), (0.0, 3.135)], 0.06, 0.10, False, 14)
    bumper(b, m, half, [(-0.02, 0.450), (0.0, 0.452), (0.016, 0.475), (0.018, 0.630), (0.0, 0.655), (-0.02, 0.657), (0.004, 0.625), (0.004, 0.480)], "plastic", crease=40)
    number_plate(b, m, "GF 608 T", (0, 3.158, 0.555), True)
    for s in (1, -1):
        b.block((s * 0.42, 3.02, 0.56), (0.07, 0.22, 0.12), m["under"], 0.01)
    b.block((0, 2.30, 0.66), (0.62, 1.35, 0.42), m["under"], 0.08)
    for y in (FRONT, REAR):
        b.pipe([(-0.85, y, RADIUS), (0.85, y, RADIUS)], 0.05, m["under"], 10)
    b.turned((0, REAR, RADIUS), [(-0.20, 0.06), (-0.12, 0.17), (0.12, 0.17), (0.20, 0.06)], m["under"], sides=16)
    b.pipe([(0, 1.7, 0.60), (0, REAR, 0.42)], 0.045, m["under"], 10)
    for y in np.linspace(HEAD - 0.12, END + 0.12, 7):
        b.block((0, y, FLOOR - 0.10), (2.06, 0.06, 0.09), m["under"], 0.006)
    # Fuel tank with straps, battery box, spare wheel
    b.block((0.70, 0.25, 0.63), (0.44, 0.95, 0.38), m["steel"], 0.07, segments=3)
    for y in (0.0, 0.50):
        b.block((0.70, y, 0.63), (0.452, 0.04, 0.392), m["under"], 0.07, segments=3)
    b.turned((0.93, 0.62, 0.72), [(-0.02, 0.045), (0.02, 0.045), (0.028, 0.035), (0.028, 0)], m["plastic"], "x", 14)
    b.block((-0.70, 0.72, 0.65), (0.42, 0.52, 0.34), m["plastic"], 0.02)
    b.block((-0.70, 0.10, 0.68), (0.36, 0.46, 0.22), m["under"], 0.04)
    b.pipe([(-0.25, 1.4, 0.48), (-0.25, 0.4, 0.45), (-0.28, -0.6, 0.45), (-0.62, -0.72, 0.42), (-1.00, -0.74, 0.40)], 0.03, m["steel"], 10)
    b.turned((0, -2.45, 0.46), [(-0.09, 0.215), (-0.10, 0.30), (-0.085, 0.385), (0, 0.40), (0.085, 0.385), (0.10, 0.30), (0.09, 0.215), (0.0, 0.20), (-0.09, 0.215)], m["tyre"], "z", 24)
    # Boards of the floor
    count = 11
    wide = 2.10 / count
    for k in range(count):
        b.block(((k - (count - 1) / 2) * wide, (HEAD + END) / 2, FLOOR - 0.013), (wide - 0.006, HEAD - END - 0.06, 0.030), m["planks"], 0.003)
    # Tailgate and wall at the cab with a frame of steel for long loads
    for k in range(2):
        b.block((0, END + 0.018, FLOOR + 0.102 + k * 0.198), (2.08, 0.026, 0.190), m["planks"], 0.005)
    for x in (-0.80, -0.27, 0.27, 0.80):
        b.block((x, END, FLOOR + 0.18), (0.055, 0.010, 0.40), m["steel"], 0.002)
        b.turned((x, END, FLOOR - 0.03), [(-0.045, 0.016), (0.045, 0.016)], m["steel"], "x", 8)
    b.block((0, END + 0.03, FLOOR - 0.055), (2.18, 0.07, 0.10), m["steel"], 0.008)
    for k in range(3):
        b.block((0, HEAD - 0.018, FLOOR + 0.102 + k * 0.198), (2.08, 0.026, 0.190), m["planks"], 0.005)
    for x in (-1.06, -0.36, 0.36, 1.06):
        b.block((x, HEAD + 0.012, FLOOR + 0.36), (0.05, 0.035, 0.84), m["steel"], 0.006)
    b.block((0, HEAD + 0.012, FLOOR + 0.79), (2.17, 0.05, 0.05), m["steel"], 0.006)
    b.block((0, HEAD + 0.012, FLOOR + 0.66), (2.12, 0.02, 0.03), m["steel"], 0.004)
    number_plate(b, m, "GF 608 T", (0.0, END - 0.045, 0.80), False)
    b.block((0, END - 0.02, 0.80), (0.55, 0.04, 0.15), m["under"], 0.006)
    b.block((0, END + 0.12, 0.56), (1.90, 0.08, 0.10), m["under"], 0.01)
    # Load: steel tubes on squared timber, and a covered pallet
    for y in (-2.65, -1.35, 0.15):
        b.block((-0.45, y, FLOOR + 0.045), (1.00, 0.09, 0.085), m["planks"], 0.006)
    tubes = [(-0.86 + k * 0.118, 0) for k in range(8)] + [(-0.80 + k * 0.118, 0.102) for k in range(6)] + [(-0.62, 0.204)]
    for k, (x, z) in enumerate(tubes):
        y, z = -0.92 - ((k * 37) % 17) * 0.010, FLOOR + 0.147 + z
        b.turned((x, y, z), [(-1.86, 0.049), (-1.86, 0.057), (1.86, 0.057), (1.86, 0.049)], m["steel"], "y", 12)
        for end in (-1.83, 1.83):
            b.turned((x, y, z), [(end, 0.050), (end + 0.001, 0)], m["dark"], "y", 12)
            flip_if(b, (x, y + end * 2, z))


PAINT = {"color": (0.46, 0.16, 0.035), "roughness": 0.46, "dirt": 1.0, "fade": 0.45, "rust": 0.6, "low": 0.55, "high": 1.45}


def truck(paint=None):
    m = materials(paint or PAINT, rust=0.4)
    m["planks"] = skin("planks", (0.27, 0.225, 0.17), 0.88, grain=0.8, dirt=0.4, bump=0.002)
    m["rim"] = skin("rim", (0.36, 0.35, 0.33), 0.55, 0.1, dirt=1.0, rust=0.55, low=0.0, high=0.9)
    b = Body(1)
    b.mirror(cab_side, m)
    cab_middle(b, m)
    warp(b, shape)
    b.mirror(chassis_side, m)
    chassis(b, m)
    return b


if __name__ == "__main__":
    main_(truck, "truck", target=(0, 0, 1.1), distance=14.0)
