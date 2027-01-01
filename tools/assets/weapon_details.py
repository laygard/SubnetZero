"""What is engraved, stamped and pressed into the single weapons, see etch.py. Drawn after photographs of real ones of the same kind,
but every name, number and sign is invented. Places are those of the builders in meters.
"""
import math
import zlib

import numpy as np

from etch import Etching
import weapon_parts
from weapon_parts import ENGRAVED


def serial(name):
    return f"SZ {zlib.crc32(name.encode()) % 9000 + 1000}"


def _roll_mark(side, name, y, z, size=0.0034):
    title, calibre = ENGRAVED[name]
    side.text(f"\u00d8 {title}", y, z, size, 0.00022, 0.55)
    side.text("SUBNETZERO WORKS", y, z - size * 1.75, size * 0.52, 0.0002, 0.5)
    side.text(f"CAL {calibre}", y, z - size * 2.75, size * 0.52, 0.0002, 0.5)
    side.text(serial(name), y, z - size * 4.1, size * 0.74, 0.00022, 0.6)


def _carbine(name, guard, front=0.1675):
    e = Etching(-0.325, 0.6, -0.2, 0.135, seed=zlib.crc32(name.encode()), top=(0.05, 0.0945))
    left, right, top, back = e.sides()
    for side in (left, right):
        # Upper receiver: milled step below the rail, forging line, pressed bulge for the cam of the bolt
        side.line([(-0.1, 0.0715), (0.136, 0.0715)], 0.0006, 0.0003)
        side.line([(0.1398, 0.034), (0.1398, 0.078)], 0.0005, 0.0005)
        # Lower receiver: pins of the hammer and trigger, seam towards the upper one
        side.pin(0.0075, 0.0225, 0.0021)
        side.pin(0.041, 0.0225, 0.0021)
        side.line([(0.0785, 0.012), (0.0785, 0.0305)], 0.0005, 0.0002)
        # Grip: checkering inside of a smooth frame
        side.diamonds([(0.0065, -0.004), (-0.0165, -0.004), (-0.0465, -0.0715), (-0.0185, -0.0715)], 0.00125, 0.00045)
        # Stock: arrow and notches
        side.line([(-0.172, 0.0445), (-0.2, 0.0445)], 0.0005, 0.0003)
        # Hand guard: joint of both halves
        side.line([(0.168, 0.0385), (guard, 0.0385)], 0.0004, 0.0004)
    left.panel(0.0385, 0.122, 0.0465, 0.0655, 0.004, -0.0006, 0.0005)
    # Large white name on the receiver, like a maker would do it
    left.text("NIGHT WEAPON SYSTEM" if name == "rifle_silenced" else "SUBNET WEAPON SYSTEM", -0.0285, 0.0585, 0.0056, 0.00022, 1.0)
    left.text("R5  FLAT TOP  7075-T6", -0.0605, 0.0487, 0.0019, 0.0002, 0.35)
    rng = np.random.default_rng(zlib.crc32(name.encode()) + 7)
    for side in (left, right):
        side.gouges(26, rng, (-0.1, 0.145), (-0.03, 0.076))
        side.gouges(10, rng, (0.15, 0.45), (0.03, 0.08))
        side.gouges(9, rng, (0.07, 0.14), (-0.17, -0.03), (0.004, 0.022))
    top.gouges(12, rng, (-0.12, 0.35), (-0.012, 0.012), (0.002, 0.007))
    # Somebody has marked this one with a wax pencil on the well of the magazine.
    if name == "rifle_allround":
        left.chalk([[(0.1265, 0.0035), (0.1315, -0.002), (0.1318, -0.0135), (0.1275, -0.0195), (0.1222, -0.0145), (0.1218, -0.003), (0.1262, 0.0042), (0.1295, 0.003)], [(0.1115, 0.0045), (0.1172, -0.0098), (0.1165, -0.0112), (0.102, -0.0098)], [(0.1072, -0.0035), (0.108, -0.0215)]], 0.0015, (28, 92, 196), rng)
    left.disc(0.127, 0.0425, 0.0034, 0.0002)
    left.text("K", 0.127, 0.0425, 0.0034, 0.00002)
    left.ring(0.127, 0.0425, 0.0034, 0.0003, 0.0002)
    _roll_mark(left, name, 0.1105, 0.0025 - 0.0065)
    left.text("SAFE", -0.0185, 0.0158, 0.0018, 0.0002, 0.75)
    left.text("SEMI", -0.0345, 0.0285, 0.0018, 0.0002, 0.75)
    left.text("AUTO", -0.0025, 0.0292, 0.0018, 0.0002, 0.75)
    right.text("SAFE", -0.0045, 0.0245, 0.0018, 0.0002, 0.6)
    right.text("SEMI", -0.0185, 0.0318, 0.0018, 0.0002, 0.6)
    right.text("AUTO", -0.034, 0.0235, 0.0018, 0.0002, 0.6)
    right.pin(-0.0185, 0.0268, 0.0031)
    # Barrel behind the muzzle
    left.text("SZ  MP  5.6  1/7", 0.476, 0.0605, 0.0017, 0.00015, 0.3)
    top.text("SZ  MP  5.6  1/7", 0.476, 0.0, 0.0022, 0.00015, 0.45)
    # Numbers of the rail, always on the teeth of the builder
    for first, last, letter, start in ((-0.105, 0.152, "T", 1), (front, guard - 0.002, "T", 27)):
        count = max(1, round((last - first) / 0.01))
        step = (last - first - 0.0048) / (count - 1)
        for i in range(1, count, 2):
            if -0.1 < first + i * step < -0.052:
                continue  # below the rear sight
            # Upright for the shooter: the picture of the upper side has the muzzle on the right.
            top.text(f"{letter}{start + i}", first + i * step + 0.0024, 0.0, 0.0026, 0.00016, 0.9, turn=-90)
    # Charging handle: grooves for the fingers. Buffer tube: positions of the stock
    for i in range(7):
        top.line([(-0.1205 + i * 0.0013, 0.013), (-0.1205 + i * 0.0013, 0.0195)], 0.0005, 0.0003)
        top.line([(-0.1205 + i * 0.0013, -0.013), (-0.1205 + i * 0.0013, -0.0195)], 0.0005, 0.0003)
    top.line([(-0.112, -0.0055), (-0.103, -0.0055)], 0.0004, 0.0004)
    top.line([(-0.112, 0.0055), (-0.103, 0.0055)], 0.0004, 0.0004)
    top.pin(-0.1158, -0.0225, 0.0011)
    # Rear sight: scale of the drum, clamp, name
    top.line([(-0.0935, -0.0098), (-0.0565, -0.0098)], 0.0005, 0.0004)
    for i in range(9):
        top.line([(-0.0925 + i * 0.0019, 0.0072), (-0.0925 + i * 0.0019, 0.0086 + (i % 4 == 0) * 0.0012)], 0.00025, 0.0002, 0.8)
    back.panel(-0.0088, 0.0088, 0.0862, 0.0922, 0.001, 0.0005, 0.00025)
    back.text("3/6  200 M", 0.0, 0.0903, 0.0015, 0.0002, 0.85)
    back.text(f"{serial(name)}  Z", 0.0, 0.0878, 0.0012, 0.0002, 0.6)
    for side in (-1, 1):
        back.line([(side * 0.0098, 0.083), (side * 0.0098, 0.0925)], 0.0004, 0.0004)
        # Charging handle: fine grooves on both wings
        for i in range(8):
            back.line([(side * (0.0088 + i * 0.0014), 0.0675), (side * (0.0088 + i * 0.0014), 0.0731)], 0.0005, 0.0004)
    back.line([(-0.0066, 0.0705), (0.0066, 0.0705)], 0.0004, 0.0003)
    back.disc(0.0, 0.0705, 0.0011, 0.0005)
    for i in range(5):
        top.text(str(i + 1), -0.128 - i * 0.0055, 0.0, 0.0022, 0.0002, 0.5, turn=-90)
    return e


