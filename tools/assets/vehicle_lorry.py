"""Old lorry of the sixties with a short bonnet, round wings, a split windscreen and a canvas over its load.

Real ones of this class (short bonnet, 7 to 9 t): wheelbase 3.6 to 4.2 m, 2.2 to 2.35 m wide, cab 2.45 m high, tyres 8.25-20 (0.94 m across),
twin wheels at the rear, loading height 1.1 to 1.2 m. This one is short, so that it fits where the old one stood.
"""
from vehicle_kit import *  # noqa: F403

FRONT, REAR = 2.40, -1.55
RADIUS, LOW = 0.47, 0.76
CAB = RoundBox((-1.01, 0.76, LOW), (1.01, 2.02, 2.46), 0.15)
SIDE, WALL_, ROOF, BACK = CAB.face("x"), CAB.face("y"), CAB.face("z"), CAB.face("y", -1)
HOOD = RoundBox((-0.62, 1.70, 0.80), (0.62, 3.13, 1.50), 0.17)
CHEEK, NOSE, LID = HOOD.face("x"), HOOD.face("y"), HOOD.face("z")
FLOOR, HEAD, END, WALL = 1.13, 0.60, -3.20, 1.065
BOWS = (0.55, -0.37, -1.29, -2.21, -3.13)
_lean = soft([(0, 0), (1.48, 0), (2.5, 1.0), (3, 1.5)], 0.10)


def cab_shape(p):
    """The windscreen leans back and the roof is narrower than the doors."""
    result, ahead = np.array(p, float), np.clip((p[..., 1] - 0.9) / 1.1, 0, 1.2)
    result[..., 0] = p[..., 0] * (1 - 0.075 * _lean(p[..., 2]))
    result[..., 1] = p[..., 1] - ahead * (0.20 * _lean(p[..., 2]) + 0.05 * p[..., 0] ** 2) + 0.03 * _lean(p[..., 2]) * (1 - np.clip(ahead, 0, 1))
    return result


def hood_shape(p):
    """The bonnet gets narrower and lower towards the round nose."""
    result, t = np.array(p, float), np.clip((p[..., 1] - 1.9) / 1.25, 0, 1.1)
    result[..., 0] = p[..., 0] * (1 - 0.17 * t * t)
    result[..., 1] = p[..., 1] - 0.10 * t * (p[..., 0] / 0.62) ** 2 - 0.05 * t * np.clip((p[..., 2] - 0.8) / 0.7, 0, 1.2) ** 2
    result[..., 2] = p[..., 2] - np.clip((p[..., 2] - 0.8) / 0.7, 0, 1.2) * (0.13 * t * t - 0.03 * (1 - (p[..., 0] / 0.62) ** 2))
    return result


def around(rim):
    """A side with a straight lower edge."""
    return np.concatenate((rim, resample([rim[-1], rim[0]], 0.13, False)[1:-1]))


def cab_side(b, m):
    rim = CAB.rim("x")
    whole = around(rim)
    door = rounded([(0.905, 0.80, 0.05), (0.905, 2.285, 0.10), (1.865, 2.285, 0.12), (1.865, 0.80, 0.05)], 0.05, 0.10)
    pane = rounded([(0.985, 1.545, 0.06), (0.985, 2.195, 0.08), (1.785, 2.195, 0.09), (1.785, 1.545, 0.06)], 0.05, 0.10)
    b.panel(SIDE, whole, m["paint"], [door], joined=rim, fine=17)
    b.panel(SIDE, door, m["paint"], [pane])
    window(b, m, SIDE, pane, "glass_front_{}", 0.020)
    b.panel(SIDE, rounded([(1.545, 1.56), (1.545, 2.185), (1.522, 2.185), (1.522, 1.56)], 0.002), m["rubber"], depth=-0.002, gap=0, lip=0.012, round_=0.002)
    b.panel(SIDE, shrink(whole, 0.015), m["dark"], [shrink(pane, 0.004)], depth=0.025, lip=0, gap=0, both=True, fine=26, grid=0.4)
    # Pressed line below the window
    ys = np.linspace(0.925, 1.845, 10)
    b.sweep(SIDE.points(np.stack((ys, np.full(10, 1.455)), 1)), [(-0.003, -0.022), (0.009, -0.010), (0.009, 0.010), (-0.003, 0.022)], m["cream"], crease=60)
    # Handle, hinges, step and the mirror on its bow
    x = 1.01
    b.turned((x, 1.03, 1.36), [(-0.004, 0.026), (0.010, 0.024), (0.020, 0.012), (0.030, 0.012), (0.030, 0)], m["chrome"], sides=14)
    b.pipe([(x + 0.026, 1.03, 1.36), (x + 0.034, 1.08, 1.36), (x + 0.030, 1.16, 1.352)], 0.010, m["chrome"], 8)
    for z in (0.98, 1.34, 1.66):
        b.turned((x + 0.004, 1.872, z), [(-0.045, 0.013), (0.045, 0.013)], m["paint"], "z", 10)
    b.pipe([(x, 1.90, 2.02), (1.15, 2.00, 2.05), (1.17, 2.02, 2.00), (1.17, 2.02, 1.62), (1.14, 1.99, 1.57), (x, 1.90, 1.50)], 0.009, m["steel"], 7)
    b.block((1.175, 2.005, 1.82), (0.15, 0.030, 0.25), m["plastic"], 0.014, (0, 0, -10))
    b.block((1.172, 1.988, 1.82), (0.128, 0.006, 0.222), m["mirror"], 0.002, (0, 0, -10))


