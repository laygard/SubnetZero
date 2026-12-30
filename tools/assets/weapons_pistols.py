"""Pistols of the base game. Own designs: each one mixes features that are common in its class."""
import math

from mathutils import Matrix

from weapon_parts import *  # noqa: F403


def slide(m, y0, y1, low, high, width, material, shoulder=0.004, rear=(-0.049, -0.018), front=None, angle=8.0, count=7, depth=0.0009, top_cut=True):
    """Slide of a pistol: chamfered shoulders, slanted cuts for the fingers and a flat top."""
    item = body([S(y0, low, high - 0.001, width * 0.96, shoulder, width * 0.96, 0.0006), S(y0 + 0.004, low, high, width, shoulder, width, 0.0006), S(y1 - 0.02, low, high, width, shoulder, width, 0.0006), S(y1, low + 0.0015, high - 0.0025, width * 0.88, shoulder, width * 0.88, 0.002)], m[material], steps=2)
    cutters = []
    for first, last in [part for part in (rear, front) if part]:
        n = count if (first, last) == rear else max(3, count - 2)
        for i in range(n):
            y = first + (last - first) * i / (n - 1)
            for side in (-1, 1):
                notch = box((side * (width / 2 + 0.002 - depth), y, (low + high) / 2 + 0.0005), (0.004, 0.0019, (high - low) * 0.86), None, 0.0)
                cutters.append(move(notch, Matrix.Translation((0, y, low)) @ Matrix.Rotation(math.radians(angle), 4, "X") @ Matrix.Translation((0, -y, -low))))
    return cut(item, *cutters)


def pistol_grip(m, material, texture, top=0.0325, bottom=-0.088, lean=14.0, width=0.0302, depth=0.0465, y=-0.0105, neck=0.0246, tail=0.074, swell=0.0014, low_texture=0.0, fingers=0.0):
    """Grip and rear end of the frame in one piece: it starts wide below the slide, runs in a curve around the web of the hand and is rough on all sides."""
    slope = math.tan(math.radians(lean))
    rows = [P(-0.0165, top, tail, neck, 0.0015, neck * 0.82, 0.004), P(-0.0158, top - 0.0075, tail - 0.0025, neck, 0.002, neck * 0.82, 0.0052), P(-0.0125, top - 0.0165, tail * 0.83, neck * 1.02, 0.003, neck * 0.82, 0.0085, -lean * 0.2), P(y - 0.0005, top - 0.029, depth * 1.075, neck * 1.08, 0.005, neck * 0.88, 0.0115, -lean * 0.55)]
    first = top - 0.045
    steps = 24 if fingers else 5
    for i in range(steps + 1):
        t = i / steps
        z = first + (bottom - first) * t
        full = width + swell * math.sin(math.pi * t)
        # The back is arched against the ball of the hand.
        arch = 0.0022 * math.sin(math.pi * min(1, t * 1.15))
        # Hollows for three fingers with low ridges between them
        hollow = fingers * (1 - math.cos(2 * math.pi * min(1.0, t / 0.93) * 3)) / 2
        rows.append(P(y - (first - z) * slope - arch / 2 - hollow / 2, z, depth + arch - hollow + 0.0012 * (t > 0.99), full * 0.86, 0.0062, full * 0.84, 0.0115, -lean))
    item = column(rows, m[material], smooth=3, steps=4, cap=0.0006)
    if texture:
        paint(item, m[texture], lambda p, n: bottom + 0.009 < p.z < first + 0.004 - low_texture and abs(n.z) < 0.7, z=(bottom + 0.009, first + 0.004 - low_texture))
    return item


def tail(m, material, low=0.0212, high=0.0318, end=-0.0635, width=0.0205):
    """Tang above the hand."""
    return body([S(end, high - 0.007, high - 0.0022, width * 0.6, 0.0022), S(end + 0.005, low + 0.001, high, width * 0.92, 0.0035, width * 0.8, 0.0035), S(end + 0.022, low - 0.003, high, width, 0.0035, width * 0.9, 0.004)], m[material], 3, 3, 0.0006)