def _pistol(name, y0=-0.058, y1=0.128, high=0.0612, port=(0.010, 0.047), rear=-0.02, shoulder=0.0042, reach=0.0, frame_words=True, half=0.03):
    """Self-loading pistols of automatic(): y0 and y1 are the ends of the slide, rear is where its finger cuts end."""
    title, calibre = ENGRAVED[name]
    e = Etching(y0 - 0.02, y1 + 0.06 + reach, -0.18, 0.09, half=half, wear=1.6, seed=zlib.crc32(name.encode()), top=(0.045, 0.1), back=(-y0 - 0.02, -y0 + 0.02))
    left, right, top, back = e.sides()
    low, middle = 0.0322, (rear + y1) / 2 + 0.006
    for side in (left, right):
        # Gap between slide and frame, step along the slide, pins of the frame
        side.line([(y0, low - 0.0001), (y1, low - 0.0001)], 0.0004, 0.0005)
        side.line([(rear + 0.006, low + 0.0032), (y1 - 0.003, low + 0.0032)], 0.0003, 0.0002)
        for y, z, radius in ((-0.038, 0.0265, 0.0013),):
            side.pin(y, z, radius)
        # Plate for the serial number, words below the dust cover
        side.panel(0.0755, 0.0935, 0.0205, 0.0252, 0.0007, 0.00025, 0.0002)
    left.text(f"\u00d8 {title}", middle, 0.0465, 0.0046, 0.00028, 0.7)
    left.text("SUBNETZERO WORKS", middle, 0.0405, 0.0021, 0.0002, 0.6)
    left.text(f"CAL {calibre}", y1 - 0.012, 0.0386, 0.0014, 0.0002, 0.45)
    left.text(serial(name), 0.0845, 0.0229, 0.0021, 0.00022, 0.6)
    right.text(serial(name), 0.0845, 0.0229, 0.0021, 0.00022, 0.6)
    right.text(serial(name), y1 - 0.024, 0.0432, 0.0023, 0.00022, 0.5)
    right.text(f"{calibre}", (port[0] + port[1]) / 2, high - 0.0078, 0.0023, 0.0002, 0.35)
    if reach > 0.1:
        # Sound tube
        left.text(f"{title}  SUPPRESSED", y1 + 0.096, 0.0485, 0.0042, 0.00024, 0.7)
        left.text("SUBNETZERO WORKS   HOT AFTER USE", y1 + 0.096, 0.0432, 0.0019, 0.0002, 0.6)
        for y in (0.02, 0.17):
            for side in (left, right):
                side.line([(y1 + y, 0.03), (y1 + y, 0.065)], 0.0006, 0.0004)
    if frame_words:
        left.text("READ MANUAL BEFORE USE", 0.084, 0.0282, 0.0011, 0.00018, 0.3)
    # Sight line: fine grooves against reflections, only on the flat top
    wide = 0.0095 - shoulder
    for i in range(7):
        across = (i - 3) * wide / 4
        for a, b in ((rear - 0.012, port[0] - 0.0015), (port[1] + 0.0015, y1 - 0.011)):
            top.line([(a, across), (b, across)], 0.00035, 0.0002)
    # Chamber: maker, calibre and proof marks, all invented
    top.text(calibre, (port[0] + port[1]) / 2, 0.0005, 0.0026, 0.0002, 0.35, turn=-90)
    top.text("SZ", (port[0] + port[1]) / 2 - 0.011, 0.0005, 0.0019, 0.0002, 0.35, turn=-90)
    # Rear: cover of the firing pin, cuts for the thumb, sight with its set screw
    back.panel(-0.0058, 0.0058, low + 0.0035, high - 0.0075, 0.0016, 0.0003, 0.0002)
    back.ring(0.0, 0.0478, 0.0026, 0.0003, 0.0004)
    back.disc(0.0, 0.0478, 0.0011, 0.0004)
    for side in (-1, 1):
        for i in range(8):
            back.line([(side * 0.0072, low + 0.0035 + i * 0.0022), (side * 0.0118, low + 0.0035 + i * 0.0022)], 0.0005, 0.0003)
    for i in range(6):
        back.line([(-0.0088, high + 0.0008 + i * 0.0009), (0.0088, high + 0.0008 + i * 0.0009)], 0.00025, 0.0002)
    rng = np.random.default_rng(zlib.crc32(name.encode()) + 7)
    for side in (left, right):
        side.gouges(16, rng, (y0, y1 + reach), (0.02, high), (0.002, 0.01), (0.00015, 0.00036))
    top.gouges(6, rng, (y0, y1), (-0.01, 0.01), (0.002, 0.006), (0.00015, 0.0003))
    return e


