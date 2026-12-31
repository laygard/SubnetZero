"""The two carbines of the defenders: own drawings after the usual construction of this kind of rifle, without any real marking.

Flat upper receiver with forward assist and case deflector, curved magazine of pressed aluminium, sliding stock, front sight on two bands
around the barrel. The receivers are the same, everything in front of them and the finish differ. Used by weapons.py.
"""
from weapon_parts import *  # noqa: F403

AXIS = 0.056


def _receivers(m, finish):
    """Both halves of the receiver with all controls."""
    parts = []
    # Upper half: round over the bolt, flat sides, a rail along the top
    upper = body([S(-0.108, 0.0355, 0.0745, 0.0305, 0.0115, 0.0322, 0.001), S(-0.103, 0.0345, 0.0765, 0.0325, 0.012, 0.0338, 0.001), S(0.138, 0.0345, 0.0765, 0.0325, 0.012, 0.0338, 0.001), S(0.1395, 0.0345, 0.0765, 0.0335, 0.0125, 0.0345, 0.001),
                  S(0.152, 0.036, 0.0765, 0.0335, 0.0125, 0.0345, 0.004)], finish, steps=5)
    parts.append(ejection_port(upper, 0.018, 0.081, 0.0475, 0.0655, 0.0169, m, split=0.6))
    # Bulge for the forward assist, with its button standing out at a slant to the back
    assist = lathe([(-0.004, 0.0088), (0.0, 0.0094), (0.028, 0.0094), (0.044, 0.0035)], 0, finish, sides=28)
    knob = knurled([(-0.0135, 0.0052), (-0.0128, 0.0062), (-0.0075, 0.0062), (-0.007, 0.0044), (-0.002, 0.0044)], 0, m["park"], teeth=18, depth=0.0005)
    move([assist, knob], Matrix.Translation((0.0158, -0.066, 0.0545)) @ Matrix.Rotation(math.radians(-11), 4, "Z"))
    # Deflector that keeps the cases away from the face of a left handed shooter
    deflector = plate([(-0.0135, 0.0475), (0.0135, 0.0475), (0.0145, 0.066), (0.009, 0.0705), (-0.0095, 0.0685)], 0.0125, finish, 0.0032, 3, x=0.0162)
    cut(deflector, prism([(0.004, 0.04), (0.02, 0.04), (0.02, 0.075), (0.012, 0.075)], 0.02, finish, x=0.0262))
    parts += [assist, knob, deflector]
    # Lugs of the two pins that hold the halves together
    for y in (0.1335, -0.0885):
        parts.append(body([S(y - 0.0085, 0.0285, 0.0375, 0.0128, 0.003), S(y + 0.0085, 0.0285, 0.0375, 0.0128, 0.003)], finish, steps=3))
    parts.append(rail(-0.105, 0.152, 0.0772, finish))

    # Lower half: slim behind the trigger, wide at the well of the magazine, with a funnel at its end
    lower = plate([(-0.109, 0.0352), (0.146, 0.0352), (0.1475, 0.0305), (0.1405, 0.024), (0.1395, 0.004), (0.08, 0.004), (0.0782, 0.0085), (0.0715, 0.0128), (-0.0235, 0.0128), (-0.0365, 0.0165), (-0.082, 0.0205), (-0.1, 0.0265), (-0.109, 0.0275)], 0.0244, finish, 0.0024, 3)
    ring_nut = lathe([(-0.1125, 0.0175), (-0.111, 0.0186), (-0.1, 0.0186), (-0.091, 0.0168)], AXIS, finish, sides=36)
    parts += [lower, cut(ring_nut, block(-0.12, -0.08, AXIS - 0.0204, AXIS + 0.03, 0.0288))]
    well = body([S(0.0793, -0.0262, 0.0305, 0.0268, 0.0045, 0.0276, 0.0022), S(0.0835, -0.0262, 0.0305, 0.0282, 0.0045, 0.0292, 0.0022), S(0.1345, -0.0305, 0.0305, 0.0282, 0.0045, 0.0292, 0.0022), S(0.1402, -0.0308, 0.0292, 0.0232, 0.005, 0.0242, 0.0022)], finish, steps=4)
    cut(well, prism([(0.07, -0.035), (0.07, -0.0246), (0.15, -0.0308), (0.15, -0.035)], 0.06, finish))
    parts.append(well)
    for side in (-1, 1):
        # Pressed frame of the well and the reinforcing step above it
        parts += [body([S(0.0815, 0.0085, 0.0118, 0.0022, 0.0009), S(0.1385, 0.0085, 0.0118, 0.0022, 0.0009)], finish, cap=0.0008, x=side * 0.0142),
                  body([S(-0.088, 0.0305, 0.0342, 0.0014, 0.0005), S(0.0775, 0.0305, 0.0342, 0.0014, 0.0005)], finish, cap=0.0006, x=side * 0.0124)]
    # Fence around the catch of the magazine
    fence = plate([(0.0535, 0.0118), (0.0785, 0.0118), (0.0785, 0.0305), (0.0675, 0.0305), (0.0535, 0.0245)], 0.0062, finish, 0.0012, 2, x=0.0128)
    parts += [cut(fence, slot(0.0668, 0.0205, 0.0148, 0.0112, x=0.0165, depth=0.0058, r=0.002)), button(0.0668, 0.0205, 0.0137, m, 1, 0.0122, 0.0084, 0.0016)]
    # Bolt catch on the left: a paddle above, a small foot below
    catch = [plate([(0.0585, 0.0165), (0.0665, 0.0165), (0.0665, 0.0262), (0.071, 0.0285), (0.071, 0.0405), (0.0555, 0.0405), (0.0555, 0.0285), (0.0585, 0.0262)], 0.0026, m["park"], 0.0008, 2, x=-0.0152)]
    catch += [box((-0.0168, 0.06325, 0.0308 + i * 0.0021), (0.001, 0.0125, 0.0009), m["park"], 0.0002, 0, 1) for i in range(5)]
    parts += [catch, body([S(0.058, 0.0205, 0.0265, 0.0052, 0.0014), S(0.067, 0.0205, 0.0265, 0.0052, 0.0014)], finish, cap=0.0008, x=-0.0136), sideways_peg(-1, 0.0745, 0.0205, 0.0122, 0.0042, m["park"], 20, 0.0016)]
    parts += [pin(0.1335, 0.0318, 0.0126, m, 0.0036), pin(-0.0885, 0.0308, 0.0126, m, 0.0036), selector(-0.0185, 0.0268, 0.0123, m, -90, 0.0195, dots=False), joint(-0.104, 0.0349, 0.145, 0.0349, 0.0171, m)]
    # Charging handle: a flat T behind the receiver with its latch on the left
    parts += [body([S(-0.1225, 0.0668, 0.0738, 0.014, 0.002), S(-0.104, 0.0668, 0.0738, 0.0125, 0.002)], m["metal"], cap=0.001),
              plate_flat([(-0.0215, -0.1165), (-0.0205, -0.1215), (0.0205, -0.1215), (0.0215, -0.1165), (0.0125, -0.1085), (-0.0125, -0.1085)], 0.0668, 0.0738, m["metal"])]
    # Long latch for the left hand: bare steel, cut crosswise where the finger pulls, with a step and its pin
    parts += [plate_flat([(-0.0204, -0.1085), (-0.0262, -0.1088), (-0.0345, -0.1118), (-0.036, -0.1135), (-0.036, -0.1225), (-0.0345, -0.124), (-0.0262, -0.124), (-0.0212, -0.1226), (-0.0204, -0.119)], 0.0668, 0.0738, m["bright"], 0.0009),
              plate_flat([(-0.0238, -0.1108), (-0.0262, -0.1106), (-0.0338, -0.1132), (-0.0346, -0.1144), (-0.0346, -0.1216), (-0.0336, -0.1227), (-0.0268, -0.1227), (-0.0238, -0.1214)], 0.0724, 0.0752, m["knurl"], 0.0005),
              plate_flat([(-0.0352, -0.1142), (-0.0366, -0.1146), (-0.0366, -0.1214), (-0.0352, -0.1218)], 0.0676, 0.0732, m["knurl"], 0.0003),
              peg((-0.0221, -0.1135, 0.0703), 0.0013, 0.0082, m["steel"], axis="Z", sides=18)]
    # Grip with a nose between the fingers
    parts += [grip(m, "polymer", 0.0175, 0.103, 21, 0.0285, 0.0405, None, beaver=False), body([S(0.0075, -0.0262, -0.0195, 0.0125, 0.0028, lean=0.0), S(0.0155, -0.0252, -0.0208, 0.0095, 0.002)], m["polymer"], 2, cap=0.0012), trigger_set(0.0175, 0.0128, m, "metal", reach=0.0632, thick=0.0024, guard_width=0.0118)]
    return parts