def barrel_end(m, y0, y1, radius, z, bore_radius=0.0046, material="steel"):
    return barrel([(y0, radius), (y1, radius)], z, m[material], bore_radius, sides=32, crown=0.0012)


def port_cut(item, m, y0, y1, z, x, high, material="steel"):
    """Opening for the cases that also cuts away the upper edge. The block of the barrel fills it."""
    cut(item, block(y0, y1, z, high + 0.01, 0.03, x + 0.0115 - 0.0))
    chamber = body([S(y0 + 0.0007, z - 0.002, high - 0.0009, 2 * x - 0.0022, 0.0035), S(y1 - 0.0004, z - 0.002, high - 0.0009, 2 * x - 0.0022, 0.0035)], m[material], cap=0.0004, steps=2)
    return [item, chamber, box((x - 0.0024, y0 + 0.004, z + 0.0055), (0.003, 0.0115, 0.0042), m["park"], 0.0006), box((x - 0.0026, (y0 + y1) / 2, z + 0.0006), (0.0045, y1 - y0, 0.0008), m["dark"], 0.0)]


def automatic(m, name, y0=-0.058, y1=0.128, low=0.0322, high=0.0612, width=0.0262, axis=0.0475, steel="blued", frame="polymer", texture="stipple", shoulder=0.0042, rear=(-0.051, -0.02), front=(0.094, 0.114), angle=8.0, count=8,
              port=(0.010, 0.047), dust=0.1265, slots=(0.098, 0.111), barrel_to=0.1305, bore_radius=0.0046, hand=None, foot="polymer", foot_drop=0.0, sights=0.0062, blade="polymer", guard=None, chamber="steel"):
    """The parts that all self-loading pistols have: slide, barrel, frame, grip, magazine, controls and sights."""
    hand = dict(hand or {})
    lean, wide = hand.get("lean", 14.0), hand.get("width", 0.0302)
    top = slide(m, y0, y1, low, high, width, steel, shoulder, rear, front, angle, count)
    cut(top, bore(y1 - 0.03, y1 + 0.02, 0.0077, axis), bore(y1 - 0.03, y1 + 0.02, 0.0052, low + 0.0035))
    parts = [port_cut(top, m, *port, 0.0478, width / 2, high, chamber), barrel_end(m, y1 - 0.03, barrel_to, 0.0072, axis, bore_radius), lathe([(y1 - 0.028, 0.0045), (y1 - 0.0005, 0.0045), (y1 + 0.0002, 0.0038), (y1 + 0.0002, 0.0016), (y1 - 0.0018, 0.0015)], low + 0.0035, m["park"], sides=20)]
    w = width - 0.0016
    body_ = body([S(-0.045, 0.024, 0.0328, w, 0.0015, w - 0.0008, 0.003), S(0.03, 0.0135, 0.0328, w, 0.0012, w - 0.001, 0.003), S(0.062, 0.0145, 0.0328, w, 0.0012, w - 0.001, 0.0025), S(0.068, 0.0175, 0.0328, w, 0.0012, w - 0.001, 0.0025), S(dust - 0.0055, 0.0185, 0.0328, w, 0.0012, w - 0.0016, 0.0025), S(dust, 0.0215, 0.0322, w - 0.002, 0.0012, w - 0.0055, 0.0025)], m[frame], steps=3)
    if slots:
        cut(body_, *[box((side * w / 2 * 1.04, 0.07 + (dust - 0.0545 - 0.07 + 0.056) / 2 + 0.0005, 0.0232), (0.0044, dust - 0.0665, 0.0034), None, 0.0) for side in (-1, 1)], *[box((0, y, 0.0178), (0.04, 0.0052, 0.0044), None, 0.0) for y in slots])
    parts += [body_, tail(m, frame), pistol_grip(m, frame, texture, neck=w, **hand), trigger_set(0.0225, 0.0155, m, guard or frame, reach=0.0545, depth=0.0315, guard_width=0.0135, thick=0.0034, blade=blade, back=0.013)]
    # Magazine with its foot
    slope = math.tan(math.radians(lean))
    fy = -0.0105 - 0.0755 * slope - foot_drop * slope
    fz = -0.0895 - foot_drop
    # The upper part is hidden in the grip until the magazine comes out.
    parts.append(keep(column([P(-0.0105 + 0.018 * slope, 0.004, 0.0335, 0.0165, 0.003, turn=-lean), P(-0.0105 - 0.008 * slope, -0.022, 0.0345, 0.0195, 0.003, turn=-lean), P(-0.0105 - 0.066 * slope, -0.08, 0.038, 0.0222, 0.003, turn=-lean), P(fy, fz - 0.002, 0.038, 0.0222, 0.003, turn=-lean)], m["park"])))
    parts.append(keep(lathe([(-0.0215, 0.0048), (-0.0025, 0.0048), (-0.002, 0.0044), (0.003, 0.0036), (0.0065, 0.0016)], 0.0075, m["brass"], sides=14)))
    parts.append(move(body([S(-0.0255, -0.0085, 0, wide - 0.0017, 0.0024, wide - 0.0027, 0.003), S(0.0205, -0.0085, 0, wide - 0.0017, 0.0024, wide - 0.0027, 0.003), S(0.0265, -0.0068, -0.0008, wide - 0.006, 0.0024, wide - 0.0075, 0.003)], m[foot], steps=3), Matrix.Translation((0, fy + 0.0005, fz)) @ Matrix.Rotation(math.radians(-lean + 2), 4, "X")))
    side_ = w / 2
    parts += [button(0.0095, 0.0035, wide / 2 - 0.0012, m, -1, 0.0085, 0.0085, 0.0018), lever([(0.002, 0.0265), (0.032, 0.0272), (0.034, 0.0305), (0.004, 0.0318), (-0.002, 0.0318)], side_ + 0.0008, m, -1, 0.0022), box((-side_ - 0.0019, 0.006, 0.0296), (0.0018, 0.012, 0.0036), m["park"], 0.0006)]
    parts += [lever([(0.046, 0.0245), (0.054, 0.0245), (0.054, 0.0288), (0.046, 0.0288)], side_ + 0.0005, m, side, 0.0018) for side in (-1, 1)]
    parts += [pin(0.052, 0.0205, side_ - 0.0003, m, 0.0016, 12), pin(-0.012, 0.0195, side_ - 0.0001, m, 0.0016, 12), pin(0.0135, 0.0225, side_, m, 0.0018, 12)]
    parts += [notch_sight(y0 + 0.015, high - 0.0002, sights, m), body([S(y1 - 0.0165, high - 0.0007, high + sights - 0.0006, 0.0042, 0.0006), S(y1 - 0.0095, high - 0.0007, high + sights - 0.0034, 0.0042, 0.0006)], m["park"], cap=0.0004), lathe([(y1 - 0.017, 0.0011), (y1 - 0.0155, 0.0011)], high + sights - 0.0026, m["white"], sides=12)]
    return parts + [box((0, y0 - 0.0002, axis + 0.0015), (0.0068, 0.0012, 0.0125), m["park"], 0.0003), number(name, 0.052, 0.0425, 0.0052, width / 2 + 0.0001, m)]