_DRAWN = {
    "rifle_allround": lambda: _carbine("rifle_allround", 0.3375),
    "rifle_silenced": lambda: _carbine("rifle_silenced", 0.378, 0.164),
    "pistol_standard": lambda: _pistol("pistol_standard", rear=-0.0255, shoulder=0.0024),
    "pistol_silenced": lambda: _pistol("pistol_silenced", -0.056, 0.112, port=(0.008, 0.045), rear=-0.022, shoulder=0.0078, reach=0.15, frame_words=False),
    "pistol_burst": lambda: _pistol("pistol_burst", -0.06, 0.112, 0.0618, (0.006, 0.044), -0.024, 0.0026, 0.05, frame_words=False),
    "pistol_dual": lambda: _pistol("pistol_dual", -0.05, 0.137, 0.0588, rear=-0.017, shoulder=0.0072, half=0.034),
}


def _blade(e, y0, y1, low, high, words=(), dark=False):
    """Bare steel: marks of the belt across it, a stamp on both sides. words: (text, y, z, size)."""
    rng = np.random.default_rng(5)
    for side in (e.left, e.right):
        side.grind(y0, y1, low, high, rng)
        for text, y, z, size in words:
            side.text(text, y, z, size, 0.00028, 0.45 if dark else 0.0)