def cab_middle(b, m):
    rim = CAB.rim("y")
    front = around(rim)
    screens = [rounded([(s * 0.045, 1.580, 0.05), (s * 0.045, 2.215, 0.05), (s * 0.865, 2.215, 0.12), (s * 0.880, 1.580, 0.08)][::s], 0.05, 0.10) for s in (1, -1)]
    b.panel(WALL_, front, m["paint"], screens, joined=rim, fine=17)
    b.panel(WALL_, shrink(front, 0.015), m["dark"], [shrink(s, 0.004) for s in screens], depth=0.04, lip=0, gap=0, both=True, fine=26, grid=0.4)
    for hole, name in zip(screens, ("glass_windscreen_r", "glass_windscreen_l")):
        window(b, m, WALL_, hole, name, 0.022)
    # Wipers, lamps and a peak above the windscreen
    for s in (1, -1):
        wiper(b, m, WALL_, (s * 0.30, 1.545), None, [(s * (0.33 + 0.045 * k), 1.61 + 0.062 * k) for k in range(8)], "y")
        b.turned((s * 0.80, 2.03, 2.335), [(-0.03, 0.030), (0.020, 0.030), (0.034, 0.018), (0.036, 0)], m["amber"], "y", 14)
    b.sweep([(-0.90, 2.01, 2.285), (-0.6, 2.05, 2.30), (0, 2.07, 2.31), (0.6, 2.05, 2.30), (0.90, 2.01, 2.285)], [(-0.01, 0.0), (0.0, 0.010), (0.11, -0.022), (0.105, -0.030)], m["paint"], up=(0, 0, 1), outward=[(0, 1, 0)] * 5, crease=50)
    top = CAB.rim("z")
    b.panel(ROOF, top, m["paint"], joined=top, fine=17, grid=0.2)
    b.panel(ROOF, shrink(top, 0.015), m["cloth"], depth=0.03, lip=0, gap=0, both=True, fine=26, grid=0.4)
    for x in (-0.5, 0, 0.5):
        ys = np.linspace(1.0, 1.80, 6)
        b.sweep(ROOF.points(np.stack((np.full(6, x), ys), 1)), [(-0.04, -0.003), (-0.022, 0.009), (0.022, 0.009), (0.04, -0.003)], m["paint"], crease=60)
    pane = rounded([(-0.42, 1.72), (-0.42, 2.14), (0.42, 2.14), (0.42, 1.72)], 0.07, 0.12)
    b.panel(BACK, front, m["paint"], [pane], joined=rim, fine=17)
    b.panel(BACK, shrink(front, 0.015), m["dark"], [shrink(pane, 0.004)], depth=0.025, lip=0, gap=0, both=True, fine=26, grid=0.4)
    window(b, m, BACK, pane, "glass_back", 0.018)
    # Inside
    b.block((0, 1.40, 0.99), (1.92, 1.20, 0.03), m["cloth"], 0.004)
    b.block((0, 1.86, 1.42), (1.86, 0.20, 0.24), m["paint"], 0.05, (8, 0, 0), segments=3)
    b.block((-0.46, 1.77, 1.52), (0.30, 0.10, 0.11), m["plastic"], 0.03)
    b.block((0, 1.18, 1.22), (1.80, 0.48, 0.18), m["cloth"], 0.05, (4, 0, 0), segments=3)
    b.block((0, 0.94, 1.52), (1.80, 0.12, 0.52), m["cloth"], 0.05, (8, 0, 0), segments=3)
    b.pipe([(0.03, 1.66, 1.0), (0.0, 1.50, 1.44)], 0.009, m["steel"], 6)
    b.turned((0.0, 1.495, 1.46), [(-0.028, 0), (-0.02, 0.02), (0.0, 0.028), (0.02, 0.02), (0.028, 0)], m["rubber"], "z", 10)
    steering_wheel(b, m, (-0.46, 1.60, 1.60), 0.235, 48)