def plate_flat(points, z0, z1, material, bevel=0.0012):
    """Plate that lies flat: the outline is given as (x, y)."""
    item = plate([(px, py) for px, py in points], z1 - z0, material, bevel, 2)
    # plate stands along the barrel: its outline (y, z) becomes (x, y), its thickness goes up.
    item.data.transform(Matrix(((0, 1, 0, 0), (0, 0, 1, 0), (1, 0, 0, (z0 + z1) / 2), (0, 0, 0, 1))))
    return item


def _steel_magazine(m):
    """Thirty rounds: straight in the well, then bent, with three pressed ribs and a sheet metal floor."""
    return magazine(m, 0.1112, 0.006, 0.168, 0.0602, 0.0226, 15, 4, "steel", "aluminium", "park", 0.036, (0.003, 0.0012, 0.0042))


def _sliding_stock(m):
    """Tube with stops and a hollow stock with ribs that slides on it."""
    parts = [buffer_tube(-0.287, -0.108, 0.0146, AXIS, m, 6), plate([(-0.1125, 0.0375), (-0.1095, 0.0375), (-0.1095, 0.0725), (-0.1125, 0.0725)], 0.0335, m["park"], 0.0008, 2)]
    stock = plate([(-0.153, 0.0748), (-0.157, 0.0772), (-0.31, 0.0772), (-0.315, 0.0725), (-0.315, -0.0415), (-0.309, -0.0475), (-0.297, -0.0475), (-0.2885, -0.0415), (-0.212, 0.0205), (-0.153, 0.0312)], 0.0345, m["polymer"], 0.0058, 4)
    cut(stock, bore(-0.297, -0.14, 0.0149, AXIS))
    # Hollows between the ribs, wider towards the end
    for side in (-1, 1):
        for i, (y, low, high) in enumerate(((-0.2955, -0.0325, 0.0345), (-0.2805, -0.0215, 0.0345), (-0.2655, -0.0095, 0.0345), (-0.2505, 0.0025, 0.0345), (-0.2355, 0.0135, 0.0345))):
            cut(stock, slot(y, (low + high) / 2, 0.0112, high - low, x=side * 0.0195, depth=0.0128, r=0.0032))
        cut(stock, slot(-0.2175, 0.0665, 0.115, 0.0036, x=side * 0.0178, depth=0.0036, r=0.0016))
    # Openings for the sling, above and below
    cut(stock, slot(-0.2985, 0.0635, 0.0072, 0.0145, r=0.003), slot(-0.3015, -0.0395, 0.0095, 0.0042, r=0.0018))
    parts += [stock, pad(-0.315, -0.0478, 0.0768, 0.0335, m, thick=0.007, grooves=2, r=0.0075)]
    # Lever that unlocks it, below the tube
    lever_ = plate([(-0.2175, 0.0232), (-0.168, 0.0308), (-0.1645, 0.0272), (-0.1665, 0.0225), (-0.1925, 0.0178), (-0.209, 0.0128), (-0.2175, 0.0145)], 0.0142, m["polymer"], 0.0022, 2)
    parts += [lever_, peg((0, -0.1985, 0.0245), 0.0027, 0.0362, m["park"], sides=16)] + [box((0, -0.1995 + i * 0.0052, 0.0148 + i * 0.00145), (0.0115, 0.0016, 0.0018), m["polymer"], 0.0004, 0, 1) for i in range(4)]
    return parts