def _crowbar(e):
    for side in (e.left, e.right):
        side.text("SZ  600 MM  DROP FORGED", 0.2, 0.0005, 0.0042, -0.00035)
        side.line([(0.09, 0.0085), (0.32, 0.0085)], 0.0004, 0.0002)


def _axe(e):
    e.left.text("FIRE  3", 0.392, 0.003, 0.0085, 0.0004, 0.35)
    e.left.text("SZ 2.0 KG", 0.392, -0.013, 0.004, 0.0003)
    e.right.text("SUBNETZERO", 0.392, 0.002, 0.0055, 0.0003)
    rng = np.random.default_rng(3)
    for side in (e.left, e.right):
        side.grind(0.335, 0.462, -0.128, -0.1, rng, 5000)


def _stamped(name, wood=False, leaf=True):
    """The three relatives with a receiver of pressed sheet: rings around the rivets, assembly numbers, scale of the rear sight."""
    def draw(e):
        left, right, top, back = e.sides()
        digits, rng = serial(name)[3:], np.random.default_rng(11)
        for side in (left, right):
            for y, z in ((0.21, 0.0465), (0.1915, 0.0465), (0.21, 0.0335), (0.1565, 0.0255), (0.0945, 0.0315), (0.0925, 0.0195), (0.0762, 0.0232), (-0.0168, 0.0295), (0.034, 0.0165), (-0.0438, 0.042)):
                side.ring(y, z, 0.0044, 0.0003, 0.0004)
            # Edge of the cover over the receiver, seam of the front trunnion
            side.line([(-0.05, 0.0462), (0.19, 0.0472)], 0.0004, 0.0004)
            side.line([(0.1985, 0.03), (0.1985, 0.062)], 0.0004, 0.0003)
            if wood:
                side.ring(-0.205, 0.004, 0.0062, 0.0005, 0.0004)
                side.text("3/6", -0.205, 0.004, 0.0028, 0.0004)
            # Where hands, magazines and slings rub: lower edge of the receiver, edge of the cover, around the well
            side.worn([(-0.055, 0.0062), (0.0, 0.0095), (0.095, 0.0125)], 0.0011, rng)
            side.worn([(0.1, 0.0135), (0.165, 0.017), (0.215, 0.0195)], 0.0014, rng)
            side.worn([(-0.045, 0.0495), (0.19, 0.0505)], 0.0008, rng, 0.6)
            side.worn([(0.218, 0.022), (0.218, 0.056)], 0.0008, rng)
        # The lever has scratched an arc into the right side.
        for radius in (0.098, 0.101, 0.1035):
            right.worn([(0.004 + radius * math.cos(a), 0.0365 + radius * math.sin(a)) for a in (math.radians(d) for d in range(-9, 13, 3))], 0.0005, rng, 0.9)
        # Slope at the rear end of the cover, right in front of the eyes: number, groove around the button, worn all over
        back.text(digits, 0.0, 0.0765, 0.0032, 0.0003)
        frame = [(-0.0085, 0.0565), (-0.0085, 0.0715), (0.0085, 0.0715), (0.0085, 0.0565), (-0.0085, 0.0565)]
        back.line(frame, 0.0007, 0.0004)
        back.worn(frame, 0.0012, rng)
        back.worn([(-0.0125, 0.079), (0.0125, 0.079)], 0.0012, rng)
        for _ in range(90):
            x, z, a, size = rng.uniform(-0.017, 0.017), rng.uniform(0.05, 0.08), rng.normal(1.3, 0.7), rng.uniform(0.0008, 0.006)
            back.line([(x, z), (x + size * math.cos(a), z + size * math.sin(a))], 0.0001, rng.uniform(0.00004, 0.00015))
        left.text(digits, 0.2095, 0.057, 0.0032, 0.0003, 0.3)
        left.text(digits, 0.004, 0.0755, 0.0032, 0.00025, 0.5)
        left.text("SUBNETZERO WORKS", 0.135, 0.0415, 0.0019, 0.0002, 0.5)
        right.text("AUTO", 0.1175, 0.0445, 0.0022, 0.00025, 0.7)
        right.text("SEMI", 0.1175, 0.032, 0.0022, 0.00025, 0.7)
        right.text(digits, 0.155, 0.058, 0.0024, 0.0002, 0.3)
        top.text(digits, 0.004, 0.0, 0.0034, 0.00025, 0.35, turn=-90)
        if leaf:
            for i in range(8):
                y = 0.2105 + i * 0.0047
                top.text(str(i + 1), y, 0.0036 if i % 2 else -0.0036, 0.0022, 0.0002, 0.9, turn=-90)
                top.line([(y - 0.0018, -0.0055), (y - 0.0018, 0.0055)], 0.00025, 0.0002, 0.5)
    return draw