def hammer(m, y=-0.052, z=0.04, material="park"):
    """Uncocked hammer with a rough spur."""
    parts = [plate([(y + 0.012, z - 0.008), (y + 0.0125, z + 0.004), (y + 0.004, z + 0.0135), (y - 0.0075, z + 0.0185), (y - 0.0105, z + 0.0165), (y - 0.0035, z + 0.0075), (y - 0.0015, z - 0.006)], 0.0072, m[material], 0.0011, 1)]
    for i in range(3):
        parts.append(box((0, y - 0.0065 + i * 0.0027, z + 0.0182 - i * 0.0014), (0.0062, 0.0009, 0.0009), m[material], 0.0002, 12))
    return parts


def pistol_standard(m):
    """Start pistol of the attackers: square steel slide on a polymer frame, upright cuts for the fingers and hollows in front of the grip."""
    parts = automatic(m, "pistol_standard", shoulder=0.0024, rear=(-0.0535, -0.0255), front=None, angle=0.0, count=9, slots=(0.104,), hand=dict(width=0.0302, depth=0.0478, lean=17.0, fingers=0.0021), sights=0.0058, chamber="blued")
    # Blade in the trigger that must be pressed as well, plate in front of the dust cover, levers for taking it apart
    parts += [plate([(0.0392, 0.0065), (0.0412, 0.0065), (0.0408, -0.0065), (0.0388, -0.0085), (0.0376, -0.004)], 0.0024, m["park"], 0.0005, 1), box((0, 0.1005, 0.0179), (0.0105, 0.024, 0.0006), m["steel"], 0.0002)]
    for side in (-1, 1):
        parts += [box((side * 0.0124, 0.0515, 0.0268), (0.0022, 0.0072, 0.0032), m["park"], 0.0005), body([S(-0.049, 0.0318, 0.0334, 0.0012, 0.0004), S(0.112, 0.0318, 0.0334, 0.0012, 0.0004)], m["dark"], cap=0.0003, x=side * 0.0122)]
    # White frame around the notch of the rear sight
    parts += [box((x, -0.0414, z), (w, 0.0007, h), m["white"], 0.0) for x, z, w, h in ((-0.0031, 0.0644, 0.0008, 0.0036), (0.0031, 0.0644, 0.0008, 0.0036), (0, 0.0624, 0.007, 0.0008))]
    return parts, (0, 0.1315, 0.0475), (-0.004, 0.0, -0.045)