def hood_side(b, m):
    rim = HOOD.rim("x")
    b.panel(CHEEK, around(rim), m["paint"], joined=rim, fine=14)
    # Louvres and a latch
    for k in range(9):
        y = 2.16 + k * 0.062
        b.panel(CHEEK, rounded([(y - 0.012, 1.17), (y - 0.012, 1.315), (y + 0.012, 1.315), (y + 0.012, 1.17)], 0.006, 0.05), m["dark"], depth=-0.0012, gap=0, lip=0)
        b.sweep(CHEEK.points([(y + 0.012, 1.175), (y + 0.012, 1.31)]), [(-0.004, -0.004), (0.014, -0.024), (0.016, -0.018), (0.002, 0.010)], m["paint"], up=(0, -1, 0), crease=40)
    b.block((0.625, 2.86, 1.18), (0.022, 0.035, 0.10), m["steel"], 0.006)


def hood_middle(b, m):
    rim = HOOD.rim("y")
    whole = around(rim)
    grille = rounded([(-0.40, 0.90), (-0.36, 1.335), (0.36, 1.335), (0.40, 0.90)], 0.09, 0.08)
    b.panel(NOSE, whole, m["paint"], [grille], joined=rim, fine=14)
    b.panel(NOSE, shrink(whole, 0.02), m["dark"], depth=0.07, lip=0, gap=0, fine=26, grid=0.4)
    b.sweep(NOSE.points(grille), [(-0.02, -0.018), (0.012, -0.014), (0.018, 0.0), (0.012, 0.014), (-0.02, 0.018)], m["cream"], closed=True, crease=50, outward=NOSE.normals(grille), up=(0, 0, 1))
    for k in range(8):
        z = 0.945 + k * 0.050
        wide = 0.385 - 0.04 * (z - 0.9) / 0.43 - (0.03 if k in (0, 7) else 0)
        xs = np.linspace(wide, -wide, 9)
        b.sweep(NOSE.points(np.stack((xs, np.full(9, z)), 1), 0.012), [(-0.022, -0.012), (0.004, -0.016), (0.010, -0.004), (0.002, 0.012), (-0.022, 0.010)], m["cream"])
    top = HOOD.rim("z")
    b.panel(LID, top, m["paint"], joined=top, fine=14, grid=0.16)
    ys = np.linspace(2.05, 3.02, 9)
    b.sweep(LID.points(np.stack((np.zeros(9), ys), 1)), [(-0.022, -0.004), (-0.010, 0.012), (0.010, 0.012), (0.022, -0.004)], m["chrome"], crease=50)
    # Cap of the radiator
    b.turned((0, 3.00, 1.525), [(-0.03, 0.035), (0.004, 0.035), (0.012, 0.050), (0.026, 0.048), (0.034, 0.03), (0.036, 0)], m["chrome"], "z", 14)