# Milled and pressed areas, seams, checkering and signs of the other weapons. All in centimeters: ("panel", y0, y1, z0, z1, depth in mm) on both sides,
# ("line", y0, z0, y1, z1), ("pin", y, z, mm), ("scroll", y, z, radius, start in degrees, side), ("diamonds", corners), ("text", words, y, z, size in mm, paint) on the left.
_PLACED = {
    "smg_compact": [("panel", -10.8, -2, 4.2, 6.6, 0.45), ("panel", 5.8, 14.2, 4.0, 5.5, 0.45), ("line", -11.8, 7.0, 15.2, 7.0), ("text", "9 MM ONLY", -6.4, 5.4, 2.2, 0.35), ("text", "PUSH", 13.6, 3.0, 1.4, 0.5)],
    "smg_cheap": [("line", -11.4, 4.3, 15.4, 4.3), *(("pin", y, 7.3, 1.3) for y in range(-10, 15, 3)), ("panel", 0.8, 6.5, 4.7, 6.3, 0.4), ("text", "OPEN BOLT", 3.6, 5.5, 2.4, 0.5)],
    "smg_fast": [("panel", -10.6, -3.2, 3.6, 6.3, 0.5), ("panel", 4.6, 11.8, 3.2, 4.9, 0.5), ("line", -11.8, 2.9, 13, 2.9), ("text", "D10  1200 RPM", 8.2, 4.05, 2.1, 0.4)],
    "smg_silenced": [("panel", 3.2, 13.6, 3.9, 5.5, 0.45), ("panel", -10.8, -5.4, 3.9, 5.9, 0.45), ("line", -10.8, 7.0, 14, 7.0), ("text", "SUPPRESSOR  9 MM", 26.5, 5.5, 2.6, 0.55), ("text", "HOT AFTER USE", 26.5, 4.95, 1.5, 0.4)],
    "smg_large": [("panel", -11.2, -4.4, 4.0, 6.4, 0.45), ("line", -12, 6.9, 14, 6.9), ("line", 8.2, 1.8, 8.2, 7.2), ("text", "HELICAL FEED  64", 19, 0.9, 2.6, 0.5)],
    "smg_piercing": [("panel", -11.2, -0.6, 4.5, 7.2, 0.5), ("panel", 9.4, 18.6, 4.4, 5.9, 0.5), ("line", -12, 7.75, 18, 7.75), ("panel", 7.4, 11.6, -0.8, 1.6, 0.4), ("text", "5 MM AP", 14, 5.15, 2.4, 0.4)],
    "rifle_budget_b": [("panel", 7.5, 26.5, 3.4, 5.8, 0.6), ("panel", -32, -14.5, 0.6, 5.8, 0.6), ("line", -33.5, 6.3, 28, 6.3), ("text", "BULLPUP  5.6 MM", 17, 4.6, 3.2, 0.35), ("text", "COMPACT WEAPON SYSTEM", -15, 6.2, 4.2, 0.95), ("text", "1  3  30", -2.2, 3.4, 1.9, 0.7)],
    "rifle_burst": [("panel", -9.6, -2.4, 4.0, 6.5, 0.45), ("panel", 6.2, 14, 4.0, 6.5, 0.45), ("panel", 8.9, 13.9, -1.3, 1.9, -0.5), ("text", "S  1  3", -1.8, 1.9, 1.7, 0.7)],
    "rifle_scoped": [("panel", -11.2, 0.6, 4.1, 7.0, 0.5), ("panel", 9.2, 14.4, 4.1, 5.8, 0.5), ("panel", 9.2, 14.2, 2.0, 3.0, -0.4), ("text", "V8  MARKSMAN", -5.2, 5.5, 2.4, 0.35)],
    "shotgun_pump": [("panel", -6.8, 0.8, 2.2, 5.4, 0.35), ("line", -8.4, 6.0, 11, 6.0), ("text", "12 GA  3 IN  SMOOTH BORE", 25, 5.3, 2.0, 0.3), ("line", 9.8, 0.8, 9.8, 6.2)],
    "shotgun_semi": [("panel", 7.2, 11.6, 1.6, 5.6, 0.4), ("line", -9, 6.2, 12, 6.2), ("text", "12 GA  3 IN", 22, 5.6, 2.2, 0.3)],
    "shotgun_auto": [("panel", -12.4, -1.6, 3.9, 7.0, 0.5), ("panel", 10.2, 16.6, 3.9, 6.0, 0.5), ("text", "12 GA  FULL AUTO", -7, 5.4, 2.4, 0.4), ("line", -13.4, 7.5, 17, 7.5)],
    "shotgun_sawed": [("scroll", -0.6, 3.6, 0.85, 20, 1), ("scroll", -3.4, 3.7, 0.8, 200, -1), ("scroll", 5.3, 2.9, 0.65, 90, 1), ("scroll", -5.2, 5.0, 0.45, 0, 1), ("line", -5.9, 2.0, 6, 2.0), ("text", "12 GA", 12, 5.6, 2.6, 0.3)],
    "sniper_light": [("diamonds", ((13, 3.3), (28, 3.5), (26, 1.5), (15, 1.0))), ("diamonds", ((-5.6, -0.6), (-9.2, 0.9), (-12, -0.6), (-10.4, -2.9), (-7, -3.2))), ("text", "7.6 MM  MATCH", 18, 5.6, 2.0, 0.3), ("line", -7.4, 4.95, 12.6, 4.95)],
    "sniper_heavy": [("panel", -9.4, 0.2, 4.9, 6.8, 0.4), ("panel", -8.4, 3.6, 2.1, 3.7, 0.5), ("panel", 7.6, 13, 0.1, 2.9, -0.5), ("line", -10.6, 7.3, 15.8, 7.3), ("text", "12.7 MM  HEAVY BARREL", 26, 5.9, 2.4, 0.4)],
    "sniper_auto": [("panel", 9.6, 15, -0.9, 2.5, -0.5), ("panel", 4.6, 15.2, 4.1, 5.0, 0.4), ("line", -11.5, 7.6, 16, 7.6), ("text", "7.6 MM  MATCH", 12.2, 0.9, 2.4, 0.4)],
    "sniper_auto_b": [("panel", -11, -4.4, 4.0, 7.0, 0.5), ("panel", 4.6, 15.2, 4.0, 5.7, 0.5), ("panel", 9.2, 15.2, -0.9, 2.6, -0.5), ("text", "D8  MATCH", 12.2, 0.9, 2.6, 0.4)],
    "sniper_lever": [("scroll", -3.6, 5.2, 0.8, 200, -1), ("scroll", 7.6, 5.0, 0.95, 20, 1), ("scroll", 5.0, 5.2, 0.7, 160, -1), ("scroll", -0.6, 5.0, 0.75, 0, 1), ("line", -6.2, 1.5, 9.8, 1.5), ("line", -6.2, 6.5, 9.8, 6.5), ("line", 9.7, 1.5, 9.7, 6.5), ("text", ".38  LEVER ACTION", 24, 5.7, 2.2, 0.3)],
    "mg_light": [("panel", 7.8, 14.4, 4.0, 6.2, 0.5), ("line", -11.8, 7.35, 15, 7.35), ("text", "HOT BARREL", 24, 7.6, 2.4, 0.5)],
    "mg_medium": [("panel", -11.4, -6.2, 3.0, 6.8, 0.5), ("line", -12, 7.6, 7, 7.6), ("text", "CLOSE COVER BEFORE FIRING", 0, 7.95, 1.7, 0.7), ("text", "BELT 100   7.6 MM", 14.6, -1.7, 5.0, 0.8)],
    "mg_heavy": [("text", "BELT 250   7.6 MM", -6, -2.2, 6.0, 0.8), ("text", "KEEP HANDS CLEAR", 7.4, 5.6, 1.6, 0.7)],
    "grenade_launcher": [("text", "6 X 40 MM", 9.2, 5.4, 3.4, 0.7), ("text", "SZ", 9.2, 0.6, 3.4, 0.5), ("text", "40 MM  HE  SMOKE", 28.5, 6.4, 2.8, 0.6)],
    "flamethrower": [("text", "FLAMMABLE", 13.9, -3.7, 6.0, 0.85), ("text", "FUEL MIX  2 L", 13.9, -4.8, 3.0, 0.7), ("panel", -10, -3, 5.4, 6.4, 0.4)],
    "crossbow": [("text", "DRAW 150 LBS", 16, 2.7, 2.6, 0.5), ("line", -9, 1.4, 14, 1.0)],
    "taser": [("text", "50 000 V", 6.4, 3.2, 2.4, 0.8)],
}