def pistol_burst(m):
    """Boxy pistol in sand color with a ported weight at the muzzle and a longer magazine."""
    axis = 0.0475
    parts = automatic(m, "pistol_burst", -0.06, 0.112, 0.0322, 0.0618, 0.0282, steel="park", frame="tan", texture="tan_stipple", shoulder=0.0026, rear=(-0.052, -0.024), front=None, angle=18, count=6, port=(0.006, 0.044), dust=0.143, slots=(0.094, 0.107, 0.12), barrel_to=0.115, hand=dict(width=0.0312, depth=0.047), foot="tan", foot_drop=0.026, blade="park", chamber="park")
    # Weight that moves with the barrel, open at the top
    weight = body([S(0.1135, 0.0332, 0.0618, 0.0282, 0.0026, 0.0282, 0.001), S(0.151, 0.0332, 0.0618, 0.0282, 0.0026, 0.0282, 0.001), S(0.158, 0.0345, 0.0595, 0.0255, 0.0026, 0.0255, 0.002)], m["park"], steps=2)
    cut(weight, bore(0.1, 0.17, 0.0076, axis), *[box((0, 0.1245 + i * 0.0105, 0.0605), (0.0115, 0.0048, 0.016), None, 0.0) for i in range(3)], *[box((side * 0.0145, 0.1285 + i * 0.0088, 0.0455), (0.0032, 0.0034, 0.017), None, 0.0) for side in (-1, 1) for i in range(3)])
    parts += [weight, barrel_end(m, 0.11, 0.1605, 0.0072, axis), bolt_head(0.118, 0.0385, 0.0141, m, 0.0022), bolt_head(0.118, 0.0385, 0.0141, m, 0.0022, -1)]
    parts += [selector(-0.032, 0.0405, 0.0141, m, -20, 0.015)]
    # Long magazine with openings to count the rest
    slope = math.tan(math.radians(14))
    for i in range(3):
        z = -0.094 - i * 0.0075
        parts += [sideways_peg(side, -0.0145 + (z + 0.0145) * slope - 0.004, z, 0.0111, 0.0017, m["brass"], 10, 0.0003) for side in (-1, 1)]
    return parts, (0, 0.1615, axis), (-0.004, 0.0, -0.045)