def wing(b, m):
    """Round wing above the front wheel, with its lamp and the step behind it."""
    path = rounded([(3.150, 0.60), (3.085, 1.125, 0.36), (1.965, 1.150, 0.42), (1.835, 0.60)], 0.3, 0.09, False, 8)
    path = np.column_stack((np.full(len(path), 0.52), path))
    b.sweep(path, [(0.0, -0.016), (0.0, 0.0), (0.20, 0.006), (0.36, 0.0), (0.440, -0.018), (0.492, -0.055), (0.515, -0.105), (0.518, -0.150), (0.508, -0.150), (0.503, -0.108), (0.480, -0.066), (0.432, -0.034), (0.36, -0.018), (0.20, -0.011)], m["paint"], outward=np.repeat([[1.0, 0, 0]], len(path), 0), crease=50)
    b.sweep(path + (0.52, 0, 0), [(-0.010, -0.156), (0.004, -0.156), (0.006, -0.138), (-0.004, -0.134)], m["rubber"], outward=np.repeat([[1.0, 0, 0]], len(path), 0), crease=50)
    b.block((0.53, 2.42, 0.86), (0.02, 1.26, 0.60), m["under"], 0.004)
    lamp = Face("y", lambda x, z: np.full_like(np.asarray(x, float), 3.170))
    b.turned((0.775, 3.166, 0.885), [(-0.16, 0.095), (-0.05, 0.128), (0.0, 0.130)], m["paint"], "y", 28)
    round_lamp(b, m, lamp, (0.775, 0.885), 0.112, "glass_lamp_{}")
    b.block((0.90, 2.80, 1.155), (0.075, 0.13, 0.055), m["amber"], 0.018, (-12, 0, 0))
    # Two steps below the door
    for z, x, wide in ((0.42, 0.90, 0.24), (0.68, 0.93, 0.15)):
        b.block((x, 1.38, z), (wide, 0.62, 0.030), m["steel"], 0.008)
    for y in (1.12, 1.64):
        b.block((0.84, y, 0.58), (0.03, 0.04, 0.36), m["under"], 0.004)
    wheel(b, m, (0.880, FRONT, RADIUS), RADIUS, 0.225, 0.268, part="wheel_front_{}", bolts=8, rim_material="rim")


def bed_side(b, m):
    b.block((0.40, -0.05, 0.74), (0.075, 6.15, 0.20), m["under"], 0.012)
    for y, long in ((FRONT, 1.15), (REAR, 1.35)):
        for k in range(5):
            b.block((0.47, y, 0.585 - k * 0.018), (0.075, long - k * 0.22, 0.015), m["under"], 0.001)
        for t in (-0.05, 0.05):
            b.pipe([(0.47, y + t, 0.44), (0.47, y + t, 0.64)], 0.012, m["steel"], 6)
    wheel(b, m, (0.935, REAR, RADIUS), RADIUS, 0.215, 0.268, part="wheel_rear_{}", bolts=8, rim_material="rim")
    b.turned((0.685, REAR, RADIUS), [(-0.09, 0.27), (-0.105, 0.36), (-0.09, 0.455), (0, 0.47), (0.09, 0.455), (0.105, 0.36), (0.09, 0.27)], m["tyre"], sides=26)
    turn_ = np.array(arc((REAR, RADIUS), 0.545, 8, 172, 16))
    b.sweep(np.column_stack((np.full(17, 0.83), turn_)), [(-0.24, -0.003), (0.20, -0.003), (0.215, -0.03), (0.219, -0.03), (0.206, 0.003), (-0.24, 0.003)], m["under"], outward=np.repeat([[1.0, 0, 0]], 17, 0))
    b.block((0.83, REAR - 0.545, 0.36), (0.44, 0.012, 0.36), m["rubber"], 0.003)
    # Bed: rails of steel, painted boards between the posts, coloured strip on top
    b.block((WALL - 0.035, (HEAD + END) / 2, FLOOR - 0.065), (0.07, HEAD - END, 0.12), m["steel"], 0.008)
    middle_ = (HEAD + END) / 2
    for k in range(3):
        for y0, y1 in ((HEAD - 0.05, middle_ + 0.03), (middle_ - 0.03, END + 0.05)):
            b.block((WALL, (y0 + y1) / 2, FLOOR + 0.100 + k * 0.186), (0.028, y0 - y1, 0.178), m["trim" if k == 1 else "planks"], 0.005)
    for y in (HEAD - 0.026, middle_, END + 0.026):
        b.block((WALL, y, FLOOR + 0.27), (0.062, 0.055, 0.64), m["steel"], 0.006)
    for y in (0.20, -0.72, -1.88, -2.80):
        b.block((WALL + 0.018, y, FLOOR + 0.24), (0.010, 0.055, 0.56), m["steel"], 0.002)
        b.turned((WALL + 0.018, y, FLOOR - 0.045), [(-0.05, 0.017), (0.05, 0.017)], m["steel"], "y", 8)
        for z in (0.09, 0.28, 0.46):
            b.turned((WALL + 0.023, y, FLOOR + z), [(0, 0.011), (0.005, 0.009), (0.005, 0)], m["steel"], "x", 6)
    # Lamps at the end
    b.block((0.82, END - 0.01, 0.90), (0.30, 0.05, 0.13), m["plastic"], 0.012)
    b.block((0.90, END - 0.038, 0.90), (0.11, 0.02, 0.095), m["amber"], 0.01)
    b.block((0.76, END - 0.038, 0.90), (0.14, 0.02, 0.095), m["red"], 0.01)
    # Between the axles: tank with straps, on the other side a box for tools (see below)
    b.block((0.86, -0.09, 0.66), (0.40, 1.02, 0.46), m["steel" if b.side > 0 else "trim"], 0.09 if b.side > 0 else 0.012, segments=3)
    if b.side > 0:
        for y in (-0.38, 0.20):
            b.block((0.86, y, 0.66), (0.412, 0.045, 0.472), m["under"], 0.09, segments=3)
        b.turned((1.065, 0.31, 0.78), [(-0.02, 0.05), (0.018, 0.05), (0.026, 0.038), (0.026, 0)], m["plastic"], "x", 14)
    else:
        b.block((1.062, -0.09, 0.80), (0.012, 0.98, 0.012), m["dark"], 0.002)
        for y in (-0.40, 0.22):
            b.block((1.066, y, 0.79), (0.016, 0.045, 0.12), m["steel"], 0.004)
    # Box for chains behind the wheels
    b.block((0.90, END + 0.52, 0.80), (0.24, 0.52, 0.20), m["under"], 0.02)