# Marks of a wax pencil in a field of one by one, as seen from the left side
_CHALK = {
    "tally": [[(0.05, 0.95), (0.0, 0.05)], [(0.3, 1.0), (0.27, 0.0)], [(0.55, 0.96), (0.52, 0.04)], [(0.8, 1.0), (0.78, 0.02)], [(-0.12, 0.3), (0.4, 0.45), (1.0, 0.78)]],
    "cross": [[(0.0, 1.0), (0.45, 0.5), (1.0, 0.0)], [(0.95, 0.96), (0.5, 0.48), (0.05, 0.02)]],
    "arrow": [[(1.0, 0.45), (0.5, 0.52), (0.0, 0.5)], [(0.34, 0.9), (0.0, 0.5), (0.36, 0.12)]],
    "seven": [[(0.1, 0.9), (0.8, 1.0)], [(0.8, 1.0), (0.45, 0.5), (0.35, 0.0)], [(0.25, 0.48), (0.75, 0.55)]],
}
_BLUE, _WHITE, _YELLOW, _RED = (28, 92, 196), (205, 205, 196), (206, 158, 30), (170, 34, 26)
for _name, *_mark in (("rifle_burst", "arrow", 10.6, 0.2, 2.2, _WHITE), ("mg_light", "tally", -7, 5.4, 2.0, _WHITE), ("shotgun_auto", "cross", 13.4, 5.0, 1.7, _YELLOW), ("smg_large", "seven", -7.8, 5.2, 1.7, _YELLOW), ("sniper_heavy", "tally", 10.4, 1.5, 2.0, _RED),
                      ("rifle_budget_b", "tally", -9.2, 3.3, 2.0, _WHITE), ("mg_medium", "seven", -9, 5.0, 2.4, _YELLOW), ("sniper_auto", "tally", 12.2, 1.0, 1.8, _BLUE)):
    _PLACED[_name].append(("chalk", *_mark))