def _tower(m, y):
    """Front sight and gas block in one piece: an A over two bands, with the lug below and an eye for the sling."""
    tower = plate([(y - 0.0315, AXIS + 0.006), (y + 0.0135, AXIS + 0.006), (y + 0.0135, AXIS + 0.0135), (y + 0.0068, AXIS + 0.0535), (y - 0.0098, AXIS + 0.0535), (y - 0.0285, AXIS + 0.0165), (y - 0.0315, AXIS + 0.014)], 0.0125, m["park"], 0.0016, 2)
    cut(tower, prism([(y - 0.0205, AXIS + 0.0185), (y + 0.0062, AXIS + 0.0185), (y + 0.0012, AXIS + 0.0445), (y - 0.0072, AXIS + 0.0445)], 0.05, m["park"]))
    parts = [tower, lathe([(y - 0.035, 0.0042), (y - 0.022, 0.0042)], AXIS + 0.0135, m["steel"], sides=14)]
    for start in (y - 0.0305, y + 0.0025):
        parts.append(lathe([(start, 0.0108), (start + 0.0008, 0.0116), (start + 0.0112, 0.0116), (start + 0.012, 0.0108)], AXIS, m["park"], sides=32))
        parts.append(peg((0, start + 0.006, AXIS - 0.0098), 0.0014, 0.0172, m["steel"], sides=10))
    # Ears around the post
    for side in (-1, 1):
        ear = plate([(y - 0.0108, AXIS + 0.049), (y + 0.0078, AXIS + 0.049), (y + 0.0052, AXIS + 0.0625), (y + 0.0022, AXIS + 0.0705), (y - 0.0052, AXIS + 0.0705), (y - 0.0082, AXIS + 0.0625)], 0.0022, m["park"], 0.0007, 2)
        parts.append(move(ear, Matrix.Translation((side * 0.0062, 0, AXIS + 0.049)) @ Matrix.Rotation(math.radians(side * 10), 4, "Y") @ Matrix.Translation((0, 0, -AXIS - 0.049))))
    post = upright(lathe([(AXIS + 0.048, 0.0034), (AXIS + 0.0545, 0.0034), (AXIS + 0.055, 0.0011), (AXIS + 0.066, 0.00095)], 0, m["steel"], sides=14))
    parts.append(shift(post, y=y - 0.0015))
    # Lug and sling eye
    lug = plate([(y - 0.004, AXIS - 0.0095), (y + 0.0145, AXIS - 0.0095), (y + 0.0145, AXIS - 0.0195), (y + 0.0085, AXIS - 0.0215), (y - 0.004, AXIS - 0.0215)], 0.0085, m["park"], 0.0009, 2)
    parts += [cut(lug, *[slot(y + 0.0052, AXIS - 0.0168, 0.03, 0.0026, x=side * 0.0052, depth=0.0036, r=0.0008) for side in (-1, 1)]), sling_eye(y - 0.0245, AXIS - 0.0135, m, 0.0085)]
    return parts


