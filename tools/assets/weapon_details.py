"""What is engraved, stamped and pressed into the single weapons, see etch.py. Drawn after photographs of real ones of the same kind,
but every name, number and sign is invented. Places are those of the builders in meters.
"""
import zlib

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


def _carbine(name, guard):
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
    left.panel(0.028, 0.118, 0.0465, 0.0655, 0.004, -0.0006, 0.0005)
    left.panel(-0.092, 0.012, 0.0475, 0.0655, 0.004, 0.00045, 0.0003)
    left.text("R5  FLAT TOP  7075", -0.04, 0.0565, 0.0021, 0.0002, 0.35)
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
    for first, last, letter, start in ((-0.105, 0.152, "T", 1), (0.1675, guard - 0.0015, "T", 27)):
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


def _pistol(name, y0=-0.058, y1=0.128, high=0.0612, port=(0.010, 0.047), rear=-0.02, shoulder=0.0042, reach=0.0, frame_words=True):
    """Self-loading pistols of automatic(): y0 and y1 are the ends of the slide, rear is where its finger cuts end."""
    title, calibre = ENGRAVED[name]
    e = Etching(y0 - 0.02, y1 + 0.06 + reach, -0.18, 0.09, half=0.03, wear=1.6, seed=zlib.crc32(name.encode()), top=(0.045, 0.1), back=(-y0 - 0.02, -y0 + 0.02))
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
    left.text(f"\u00d8 {title}", middle, 0.0468, 0.0034, 0.00024, 0.55)
    left.text("SUBNETZERO WORKS", middle, 0.0412, 0.0015, 0.0002, 0.45)
    left.text(f"CAL {calibre}", y1 - 0.012, 0.0386, 0.0014, 0.0002, 0.45)
    left.text(serial(name), 0.0845, 0.0229, 0.0021, 0.00022, 0.6)
    right.text(serial(name), 0.0845, 0.0229, 0.0021, 0.00022, 0.6)
    right.text(serial(name), y1 - 0.024, 0.0432, 0.0023, 0.00022, 0.5)
    right.text(f"{calibre}", (port[0] + port[1]) / 2, high - 0.0078, 0.0023, 0.0002, 0.35)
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
    return e


_DRAWN = {
    "rifle_allround": lambda: _carbine("rifle_allround", 0.3375),
    "rifle_silenced": lambda: _carbine("rifle_silenced", 0.378),
    "pistol_standard": lambda: _pistol("pistol_standard", rear=-0.0255, shoulder=0.0024),
    "pistol_silenced": lambda: _pistol("pistol_silenced", -0.056, 0.112, port=(0.008, 0.045), rear=-0.022, shoulder=0.0078, reach=0.15, frame_words=False),
}


def _general(name, low, high):
    """For weapons without a drawing of their own: letters, numbers and wear at the places that their builder has named. low and high are the corners of the model."""
    # The second pistol of a pair lies a whole number of pictures beside the first.
    half = 0.034 if name == "pistol_dual" else max(abs(low[0]), abs(high[0])) + 0.002
    e = Etching(low[1] - 0.002, high[1] + 0.002, low[2] - 0.002, high[2] + 0.002, half=half, seed=zlib.crc32(name.encode()), wear=1.3, top=(-1.0, 1.0), back=(-1.0, 1.0))
    left, right, top, _ = e.sides()
    title, calibre = ENGRAVED.get(name, (None, None))
    marks = list(weapon_parts.MARKS)
    ports = [mark[1:] for mark in marks if mark[0] == "port"]
    seen = 1
    for kind, *mark in marks:
        if kind == "number":
            y, z, size, dark = mark
            paint = 0.0 if dark else 0.6
            if title:
                left.text(f"\u00d8 {title}", y, z + size * 0.42, size * 0.56, 0.00024, paint)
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
        elif kind == "rail":
            y0, y1, _ = mark
            count = max(1, round((y1 - y0) / 0.01))
            step = (y1 - y0 - 0.0048) / max(count - 1, 1)
            for i in range(0, count, 2):
                top.text(f"T{seen + i}", y0 + i * step + 0.0024, 0.0, 0.0026, 0.00016, 0.85, turn=-90)
            seen += count
    return e


def etching(name, item):
    """The drawing for this weapon. item is a first version of its model, built only to know its size and the places of the letters."""
    if name in _DRAWN:
        return _DRAWN[name]()
    corners = [[pick(v.co[i] for v in item.data.vertices) for i in range(3)] for pick in (min, max)]
    return _general(name, *corners)