def _place(e, name, ports):
    left, right, _, _ = e.sides()
    for kind, *values in _PLACED.get(name, ()):
        if kind == "chalk":
            shape, y, z, size, color = values
            left.chalk([[(y / 100 - (a - 0.5) * size / 100, z / 100 + (b - 0.5) * size / 100) for a, b in stroke] for stroke in _CHALK[shape]], 0.0016, color, np.random.default_rng(3))
            continue
        if kind == "text":
            words, y, z, size, paint = values
            left.text(words, y / 100, z / 100, size / 1000, 0.00022, paint)
            continue
        for side in (left, right):
            if kind == "panel":
                y0, y1, z0, z1, depth = values
                y0, y1, z0, z1 = (v / 100 for v in (y0, y1, z0, z1))
                # The opening for the cases stays free.
                if side is left or not any(y0 < b + 0.004 and y1 > a - 0.004 and z0 < d + 0.004 and z1 > c - 0.012 for a, b, c, d, _ in ports):
                    side.panel(y0, y1, z0, z1, 0.003, depth / 1000, 0.0004)
            elif kind == "line":
                a, b, c, d = (v / 100 for v in values)
                side.line([(a, b), (c, d)], 0.0004, 0.00035)
            elif kind == "pin":
                side.pin(values[0] / 100, values[1] / 100, values[2] / 1000)
            elif kind == "scroll":
                y, z, radius, start, turn = values
                side.scroll(y / 100, z / 100, radius / 100, start, side=turn)
            else:
                side.diamonds([(y / 100, z / 100) for y, z in values[0]], 0.0013, 0.00045)


# What single weapons carry besides the letters that their builder has placed.
_EXTRA = {
    "knife": lambda e: _blade(e, 0.056, 0.236, -0.016, 0.014, (("SZ", 0.0665, 0.001, 0.004), ("FIELD  420", 0.142, 0.0014, 0.0024)), True),
    "machete": lambda e: _blade(e, 0.07, 0.459, -0.038, 0.0255, (("SUBNETZERO WORKS", 0.13, -0.002, 0.004), ("SZ  18 IN", 0.36, -0.004, 0.005)), True),
    "butter_knife": lambda e: _blade(e, 0.075, 0.194, -0.0128, 0.0093, (("CANTEEN 7", 0.12, -0.001, 0.0026), ("STAINLESS", 0.15, -0.001, 0.0017))),
    "throwing_knife": lambda e: _blade(e, 0.04, 0.158, -0.015, 0.015, (("SZ", 0.1, 0.0, 0.004), ("3/6", 0.055, 0.0, 0.0024))),
    "crowbar": _crowbar,
    "axe": _axe,
    "rifle_heavy": _stamped("rifle_heavy", wood=True),
    "rifle_heavy_scoped": _stamped("rifle_heavy_scoped"),
    "rifle_budget": _stamped("rifle_budget", leaf=False),
}