def folds(y, k):
    return 0.004 * math.sin(y * 23 + k * 0.9) + 0.003 * math.sin(y * 41 - k * 1.7) + 0.003 * math.sin(y * 9.5 + k * 0.5)


def tarp_section():
    """Half of the canvas from the lower edge to the middle: (x, z)."""
    return rounded([(WALL + 0.040, FLOOR + 0.46), (WALL + 0.036, FLOOR + 0.60), (1.045, 2.24, 0.17), (0.55, 2.455, 0.5), (0.0, 2.485)], 0.2, 0.09, False, 10)


def tarp(b, m):
    """Canvas that hangs a little between its bows, tied down with a rope."""
    half = tarp_section()
    section = np.concatenate((half, half[-2::-1] * (-1, 1)))
    count = len(section)
    out = np.gradient(section, axis=0)
    out = unit(np.stack((out[:, 1], -out[:, 0]), 1))
    out = np.where((out * (section - (0, 1.7))).sum(1, keepdims=True) < 0, -out, out)
    ys = np.linspace(HEAD + 0.03, END - 0.02, 78)
    rows = []
    for y in ys:
        near = min(abs(y - bow) for bow in BOWS)
        hang = min(1.0, near / 0.46)
        hang = hang * hang * (3 - 2 * hang)
        row = []
        for k, ((x, z), (nx, nz)) in enumerate(zip(section, out)):
            level = min(1.0, max(0.0, (z - FLOOR - 0.46) / 0.35))
            free = 0.036 * hang * (0.45 + 0.55 * (nz > 0.5)) * level
            wave = folds(y, k) * (0.6 + 0.8 * hang)
            d = -free + wave * (1 if level > 0.2 else 0.5) + 0.004
            # The lower edge is pulled down where the rope holds it.
            drop = 0.030 * math.cos((y - 0.14) * 2 * math.pi / 0.46) * (1 - level) ** 2
            row.append((x + nx * d, y, z + nz * d - drop))
        rows.append(row)
    points = np.array(rows)
    faces = []
    for r in range(len(ys) - 1):
        for k in range(count - 1):
            a, c = r * count + k, (r + 1) * count + k
            faces += [(a, a + 1, c + 1), (a, c + 1, c)]
    faces = np.array(faces)
    if np.cross(points.reshape(-1, 3)[faces[0, 1]] - points.reshape(-1, 3)[faces[0, 0]], points.reshape(-1, 3)[faces[0, 2]] - points.reshape(-1, 3)[faces[0, 0]])[0] < 0:
        faces = faces[:, ::-1]
    along = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(section, axis=0), axis=1))))
    flat = np.array([(y, s) for y in ys for s in along])
    b.add(points.reshape(-1, 3), faces, m["tarp"], flat=flat, crease=60, both=False)
    # Ends: canvas in vertical folds
    for y, way, deep in ((ys[0], 1, 0.004), (ys[-1], -1, 0.014)):
        edge = points[0 if way > 0 else -1][:, (0, 2)]
        bottom = FLOOR + (0.44 if way > 0 else 0.40)
        outline = clean(np.concatenate((edge, resample([edge[-1] + (0, -0.001), (edge[-1][0], bottom), (edge[0][0], bottom), edge[0] + (0, -0.001)], 0.09, False)[1:-1])))
        sheet_ = Face("y", lambda x, z, way=way, y=y, deep=deep: y + way * deep * np.clip((2.3 - z) / 0.8, 0, 1) * (np.sin(x * 21) + 0.6 * np.sin(x * 37 + z * 2)) - 0.012 * (way > 0) - 0.034 * (way < 0), way)
        b.panel(sheet_, outline, m["tarp"], gap=0, lip=0, grid=0.055, fine=14)
        if way < 0:
            # Seam in the middle with straps
            b.sweep([(0.02, y - 0.052, bottom + 0.02), (0.02, y - 0.044, 1.9), (0.02, y - 0.036, 2.44)], [(0, -0.035), (0.007, -0.03), (0.007, 0.03), (0, 0.035)], m["tarp"], up=(1, 0, 0), outward=[(0, -1, 0)] * 3)
            for z in (1.62, 1.86, 2.10):
                b.block((0.0, y - 0.058, z), (0.16, 0.012, 0.030), m["leather"], 0.003)
                b.block((0.045, y - 0.065, z), (0.035, 0.008, 0.042), m["steel"], 0.003)
    # Bows show at the lower edge, rope from hook to hook
    for s in (1, -1):
        x = s * (WALL + 0.052)
        rope = []
        for k in range(9):
            y = 0.37 - k * 0.46
            if y < END + 0.05:
                break
            rope += [(x, y + 0.23, FLOOR + 0.480), (x + s * 0.006, y, FLOOR + 0.335)]
            b.pipe([(x - s * 0.03, y - 0.02, FLOOR + 0.345), (x + s * 0.002, y - 0.018, FLOOR + 0.330), (x + s * 0.002, y + 0.018, FLOOR + 0.330), (x - s * 0.03, y + 0.02, FLOOR + 0.345)], 0.006, m["steel"], 6)
        b.pipe(rope, 0.0065, m["rope"], 6)
        for y, z in [(p[1], p[2]) for p in rope[::2]]:
            b.turned((x - s * 0.004, y, z), [(-0.006, 0.018), (0.006, 0.018), (0.006, 0.008)], m["steel"], "x", 10)


