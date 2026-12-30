"""Moped of the seventies on its stand, with a low frame to step through, pedals and a rack.

Real ones of this class: 1.70 to 1.80 m long, 0.64 m wide, wheelbase 1.10 to 1.18 m, seat 0.76 m high, tyres 2.25-17 (0.55 m across), 45 to 70 kg.
"""
from vehicle_kit import *  # noqa: F403

FRONT, REAR = 0.575, -0.565
RADIUS = 0.274
HEAD = Vector((0, 0.335, 0.80))  # where the fork turns


def spoked(b, m, y, z, hub):
    """Tyre, rim, brake drum and thirty-two spokes."""
    tube = [(0.0285 * math.cos(a), 0.2455 + 0.0285 * math.sin(a)) for a in (2 * math.pi * k / 14 for k in range(14))]
    b.turned((0, y, z), tube, m["tyre"], "x", 40, closed=True, crease=50)
    for k in range(40):
        a = 2 * math.pi * k / 40
        for s in (1, -1):
            item = box((0, 0, 0), (0.017, 0.016, 0.006), m["tyre"], 0, 0, 1)
            b.objects(item, Matrix.Translation((0, y, z)) @ Matrix.Rotation(a, 4, "X") @ Matrix.Translation((s * 0.0105, 0, 0.2735)) @ Matrix.Rotation(math.radians(s * 28), 4, "Z"))
    b.turned((0, y, z), [(-0.022, 0.226), (-0.024, 0.219), (-0.018, 0.212), (0, 0.207), (0.018, 0.212), (0.024, 0.219), (0.022, 0.226)], m["chrome"], "x", 40, crease=60)
    b.turned((0, y, z), [(-0.030, 0), (-0.030, hub * 0.6), (-0.026, hub), (0.022, hub), (0.026, hub * 0.8), (0.034, hub * 0.5), (0.034, 0)], m["alloy"], "x", 24)
    b.pipe([(-0.085, y, z), (0.085, y, z)], 0.007, m["steel"], 8)
    for k in range(32):
        a = 2 * math.pi * (k + 0.5) / 32
        t = a + (0.45 if k % 4 < 2 else -0.45)
        x = 0.020 if k % 2 else -0.020
        b.pipe([(x, y + hub * math.cos(t), z + hub * math.sin(t)), (x * 0.2, y + 0.211 * math.cos(a), z + 0.211 * math.sin(a))], 0.0014, m["chrome"], 3)


def guard(b, m, y, z, start, end, wide=0.045):
    """Mudguard with a round section."""
    path = np.array([(0, y + 0.300 * math.cos(math.radians(a)), z + 0.300 * math.sin(math.radians(a))) for a in np.linspace(start, end, 18)])
    out = unit(path - (0, y, z))
    outer = [(math.cos(t) * 0.030 - 0.018, math.sin(t) * wide) for t in np.linspace(-1.75, 1.75, 11)]
    section = outer + [(u - 0.003, v * 0.94) for u, v in outer[::-1]]
    b.sweep(path, section, m["paint"], up=(1, 0, 0), outward=out, crease=40)