def _slim_pistol(m, name="pistol_dual"):
    """Slender pistol of bare steel with an outside hammer and wooden grip panels."""
    parts = automatic(m, name, -0.05, 0.137, 0.0322, 0.0588, 0.0232, steel="steel", frame="steel", texture=None, shoulder=0.0072, rear=(-0.043, -0.017), front=None, angle=0, count=8, dust=0.121, slots=None, barrel_to=0.1445, hand=dict(width=0.0222, depth=0.043, lean=15.0, swell=0.0, tail=0.068), foot="park", foot_drop=-0.001, sights=0.0052, blade="park", guard="steel", chamber="park")
    panel = column([P(-0.0125, 0.0125, 0.034, 0.0245, 0.003, 0.0245, 0.004, -4), P(-0.0135, 0.002, 0.0345, 0.0285, 0.007, 0.028, 0.008, -9), P(-0.0165, -0.018, 0.035, 0.0302, 0.0085, 0.0298, 0.0095, -14), P(-0.0225, -0.045, 0.036, 0.0306, 0.0085, 0.0302, 0.0095, -15), P(-0.0305, -0.076, 0.0375, 0.0288, 0.0075, 0.0285, 0.0085, -15)], m["wood"], 2, 4, 0.0012)
    paint(panel, m["checker"], lambda p, n: abs(n.x) > 0.75 and -0.068 < p.z < -0.004, z=(-0.068, -0.004))
    parts += [panel, hammer(m), slot_screw(-0.0135, 0.0045, 0.0141, m, 0.003), slot_screw(-0.0135, 0.0045, 0.0141, m, 0.003, -1), slot_screw(-0.0285, -0.0695, 0.0142, m, 0.003), slot_screw(-0.0285, -0.0695, 0.0142, m, 0.003, -1)]
    return parts


def pistol_dual(m, distance=0.34):
    """One pistol for each hand. The left one is part of the model."""
    return [_slim_pistol(m), shift(_slim_pistol(m), x=-distance)], (0, 0.1455, 0.0475), (-distance, 0, 0), (-distance, 0.1455, 0.0475)


def pistol_silenced(m):
    """Start pistol of the defenders: slide with wide slanted shoulders, outside hammer, lever on the left and a long plain sound tube."""
    axis, y0, y1, low = 0.0475, -0.056, 0.112, 0.0322
    parts = automatic(m, "pistol_silenced", y0, y1, low, 0.0612, 0.0272, steel="metal", texture="checker_dark", shoulder=0.0078, rear=(-0.048, -0.022), front=None, angle=16, count=8, port=(0.008, 0.045), dust=0.109, slots=(0.099,), barrel_to=0.126, bore_radius=0.0042, sights=0.0112, hand=dict(width=0.0306, depth=0.0482))
    # Step along the slide: the lower half is thicker
    for side in (-1, 1):
        parts.append(body([S(-0.018, low + 0.0004, low + 0.0125, 0.0018, 0.0006), S(y1 - 0.004, low + 0.0004, low + 0.0125, 0.0018, 0.0006)], m["metal"], cap=0.0008, x=side * 0.0137))
        parts.append(body([S(0.071, 0.0185, 0.0215, 0.0016, 0.0006), S(0.105, 0.0195, 0.0215, 0.0016, 0.0006)], m["polymer"], cap=0.0006, x=side * 0.0126))
    parts += [hammer(m, -0.0535, 0.041), selector(-0.0335, 0.0255, 0.0132, m, 8, 0.0165)]
    # Squared front of the trigger guard with ribs for the other hand
    parts += [body([S(0.0705, -0.0125, 0.0165, 0.0132, 0.0022), S(0.0752, -0.0118, 0.0165, 0.0132, 0.0022)], m["polymer"], cap=0.001)] + [box((0, 0.0755, -0.0085 + i * 0.0036), (0.0112, 0.0012, 0.0016), m["polymer"], 0.0004, 0, 1) for i in range(6)]
    # Thread with a protecting ring, then the tube: plain, two fine grooves, rough band at the back
    tube_ = lathe([(0.1185, 0.0118), (0.1195, 0.0138), (0.1315, 0.0138), (0.1325, 0.0152), (0.1335, 0.0158), (0.1555, 0.0158), (0.156, 0.0151), (0.1575, 0.0151), (0.158, 0.0158), (0.284, 0.0158), (0.2845, 0.0151), (0.286, 0.0151), (0.2865, 0.0158), (0.2985, 0.0158), (0.301, 0.0138), (0.301, 0.0088), (0.2985, 0.0078), (0.2985, 0.0048), (0.27, 0.0048)], axis, m["park"], sides=56)
    parts += [lathe([(0.112, 0.0071), (0.113, 0.0079), (0.1185, 0.0079), (0.119, 0.0072)], axis, m["steel"], sides=28), knurled([(0.1196, 0.0137), (0.1204, 0.0146), (0.1306, 0.0146), (0.1314, 0.0137)], axis, m["park"], teeth=40, depth=0.0006), tube_, number("pistol_silenced", 0.21, axis + 0.0001, 0.0046, 0.01585, m)]
    return parts, (0, 0.3025, axis), (-0.004, 0.0, -0.045)