def chassis(b, m):
    half = rounded([(1.03, 2.92), (1.03, 3.10, 0.10), (0.92, 3.205, 0.10), (0.5, 3.235, 0.3), (0.0, 3.245)], 0.06, 0.10, False, 14)
    bumper(b, m, half, [(-0.02, 0.470), (0.0, 0.472), (0.016, 0.495), (0.020, 0.640), (0.0, 0.665), (-0.02, 0.667), (0.004, 0.635), (0.004, 0.500)], "cream", crease=40)
    b.block((0, 3.08, 0.74), (1.30, 0.035, 0.26), m["paint"], 0.01)
    b.turned((0, 3.10, 0.735), [(-0.02, 0.028), (0.006, 0.028), (0.010, 0.016), (-0.02, 0.012)], m["steel"], "y", 12)
    number_plate(b, m, "KR 4172", (0, 3.272, 0.570), True, size=(0.44, 0.11))
    for s in (1, -1):
        b.block((s * 0.42, 3.12, 0.58), (0.07, 0.22, 0.12), m["under"], 0.01)
        # Hooks to pull it out of the sand
        b.pipe([(s * 0.60, 3.26, 0.60), (s * 0.60, 3.285, 0.575), (s * 0.60, 3.275, 0.53), (s * 0.60, 3.25, 0.53)], 0.012, m["steel"], 8)
    b.block((0, 2.45, 0.80), (0.70, 1.10, 0.50), m["under"], 0.08)
    b.block((0, 1.50, 0.70), (0.42, 0.80, 0.36), m["under"], 0.08)
    for y in (FRONT, REAR):
        b.pipe([(-0.85, y, RADIUS), (0.85, y, RADIUS)], 0.055, m["under"], 10)
    b.turned((0, REAR, RADIUS), [(-0.22, 0.07), (-0.13, 0.20), (0.13, 0.20), (0.22, 0.07)], m["under"], sides=16)
    b.pipe([(0, 1.2, 0.66), (0, REAR, 0.50)], 0.045, m["under"], 10)
    b.block((0, (HEAD + END) / 2, FLOOR - 0.02), (2.08, HEAD - END - 0.02, 0.035), m["planks"], 0.004)
    for y in np.linspace(HEAD - 0.12, END + 0.12, 7):
        b.block((0, y, FLOOR - 0.10), (2.04, 0.07, 0.12), m["under"], 0.006)
    b.pipe([(-0.25, 1.4, 0.52), (-0.25, 0.4, 0.50), (-0.28, -0.7, 0.50), (-0.62, -0.84, 0.46), (-1.00, -0.86, 0.44)], 0.034, m["steel"], 10)
    # Wall behind the cab and tailgate
    for y, way in ((HEAD - 0.018, 1), (END + 0.018, -1)):
        for k in range(3):
            b.block((0, y, FLOOR + 0.100 + k * 0.186), (2.06, 0.028, 0.178), m["trim" if k == 1 else "planks"], 0.005)
        for x in (-0.80, -0.27, 0.27, 0.80):
            b.block((x, y + way * 0.018, FLOOR + 0.24), (0.055, 0.010, 0.56), m["steel"], 0.002)
            if way < 0:
                b.turned((x, y + way * 0.018, FLOOR - 0.045), [(-0.05, 0.017), (0.05, 0.017)], m["steel"], "x", 8)
    b.block((0, END + 0.03, FLOOR - 0.065), (2.12, 0.07, 0.12), m["steel"], 0.008)
    number_plate(b, m, "KR 4172", (0.0, END - 0.025, 0.90), False, size=(0.44, 0.11))
    b.block((0, END - 0.004, 0.90), (0.48, 0.035, 0.15), m["under"], 0.006)
    b.block((0, END + 0.10, 0.62), (1.90, 0.09, 0.11), m["under"], 0.01)
    b.block((0, END - 0.02, 0.74), (0.10, 0.12, 0.10), m["steel"], 0.02)
    # Spare wheel below the end of the bed
    b.turned((0, -2.55, 0.58), [(-0.10, 0.27), (-0.105, 0.36), (-0.09, 0.455), (0, 0.47), (0.09, 0.455), (0.105, 0.36), (0.10, 0.27), (0.0, 0.25), (-0.10, 0.27)], m["tyre"], "z", 26)