def moped(paint=None):
    m = materials(paint or PAINT, rust=0.3)
    m["alloy"] = skin("alloy", (0.42, 0.42, 0.41), 0.45, 0.8, dirt=1.0, rust=0.0, low=0.0, high=0.7)
    m["cream"] = skin("cream", (0.55, 0.50, 0.38), 0.45, dirt=0.8, rust=0.4, low=0.1, high=0.7)
    m["leather"] = skin("leather", (0.028, 0.024, 0.022), 0.6, bump=0.0006, bump_scale=400, fade=0.25)
    b = Body(1)
    axle = RADIUS + 0.004
    up = 0.045  # the rear wheel hangs above the ground, the stand carries it
    spoked(b, m, FRONT, axle, 0.047)
    spoked(b, m, REAR, axle + up, 0.055)
    guard(b, m, FRONT, axle, 22, 168)
    guard(b, m, REAR, axle + up, 25, 186)
    # Frame: pressed sheet from the steering head down to the engine and up again below the seat
    oval = [(0.034 * math.cos(a), 0.052 * math.sin(a)) for a in (2 * math.pi * k / 12 for k in range(12))]
    path = rounded([(0.325, 0.775), (0.170, 0.435, 0.16), (-0.12, 0.415, 0.16), (-0.300, 0.635, 0.2), (-0.60, 0.675)], 0.1, 0.06, False, 8)
    path = np.column_stack((np.zeros(len(path)), path))
    way = unit(np.gradient(path, axis=0))
    b.sweep(path, [(v, u) for u, v in oval], m["paint"], outward=np.cross(way, (1.0, 0, 0)), up=(1, 0, 0), crease=50)
    # Tank and box for tools between the seat and the engine
    b.block((0, -0.255, 0.565), (0.150, 0.34, 0.200), m["paint"], 0.050, (28, 0, 0), segments=3, taper=(0.75, 1))
    for s in (1, -1):
        b.block((s * 0.072, -0.300, 0.500), (0.030, 0.22, 0.135), m["cream"], 0.014, (24, 0, 0), segments=2)
        letters(b, "50", (s * 0.0885, -0.290, 0.505), 0.06, m["ink"], 90 * s)
    b.turned((0, -0.165, 0.668), [(0, 0.026), (0.018, 0.026), (0.022, 0.018), (0.022, 0)], m["chrome"], "z", 14)
    # Steering head, fork, lamp
    lean = (HEAD - Vector((0, FRONT - 0.02, axle))).normalized()
    b.pipe([HEAD - lean * 0.10, HEAD + lean * 0.075], 0.026, m["paint"], 14)
    b.block(HEAD - lean * 0.125, (0.155, 0.060, 0.032), m["paint"], 0.012, (24, 0, 0))
    b.block(HEAD + lean * 0.085, (0.155, 0.055, 0.024), m["paint"], 0.010, (24, 0, 0))
    for s in (1, -1):
        foot = Vector((s * 0.062, FRONT, axle))
        top = Vector((s * 0.062, HEAD.y, HEAD.z)) + lean * 0.10
        b.pipe([foot, foot.lerp(top, 0.42)], 0.0165, m["alloy"], 12)
        b.pipe([foot.lerp(top, 0.42), foot.lerp(top, 0.50)], 0.0195, m["rubber"], 12)
        b.pipe([foot.lerp(top, 0.50), top], 0.0205, m["paint"], 12)
        b.block(foot, (0.022, 0.045, 0.045), m["alloy"], 0.008)
        b.pipe([(s * 0.050, FRONT + 0.01, axle + 0.312), foot.lerp(top, 0.40)], 0.005, m["steel"], 6)
    nose = Face("y", lambda x, z: np.full_like(x, 0.455))
    round_lamp(b, m, nose, (0, 0.835), 0.068, "glass_lamp", "chrome")
    b.turned((0, 0.440, 0.835), [(0.012, 0.074), (-0.03, 0.073), (-0.075, 0.060), (-0.105, 0.035), (-0.110, 0)], m["paint"], "y", 24)
    b.turned((0, 0.365, 0.912), [(-0.02, 0.034), (0.006, 0.034), (0.010, 0.029)], m["chrome"], "z", 18)
    b.turned((0, 0.365, 0.920), [(0, 0.030), (0.001, 0)], m["ink"], "z", 18)
    # Handlebar with grips and levers, mirror on the left
    clamp = HEAD + lean * 0.12
    for s in (1, -1):
        bar = [clamp, clamp + Vector((s * 0.05, 0.0, 0.005)), clamp + Vector((s * 0.13, 0.005, 0.085)), clamp + Vector((s * 0.19, -0.02, 0.105)), clamp + Vector((s * 0.32, -0.095, 0.095))]
        b.pipe(bar, 0.011, m["chrome"], 10)
        way_ = (bar[4] - bar[3]).normalized()
        b.pipe([bar[4] - way_ * 0.115, bar[4] - way_ * 0.110, bar[4], bar[4] + way_ * 0.004], 0.0165, m["rubber"], 10)
        b.block(bar[4] - way_ * 0.14, (0.035, 0.035, 0.035), m["alloy"], 0.008, (0, 0, s * -30))
        b.pipe([bar[4] - way_ * 0.14 + Vector((0, 0.018, -0.004)), bar[4] - way_ * 0.09 + Vector((0, 0.045, -0.012)), bar[4] + Vector((0, 0.050, -0.016))], 0.005, m["alloy"], 6)
        # Cables
        b.pipe([bar[4] - way_ * 0.15 + Vector((0, 0.02, 0)), clamp + Vector((s * 0.12, 0.13, 0.05)), clamp + Vector((s * 0.05, 0.12, -0.06)), HEAD + Vector((s * 0.03, 0.03, -0.12))], 0.0035, m["rubber"], 5)
    root = clamp + Vector((-0.20, -0.03, 0.115))
    head = root + Vector((-0.055, 0.02, 0.15))
    b.pipe([root, root + Vector((-0.02, 0.02, 0.09)), head], 0.0045, m["chrome"], 6)
    b.turned(head, [(-0.008, 0), (-0.008, 0.046), (0.0, 0.050), (0.014, 0.040), (0.020, 0)], m["chrome"], "y", 20)
    b.turned(head + Vector((0, -0.0085, 0)), [(0, 0.044), (-0.0004, 0)], m["mirror"], "y", 20)
    # Seat with springs
    seat_ = [(-0.60, 0.775, 0.105), (-0.52, 0.790, 0.118), (-0.38, 0.782, 0.108), (-0.25, 0.785, 0.080), (-0.16, 0.778, 0.050), (-0.125, 0.765, 0.028)]
    rings = [[(wide * math.cos(a) * (1 if math.sin(a) > -0.5 else 0.93), y, z + (0.040 if math.sin(a) > 0 else 0.036) * math.copysign(abs(math.sin(a)) ** 0.75, math.sin(a))) for a in (2 * math.pi * k / 18 for k in range(18))] for y, z, wide in seat_]
    count = len(rings)
    points = [p for r in rings for p in r]
    faces = []
    for r in range(count - 1):
        for k in range(18):
            j = (k + 1) % 18
            faces += [(r * 18 + k, r * 18 + j, r * 18 + 18 + j), (r * 18 + k, r * 18 + 18 + j, r * 18 + 18 + k)]
    faces += [(0, k + 1, k) for k in range(1, 17)] + [((count - 1) * 18, (count - 1) * 18 + k, (count - 1) * 18 + k + 1) for k in range(1, 17)]
    b.add(points, faces, m["leather"], crease=70)
    b.block((0, -0.36, 0.745), (0.13, 0.42, 0.016), m["steel"], 0.004)
    for s in (1, -1):
        coil = [(s * 0.060 + 0.020 * math.cos(t), -0.545 + 0.020 * math.sin(t), 0.685 + t * 0.0022) for t in np.arange(0, 8 * math.pi, math.pi / 4)]
        b.pipe(coil, 0.0035, m["steel"], 5)
    b.pipe([(0, -0.30, 0.64), (0, -0.315, 0.745)], 0.015, m["chrome"], 10)
    # Engine: housing, cylinder that lies to the front with its ribs, carburettor
    b.turned((0, -0.020, 0.315), [(-0.075, 0), (-0.075, 0.060), (-0.066, 0.074), (0.066, 0.074), (0.078, 0.062), (0.078, 0)], m["alloy"], "x", 24)
    b.block((0.0, -0.135, 0.315), (0.115, 0.17, 0.105), m["alloy"], 0.022, segments=2)
    b.turned((0.083, -0.020, 0.315), [(-0.01, 0.055), (0.006, 0.052), (0.010, 0.040), (0.010, 0)], m["cream"], "x", 20)
    tilt = Matrix.Translation((0, 0.045, 0.325)) @ Matrix.Rotation(math.radians(12), 4, "X")
    for k in range(9):
        b.objects(box((0, 0.012 + k * 0.0135, 0), (0.112 if k < 6 else 0.122, 0.005, 0.105 if k < 6 else 0.115), m["alloy"], 0.0015, 0, 1), tilt)
    b.objects(box((0, 0.065, 0), (0.07, 0.13, 0.07), m["under"], 0.01, 0, 1), tilt)
    b.pipe([tilt @ Vector((0, 0.13, 0)), tilt @ Vector((0, 0.165, 0.004))], 0.009, m["plate"], 8)
    b.pipe([tilt @ Vector((0, 0.16, 0.004)), tilt @ Vector((0, 0.18, 0.02)), (0.02, 0.17, 0.44)], 0.006, m["rubber"], 6)
    b.block((0, 0.055, 0.400), (0.05, 0.065, 0.055), m["alloy"], 0.012)
    b.turned((-0.02, 0.055, 0.395), [(-0.055, 0), (-0.055, 0.026), (-0.01, 0.026)], m["plastic"], "x", 14)
    # Exhaust on the right side
    b.pipe([(0.02, 0.115, 0.285), (0.045, 0.125, 0.225), (0.085, 0.07, 0.190), (0.098, -0.06, 0.182), (0.102, -0.20, 0.190)], 0.0125, m["chrome"], 10)
    b.turned((0, 0, 0), [(0, 0), (0.0, 0.013), (0.03, 0.027), (0.40, 0.029), (0.425, 0.018), (0.46, 0.010), (0.46, 0)], m["chrome"], "y", 16)
    points, faces, corner, material, uv = b.parts["body"][-1]
    turn_ = np.array(Matrix.Rotation(math.radians(180 - 5), 3, "X"))
    b.parts["body"][-1] = (points @ turn_.T + (0.102, -0.19, 0.189), faces, corner @ turn_.T, material, uv)
    b.pipe([(0.10, -0.50, 0.220), (0.085, -0.52, 0.30)], 0.006, m["steel"], 6)
    # Pedals and chain guard
    b.pipe([(-0.105, -0.115, 0.300), (0.115, -0.115, 0.300)], 0.010, m["chrome"], 8)
    for s in (1, -1):
        crank = Vector((s * 0.112, -0.115, 0.300))
        end = crank + Vector((s * 0.012, 0.095 * s, 0.012 * s))
        b.pipe([crank, end], 0.0075, m["chrome"], 8)
        b.block(end + Vector((s * 0.045, 0, 0)), (0.080, 0.050, 0.020), m["rubber"], 0.006)
    b.block((-0.072, -0.33, 0.350), (0.020, 0.44, 0.060), m["paint"], 0.009, (-6, 0, 0))
    b.turned((-0.050, REAR, axle + up), [(-0.004, 0.030), (-0.004, 0.062), (0.0, 0.066), (0.004, 0.062), (0.004, 0.030)], m["steel"], "x", 28)
    # Swinging arm and shock absorbers
    for s in (1, -1):
        b.pipe([(s * 0.062, -0.17, 0.335), (s * 0.075, -0.32, 0.325), (s * 0.075, REAR - 0.02, axle + up)], 0.013, m["paint"], 8)
        low, high = Vector((s * 0.088, REAR + 0.015, axle + up + 0.03)), Vector((s * 0.088, -0.475, 0.660))
        b.pipe([low, high], 0.009, m["chrome"], 8)
        b.pipe([low.lerp(high, 0.52), high], 0.021, m["chrome"], 12)
        axis, first = (high - low).normalized(), Vector((1, 0, 0))
        second = axis.cross(first)
        b.pipe([low.lerp(high, 0.08 + 0.44 * t / 40) + first * 0.018 * math.cos(t * math.pi / 3) + second * 0.018 * math.sin(t * math.pi / 3) for t in range(41)], 0.0035, m["steel"], 5)
        b.pipe([(0.0, -0.475, 0.660), high], 0.010, m["steel"], 8)
        # Rack
        b.pipe([(s * 0.062, -0.545, 0.715), (s * 0.080, -0.62, 0.725), (s * 0.080, -0.86, 0.725), (s * 0.060, -0.885, 0.725), (0, -0.888, 0.725)], 0.0065, m["chrome"], 7)
        b.pipe([(s * 0.080, -0.80, 0.725), (s * 0.082, REAR - 0.02, axle + up + 0.02)], 0.0055, m["chrome"], 6)
    for y in (-0.64, -0.70, -0.76, -0.82):
        b.pipe([(-0.080, y, 0.727), (0.080, y, 0.727)], 0.0045, m["chrome"], 6)
    b.pipe([(-0.030, -0.60, 0.729), (-0.030, -0.888, 0.729)], 0.0045, m["chrome"], 6)
    b.pipe([(0.030, -0.60, 0.729), (0.030, -0.888, 0.729)], 0.0045, m["chrome"], 6)
    # Lamp and plate behind
    b.block((0, -0.800, 0.555), (0.038, 0.11, 0.022), m["plastic"], 0.006, (-6, 0, 0))
    b.block((0, -0.868, 0.560), (0.055, 0.050, 0.062), m["plastic"], 0.010)
    b.block((0, -0.898, 0.560), (0.050, 0.022, 0.055), m["red"], 0.009)
    b.block((0, -0.885, 0.465), (0.105, 0.004, 0.120), m["plate"], 0.001, (-10, 0, 0))
    letters(b, "418", (0, -0.8842, 0.485), 0.055, m["ink"], 0, 10)
    letters(b, "KVB", (0, -0.8930, 0.435), 0.045, m["ink"], 0, 10)
    # Stand below the engine: two legs
    b.pipe([(-0.05, -0.13, 0.245), (0.05, -0.13, 0.245)], 0.009, m["steel"], 8)
    for s in (1, -1):
        b.pipe([(s * 0.045, -0.13, 0.245), (s * 0.070, -0.165, 0.12), (s * 0.115, -0.19, 0.010), (s * 0.120, -0.225, 0.009)], 0.009, m["steel"], 8)
    b.pipe([(-0.068, -0.160, 0.13), (0.068, -0.160, 0.13)], 0.007, m["steel"], 6)
    return b


PAINT = {"color": (0.30, 0.028, 0.018), "roughness": 0.36, "dirt": 0.9, "fade": 0.35, "rust": 0.5, "low": 0.1, "high": 0.7}

if __name__ == "__main__":
    main_(moped, "moped", target=(0, 0, 0.5), distance=4.2)