def _rear_sight(m, y):
    """Low foot with two wings, a wide ring and a wheel on the right."""
    z = 0.0855
    foot = body([S(y - 0.0205, z - 0.0035, z + 0.0085, 0.0232, 0.0022), S(y + 0.0195, z - 0.0035, z + 0.0085, 0.0232, 0.0022)], m["metal"], steps=3, cap=0.0012)
    cut(foot, slot(y - 0.0005, z + 0.0095, 0.021, 0.009, r=0.002, depth=0.0125))
    parts = [foot, bolt_head(y + 0.013, z + 0.0012, 0.0116, m, 0.0038, -1)]
    parts += ghost_ring(y, z + 0.0085, AXIS + 0.066, m, wings=0.0106)
    drum = knurled([(0, 0.0062), (0.0006, 0.0068), (0.0048, 0.0068), (0.0054, 0.0058)], 0, m["park"], teeth=20, depth=0.0006)
    # Clamp on the left with its two screws, wheel for the distance below the ring
    parts += [body([S(y - 0.0185, z - 0.0042, z + 0.0052, 0.0034, 0.0012), S(y + 0.0085, z - 0.0042, z + 0.0052, 0.0034, 0.0012)], m["park"], steps=3, cap=0.0008, x=-0.0128)]
    parts += [bolt_head(at, z + 0.0008, 0.0138, m, 0.0026, -1, "steel") for at in (y - 0.013, y + 0.003)]
    wheel = knurled([(0, 0.0078), (0.0004, 0.0084), (0.0022, 0.0084), (0.0026, 0.0078)], 0, m["park"], teeth=30, depth=0.0005)
    parts.append(move(wheel, Matrix.Translation((0, y - 0.0088, z + 0.0082)) @ Matrix.Rotation(math.radians(90), 4, "X")))
    parts += [move(drum, Matrix.Translation((0.0113, y - 0.0025, z + 0.0132)) @ Matrix.Rotation(math.radians(-90), 4, "Z")), peg((0, y - 0.0025, z + 0.0132), 0.0026, 0.0212, m["steel"], sides=14)]
    return parts