def pistol_auto(m):
    """Machine pistol: slotted muzzle, long magazine, lever for the kind of fire and a handle in front."""
    axis, slope = 0.0475, math.tan(math.radians(14))
    parts = automatic(m, "pistol_auto", -0.061, 0.124, 0.0322, 0.0622, 0.029, steel="metal", frame="park", texture="stipple", shoulder=0.0035, rear=(-0.053, -0.023), front=None, angle=0, count=7, port=(0.008, 0.048), dust=0.131, slots=None, barrel_to=0.13, hand=dict(width=0.0315, depth=0.0475), foot="park", foot_drop=0.072, blade="park", chamber="steel")
    tip = lathe([(0.1245, 0.0098), (0.1255, 0.0125), (0.1835, 0.0125), (0.1855, 0.0108)], axis, m["park"], sides=28)
    cut(tip, bore(0.1295, 0.2, 0.0073, axis), *[around(slot(0.1425 + i * 0.0125, axis, 0.0072, 0.0058, x=0.0125, depth=0.012), a, axis) for i in range(4) for a in (-90, -45, 0, 180)])
    parts += [tip, lathe([(0.12, 0.0066), (0.131, 0.0066), (0.131, 0.0047), (0.125, 0.0047)], axis, m["dark"], sides=16)]
    # Ribs of the long magazine
    for side in (-1, 1):
        parts.append(strip([(-0.0125 - 0.0785 * slope, -0.094), (-0.0125 - 0.145 * slope, -0.158)], 0.0022, 0.0085, m["park"], 0.0009, x=side * 0.0111))
        for i in range(4):
            z = -0.1 - i * 0.0155
            parts.append(sideways_peg(side, -0.0235 + (z + 0.0145) * slope, z, 0.0111, 0.0017, m["brass"], 10, 0.0003))
    front = column([P(0.106, 0.019, 0.03, 0.0225, 0.004), P(0.106, 0.008, 0.0265, 0.0205, 0.007), P(0.104, -0.018, 0.025, 0.0222, 0.009), P(0.1025, -0.046, 0.0265, 0.0228, 0.0095), P(0.102, -0.06, 0.0245, 0.021, 0.009)], m["polymer"], 2, 4, 0.002)
    paint(front, m["stipple"], lambda p, n: -0.054 < p.z < 0.002 and abs(n.z) < 0.5, z=(-0.054, 0.002))
    parts += [front, body([S(0.088, 0.0145, 0.021, 0.0295, 0.002), S(0.124, 0.0145, 0.021, 0.0295, 0.002)], m["park"]), pin(0.114, 0.0175, 0.0147, m, 0.0022), selector(-0.033, 0.041, 0.0145, m, 30, 0.016)]
    return parts, (0, 0.1865, axis), (-0.004, 0.0, -0.045)