def _general(name, low, high):
    """For weapons without a drawing of their own: letters, numbers and wear at the places that their builder has named. low and high are the corners of the model."""
    # The second pistol of a pair lies a whole number of pictures beside the first.
    half = 0.034 if name == "pistol_dual" else max(abs(low[0]), abs(high[0])) + 0.002
    e = Etching(low[1] - 0.002, high[1] + 0.002, low[2] - 0.002, high[2] + 0.002, half=half, seed=zlib.crc32(name.encode()), wear=1.3, top=(-1.0, 1.0), back=(-1.0, 1.0))
    left, right, top, _ = e.sides()
    title, calibre = ENGRAVED.get(name, (None, None))
    marks = list(weapon_parts.MARKS)
    # What is written on the rail or above does not belong on the trigger guard below.
    top.near = min((mark[3] - 0.004 for mark in marks if mark[0] == "rail"), default=0.0)
    ports = [mark[1:] for mark in marks if mark[0] == "port"]
    _place(e, name, ports)
    # Single deep scratches, more on small weapons that are carried in the belt
    rng = np.random.default_rng(zlib.crc32(name.encode()) + 7)
    area = (left.y1 - left.y0) * (left.high - left.low)
    for side in (left, right):
        side.gouges(round(min(90, max(24, area * 900))), rng, length=(0.003, 0.012 if area < 0.06 else 0.016))
    top.gouges(round((left.y1 - left.y0) * 45), rng, v=(-0.012, 0.012), length=(0.002, 0.007))
    seen = 1
    for kind, *mark in marks:
        if kind == "number":
            y, z, size, dark = mark
            paint = 0.0 if dark else 0.95
            if title:
                left.text(f"\u00d8 {title}", y, z + size * 0.46, size * 0.68, 0.00024, paint)
                left.text(f"SUBNETZERO WORKS   {calibre if calibre.startswith('CAL') else 'CAL ' + calibre}", y, z - size * 0.17, size * 0.25, 0.0002, paint * 0.8)
                left.text(serial(name), y, z - size * 0.65, size * 0.34, 0.00022, paint)
            else:
                left.text(serial(name), y, z, size * 0.6, 0.00024, paint)
            if not any(y0 - 0.02 < y < y1 + 0.02 and z0 - size < z < z1 + size for y0, y1, z0, z1, _ in ports):
                right.text(serial(name), y, z, size * 0.36, 0.0002, paint * 0.7)
        elif kind == "selector":
            left.text(mark[0], *mark[1:], 0.0019, 0.0002, 0.75)
        elif kind == "port" and calibre:
            y0, y1, z0, z1, seam = mark
            if y1 - seam > 0.01:
                right.text(calibre, (seam + y1) / 2, (z0 + z1) / 2 - (z1 - z0) * 0.1, 0.0016, 0.00018, 0.3)
        elif kind == "scope":
            turret, dial, rear, _, axis, eye = mark
            e.back.near = -rear - 0.003  # not on what lies in front of it
            # Around the rear lens, large in view while aiming
            words = "8 X 40   MULTI COATED   SUBNETZERO WORKS"
            for i, letter in enumerate(words):
                a = math.radians(66 - 132 * i / (len(words) - 1))
                e.back.text(letter, eye * 0.885 * math.sin(-a), axis + eye * 0.885 * math.cos(a), 0.00105, 0.0001, 0.8, turn=math.degrees(a))
            top.text("UP", turret, 0.0, 0.0034, 0.0002, 0.9, turn=-90)
            for i in range(24):
                a, size = math.radians(i * 15), 0.0016 if i % 3 == 0 else 0.0009
                top.line([(turret + 0.0096 * math.cos(a), 0.0096 * math.sin(a)), (turret + (0.0096 - size) * math.cos(a), (0.0096 - size) * math.sin(a))], 0.0003, 0.0002, 0.85)
            for i, words in enumerate(("4", "6", "8")):
                top.text(words, dial - 0.0085, (i - 1) * 0.0075, 0.0028, 0.0002, 0.9, turn=-90)
        elif kind == "rail":
            y0, y1, _ = mark
            count = max(1, round((y1 - y0) / 0.01))
            step = (y1 - y0 - 0.0048) / max(count - 1, 1)
            for i in range(0, count, 2):
                if any(a - 0.004 < y0 + i * step < b for kind_, _, _, a, b, *_ in (m for m in marks if m[0] == "scope")):
                    continue  # it would be written on the tube above
                top.text(f"T{seen + i}", y0 + i * step + 0.0024, 0.0, 0.0026, 0.00016, 0.85, turn=-90)
            seen += count
    if name in _EXTRA:
        _EXTRA[name](e)
    return e


def etching(name, item):
    """The drawing for this weapon. item is a first version of its model, built only to know its size and the places of the letters."""
    if name in _DRAWN:
        return _DRAWN[name]()
    corners = [[pick(v.co[i] for v in item.data.vertices) for i in range(3)] for pick in (min, max)]
    return _general(name, *corners)