def _cover(y0, y1, half, z, roll, m, material="polymer"):
    """Ribbed cover of hard rubber that is pushed over a rail. half is the distance of the rail from the axis."""
    parts = [body([S(y0, -0.0135, 0.0135, 0.0078, 0.0026), S(y1, -0.0135, 0.0135, 0.0078, 0.0026)], m[material], steps=3, cap=0.0016)]
    count = round((y1 - y0 - 0.012) / 0.0048)
    for i in range(count):
        parts.append(box((0.0041, y0 + 0.009 + i * (y1 - y0 - 0.018) / (count - 1), 0), (0.0018, 0.0026, 0.0215), m[material], 0.0007, 0, 1))
    return move(parts, Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(roll), 4, "Y") @ Matrix.Translation((half + 0.0052, 0, 0)))


def _rail_guard(m, y0, y1, covers, rubber="polymer"):
    """Handguard with a rail on every side and round holes between them. covers: (roll, start, end) of the ribbed covers, 0 is right, 90 below."""
    parts = [tube_guard(y0, y1, 0.0198, AXIS, m["metal"], 8, 0.0168, [(a, y0 + 0.022, y1 - 0.022, max(4, round((y1 - y0 - 0.044) / 0.022)), 0.0092, 0.0092) for a in (45, 135, 225, 315)])]
    for roll in (0, 90, 180, 270):
        parts.append(move(rail(y0 + 0.002, y1 - 0.002, 0.0198, m["metal"]), Matrix.Translation((0, 0, AXIS)) @ Matrix.Rotation(math.radians(roll), 4, "Y")))
    for roll, a, b in covers:
        parts += _cover(a, b, 0.0198, AXIS, roll, m, rubber)
    return parts


def rifle_allround(m):
    """Carbine with a rail handguard, the front sight on the barrel, a rear sight with a hole and a sliding stock."""
    metal = m["metal"]
    parts = _receivers(m, metal) + [_steel_magazine(m)] + _sliding_stock(m) + _rear_sight(m, -0.0745)
    # Clamp that holds the handguard on the nut of the barrel, with large screws on both sides
    clamp = body([S(0.1512, 0.0335, 0.0768, 0.0405, 0.006), S(0.1522, 0.0325, 0.0768, 0.0425, 0.007), S(0.1695, 0.0325, 0.0768, 0.0425, 0.007), S(0.1705, 0.0335, 0.0768, 0.0405, 0.006)], m["park"], steps=5)
    cut(clamp, *[slot(0.161, 0.0329, 0.004, 0.006, r=0.0012)])
    parts.append(clamp)
    for side in (-1, 1):
        for z in (0.0655, 0.0535, 0.0415):
            parts += cap_screw(0.1608, z, 0.0212, m, 0.0038, side)
    parts += _rail_guard(m, 0.1655, 0.3375, ((0, 0.176, 0.329), (180, 0.176, 0.329), (90, 0.176, 0.329)), "earth")
    parts.append(lathe([(0.3375, 0.0186), (0.3395, 0.0196), (0.342, 0.0196), (0.343, 0.0178)], AXIS, m["park"], sides=32))
    # Barrel with the step for a launcher
    parts += [barrel([(0.14, 0.012), (0.34, 0.0098), (0.3995, 0.0096), (0.4, 0.0082), (0.446, 0.0082), (0.4465, 0.0096), (0.522, 0.0096)], AXIS, m["park"], 0.003, sides=32), lathe([(0.52, 0.0102), (0.5235, 0.0102)], AXIS, m["park"], sides=24)]
    parts += _tower(m, 0.378)
    parts.append(flash_hider(0.5235, 0.5675, 0.0111, AXIS, m, 5, 0.0031))
    return parts, (0, 0.5685, AXIS), (0, 0.262, 0.0295)