def pistol_revolver(m):
    """Heavy revolver: ribbed barrel with a full weight below, fluted cylinder, checkered wood."""
    axis, middle = 0.0595, 0.0425
    frame = plate([(-0.041, 0.006), (-0.0475, 0.03), (-0.0455, 0.054), (-0.037, 0.0705), (-0.028, 0.0755), (0.05, 0.0755), (0.058, 0.0745), (0.059, 0.021), (0.052, 0.0135), (0.04, 0.0105), (0.0, 0.0095), (-0.012, 0.004)], 0.0172, m["steel"], 0.0034, 3)
    cut(frame, prism([(-0.0245, 0.0205), (0.0425, 0.0205), (0.0425, 0.0655), (-0.0245, 0.0655)], 0.1, m["steel"]))
    parts = [frame, body([S(-0.0245, 0.0445, 0.0715, 0.0225, 0.007, 0.0235, 0.005), S(-0.0335, 0.046, 0.0705, 0.0215, 0.007, 0.0215, 0.005)][::-1], m["steel"], steps=4), body([S(0.0425, 0.033, 0.0745, 0.0205, 0.0065, 0.0185, 0.004), S(0.0595, 0.033, 0.0745, 0.0205, 0.0065, 0.0185, 0.004)], m["steel"], steps=4)]
    # Cylinder: milled hollows between the chambers, notches for the lock at the rear
    drum = lathe([(-0.0225, 0.0195), (-0.022, 0.0215), (-0.0185, 0.0215), (-0.0183, 0.0211), (0.0355, 0.0211), (0.041, 0.0186)], middle, m["steel"], sides=48)
    cutters = []
    for i in range(6):
        a = i * math.pi / 3
        for y0, y1, r, k, off in ((0.003, 0.05, 0.0058, 0.0242, 0.0), (0.02, 0.05, 0.0046, 0.0134, math.pi / 6)):
            cutters.append(lathe([(y0, 0.0012), (y0 + 0.005, r * 0.85), (y0 + 0.009, r), (y1, r)] if off == 0 else [(y0, r), (y1, r)], middle + k * math.sin(a + off), None, k * math.cos(a + off), sides=16))
        cutters.append(move(box((0, -0.0145, 0.0216), (0.0042, 0.006, 0.0024), None, 0.0), Matrix.Translation((0, 0, middle)) @ Matrix.Rotation(a + 0.2, 4, "Y")))
    parts.append(cut(drum, *cutters))
    for i in range(6):
        a = i * math.pi / 3 + math.pi / 6
        x, z = 0.0134 * math.cos(a), middle + 0.0134 * math.sin(a)
        parts += [lathe([(-0.0245, 0.0052), (-0.0242, 0.006), (-0.0226, 0.006), (-0.0224, 0.005)], z, m["brass"], x, sides=16), lathe([(0.012, 0.0045), (0.0265, 0.0045), (0.031, 0.0033), (0.033, 0.0012)], z, m["brass"], x, sides=12)]
    parts += [lathe([(-0.03, 0.0035), (0.05, 0.0035)], middle, m["park"], sides=12)]
    # Barrel with rib and full weight
    parts += [barrel([(0.0565, 0.0112), (0.0575, 0.0118), (0.196, 0.0108), (0.2, 0.0106)], axis, m["steel"], 0.0057, sides=32), lathe([(0.0405, 0.0092), (0.058, 0.0092)], axis, m["steel"], sides=20)]
    lug = body([S(0.0585, 0.0325, 0.058, 0.0145, 0.002, 0.0125, 0.0045), S(0.185, 0.034, 0.058, 0.0145, 0.002, 0.0125, 0.0045), S(0.1955, 0.0415, 0.058, 0.014, 0.002, 0.0115, 0.0045)], m["steel"], steps=4)
    cut(lug, *[slot(0.128, 0.0445, 0.106, 0.0085, x=side * 0.0085, depth=0.0075) for side in (-1, 1)], box((0, 0.083, 0.034), (0.0085, 0.052, 0.009), None, 0.0))
    parts += [lug, knurled([(0.0595, 0.0032), (0.1005, 0.0032), (0.101, 0.0042), (0.108, 0.0042), (0.109, 0.0032)], 0.0385, m["park"], teeth=10, depth=0.0004)]
    rib = body([S(0.043, 0.067, 0.0765, 0.0082, 0.0008), S(0.196, 0.067, 0.0765, 0.0082, 0.0008)], m["steel"])
    cut(rib, *[slot(0.0785 + i * 0.023, 0.0722, 0.0165, 0.0032, depth=0.05) for i in range(5)])
    parts += [rib, body([S(-0.0275, 0.0745, 0.0768, 0.0095, 0.0008), S(0.05, 0.0745, 0.0768, 0.0095, 0.0008)], m["steel"])]
    parts += [plate([(0.17, 0.0755), (0.194, 0.0755), (0.1925, 0.0815), (0.1885, 0.0862), (0.1855, 0.0862)], 0.0032, m["park"], 0.0006, 1), box((0, 0.1868, 0.0832), (0.0026, 0.0016, 0.0052), m["red"], 0.0003, -40), notch_sight(-0.0215, 0.0765, 0.0065, m, dots=False, width=0.0155), slot_screw(-0.0215, 0.079, 0.0078, m, 0.0022)]
    # Hammer, trigger, latch, plate on the side with its screws
    parts += [plate([(-0.031, 0.047), (-0.0305, 0.058), (-0.0365, 0.0695), (-0.0475, 0.0785), (-0.0565, 0.0815), (-0.058, 0.0785), (-0.0505, 0.0715), (-0.0455, 0.062), (-0.0435, 0.048)], 0.0078, m["park"], 0.0013, 2), [box((0, -0.0565 + i * 0.0028, 0.0809 - i * 0.0011), (0.0076, 0.001, 0.001), m["park"], 0.0002, -20) for i in range(3)]]
    parts += [trigger_set(0.0055, 0.0115, m, "steel", 0.0082, 0.0315, 0.0475, 0.0036, 0.0105, "park"), lever([(-0.037, 0.0505), (-0.0255, 0.0505), (-0.0245, 0.0565), (-0.0275, 0.0595), (-0.0365, 0.0585)], 0.0105, m, -1, 0.004, "park", 3)]
    for y, z in ((-0.0375, 0.0275), (0.0495, 0.0265), (0.0085, 0.0155), (-0.0335, 0.0405)):
        parts.append(slot_screw(y, z, 0.0086, m, 0.0024))
    parts += [pin(0.0285, 0.0155, 0.0086, m, 0.0014, 10), number("pistol_revolver", 0.128, 0.0445, 0.0055, 0.0049, m)]
    # Grip: slim below the frame, wide at the end
    wood = column([P(-0.0255, 0.0325, 0.03, 0.0195, 0.005, 0.0185, 0.007, -4), P(-0.0225, 0.0185, 0.0345, 0.0255, 0.009, 0.0245, 0.0105, -8), P(-0.0175, -0.004, 0.0355, 0.0292, 0.0115, 0.028, 0.0125, -16), P(-0.0235, -0.032, 0.0365, 0.0312, 0.0125, 0.0302, 0.0135, -20), P(-0.0345, -0.061, 0.0415, 0.0325, 0.013, 0.032, 0.0145, -22), P(-0.0445, -0.0835, 0.0475, 0.0318, 0.0125, 0.031, 0.0145, -16)], m["wood"], 3, 5, 0.0025)
    paint(wood, m["checker"], lambda p, n: abs(n.x) > 0.6 and -0.066 < p.z < 0.004, z=(-0.066, 0.004))
    parts += [wood, slot_screw(-0.0205, -0.0195, 0.0149, m, 0.0032), slot_screw(-0.0205, -0.0195, 0.0149, m, 0.0032, -1), plate([(-0.0435, 0.03), (-0.0485, 0.028), (-0.0435, 0.0085), (-0.0385, 0.01)], 0.0165, m["steel"], 0.002, 2)]
    return parts, (0, 0.202, axis), (-0.004, 0.0, -0.045)