PAINT = {"color": (0.105, 0.225, 0.255), "roughness": 0.52, "dirt": 1.0, "fade": 0.75, "rust": 0.75, "low": 0.55, "high": 1.5}


def lorry(paint=None):
    m = materials(paint or PAINT, rust=0.55, dirt=1.0)
    wear = {"dirt": 1.0, "low": 0.5, "high": 1.6}
    m["planks"] = skin("planks", (0.30, 0.235, 0.165), 0.88, grain=0.8, dirt=0.5, bump=0.002)
    m["trim"] = skin("trim", (0.30, 0.075, 0.045), 0.70, grain=0.35, fade=0.6, **wear)
    m["cream"] = skin("cream", (0.52, 0.46, 0.34), 0.55, fade=0.3, rust=0.7, **wear)
    m["rim"] = skin("rim", (0.45, 0.40, 0.30), 0.55, 0.1, dirt=1.0, rust=0.65, low=0.0, high=1.0)
    m["tarp"] = skin("tarp", (0.33, 0.275, 0.185), 0.94, dirt=0.65, fade=0.6, bump=0.0016, bump_scale=420, low=1.5, high=2.3)
    m["leather"] = skin("leather", (0.10, 0.055, 0.028), 0.75, dirt=0.5)
    m["rope"] = skin("rope", (0.42, 0.34, 0.22), 0.95)
    b = Body(1)
    b.mirror(cab_side, m)
    cab_middle(b, m)
    warp(b, cab_shape)
    front = Body(1)
    front.mirror(hood_side, m)
    hood_middle(front, m)
    warp(front, hood_shape)
    for name, items in front.parts.items():
        b.parts.setdefault(name, []).extend(items)
    b.mirror(wing, m)
    b.mirror(bed_side, m)
    chassis(b, m)
    tarp(b, m)
    return b


if __name__ == "__main__":
    main_(lorry, "lorry", target=(0, 0, 1.2), distance=14.5)