def rifle_silenced(m):
    """The same carbine in grey with a long rail handguard, a folding front sight on it and a thick sound tube."""
    parts = _receivers(m, m["grey_metal"]) + [_steel_magazine(m)] + _sliding_stock(m) + _rear_sight(m, -0.0745)
    parts.append(lathe([(0.1515, 0.0205), (0.153, 0.0218), (0.1605, 0.0218), (0.162, 0.0205)], AXIS, m["park"], sides=8))
    parts += _rail_guard(m, 0.162, 0.378, ((0, 0.171, 0.29), (180, 0.171, 0.29), (90, 0.171, 0.29)))
    parts += [lathe([(0.3765, 0.0168), (0.378, 0.0198), (0.3815, 0.0198), (0.383, 0.0185), (0.383, 0.0125)], AXIS, m["park"], sides=32), lathe([(0.15, 0.0044), (0.375, 0.0044)], AXIS + 0.0125, m["steel"], sides=12)]
    parts += [barrel([(0.14, 0.012), (0.36, 0.0098), (0.402, 0.0094)], AXIS, m["park"], 0.003, sides=28), knurled([(0.384, 0.0118), (0.385, 0.0128), (0.396, 0.0128), (0.397, 0.0118)], AXIS, m["park"], teeth=24, depth=0.0006), suppressor(0.396, 0.592, 0.0192, AXIS, m, "park", 0.0042)]
    # Folding front sight, clamped to the rail
    y, z = 0.357, 0.0843
    foot = body([S(y - 0.0165, z - 0.004, z + 0.0085, 0.0232, 0.0022), S(y + 0.0165, z - 0.004, z + 0.0085, 0.0232, 0.0022)], m["metal"], steps=3, cap=0.0012)
    tower = plate([(y - 0.0105, z + 0.004), (y + 0.0105, z + 0.004), (y + 0.0082, z + 0.0285), (y - 0.0082, z + 0.0285)], 0.0132, m["metal"], 0.0014, 2)
    parts += [foot, cut(tower, slot(y, z + 0.0165, 0.0092, 0.0125, r=0.003)), bolt_head(y + 0.009, z + 0.0012, 0.0116, m, 0.0036, -1), peg((0, y, z + 0.0055), 0.003, 0.0262, m["park"], sides=16)]
    for side in (-1, 1):
        ear = plate([(y - 0.0082, z + 0.026), (y + 0.0082, z + 0.026), (y + 0.0058, z + 0.0365), (y + 0.0025, z + 0.0425), (y - 0.0025, z + 0.0425), (y - 0.0058, z + 0.0365)], 0.0022, m["metal"], 0.0007, 2)
        parts.append(move(ear, Matrix.Translation((side * 0.0062, 0, z + 0.026)) @ Matrix.Rotation(math.radians(side * 10), 4, "Y") @ Matrix.Translation((0, 0, -z - 0.026))))
    parts.append(shift(upright(lathe([(z + 0.026, 0.0034), (z + 0.0295, 0.0034), (z + 0.03, 0.0011), (AXIS + 0.066, 0.00095)], 0, m["steel"], sides=14)), y=y))
    return parts, (0, 0.5935, AXIS), (0, 0.262, 0.0295)
