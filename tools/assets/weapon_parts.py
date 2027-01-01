"""Building blocks of the weapons: lofted bodies, real cut-outs, and the parts that most weapons share.

The shapes follow the usual construction of each class of weapon, but no real product, name or marking.
Weapons point to +Y, up is +Z, the right side (where the cases leave) is +X. Everything is in meters.
"""
import math
import zlib

import bpy
import bmesh
from mathutils import Matrix, Vector

from modeling import _finish, keep, marking, outwards, plate, split_faces
from modeling import box as _box, lathe as _lathe, peg as _peg, ring as _ring


def box(center, size, material, bevel=0.002, tilt=0.0, segments=1):
    """Like the box of modeling, but with a plain chamfer: most of them are tiny."""
    return _box(center, size, material, bevel, tilt, segments)


def _sides(radius, wanted):
    """Small round parts need fewer corners to look round."""
    for limit, count in ((0.0025, 12), (0.005, 20), (0.0085, 28), (0.013, 36), (0.021, 48)):
        if radius < limit:
            # Fewer than twelve are meant to be corners, all others only say how round it was once.
            return wanted if wanted < 12 else count
    return 56 if wanted >= 12 else wanted


def lathe(profile, z, material, x=0.0, hole=0.0, sides=32, bevel=0.0):
    return _lathe(profile, z, material, x, hole, _sides(max(r for _, r in profile), sides), bevel)


def peg(center, radius, length, material, axis="X", sides=20, bevel=0.0008):
    return _peg(center, radius, length, material, axis, _sides(radius, sides), bevel)


def ring(center, outer, inner, length, material, sides=40):
    return _ring(center, outer, inner, length, material, _sides(outer, sides))


# ---------- Lofts ----------

def loft(rings, material, name="loft", closed=False):
    """Skin over a row of outlines with the same number of points."""
    bm = bmesh.new()
    loops = [[bm.verts.new(p) for p in points] for points in rings]
    for a, b in zip(loops, loops[1:] + loops[:1] if closed else loops[1:]):
        for i in range(len(a)):
            j = (i + 1) % len(a)
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if not closed:
        bm.faces.new(loops[0])
        bm.faces.new(loops[-1])
    return _finish(bm, name, material, 0, 0)


def outline(low, high, top, bottom, r_top, r_bottom, steps):
    """Cross-section (x, height) with four round corners. One step makes a straight chamfer."""
    corners = [((bottom / 2, low), r_bottom), ((top / 2, high), r_top), ((-top / 2, high), r_top), ((-bottom / 2, low), r_bottom)]
    result = []
    for i, (point, radius) in enumerate(corners):
        here = Vector(point)
        before, after = Vector(corners[i - 1][0]) - here, Vector(corners[(i + 1) % 4][0]) - here
        cut = max(0.00005, min(radius, before.length * 0.497, after.length * 0.497))
        start, end = here + before.normalized() * cut, here + after.normalized() * cut
        for step in range(steps + 1):
            # Weighted curve, so that the corner is a real quarter circle.
            t = step / steps
            a, b, c = (1 - t) ** 2, 2 * t * (1 - t) * 0.7071, t * t
            result.append((start * a + here * b + end * c) / (a + b + c))
    return result


def S(y, low, high, width, r=0.003, bottom=None, rb=None, lean=0.0):
    """Station of a body: position along the barrel, lower and upper edge, width at the top and bottom, radii. lean tilts the cut."""
    return (y, low, high, width, width if bottom is None else bottom, r, r if rb is None else rb, lean)


def _between(stations, steps):
    """More stations on a smooth curve through the given ones."""
    if steps < 2:
        return list(stations)
    result = []
    for i in range(len(stations) - 1):
        p0, p1, p2, p3 = stations[max(i - 1, 0)], stations[i], stations[i + 1], stations[min(i + 2, len(stations) - 1)]
        for step in range(steps):
            t = step / steps
            row = []
            for a, b, c, d in zip(p0, p1, p2, p3):
                value = 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
                # Never further than the neighbours, or thin parts would bulge.
                row.append(min(max(value, min(b, c)), max(b, c)))
            result.append(tuple(row))
    result.append(tuple(stations[-1]))
    return result


def _capped(stations, cap):
    """Chamfer at both ends."""
    if cap <= 0:
        return stations

    def smaller(station, step):
        y, low, high, top, bottom, rt, rb, lean = station
        return (y + step, low + cap, high - cap, top - 2 * cap, bottom - 2 * cap, max(rt - cap, 0.0002), max(rb - cap, 0.0002), lean)

    first, last = stations[0], stations[-1]
    return [smaller(first, 0), (first[0] + cap, *first[1:]), *stations[1:-1], (last[0] - cap, *last[1:]), smaller(last, 0)]


def body(stations, material, smooth=1, steps=3, cap=0.0012, x=0.0):
    """Part along the barrel, given by its cross-sections S(...)."""
    rings = []
    for y, low, high, top, bottom, rt, rb, lean in _capped(_between(stations, smooth), cap):
        rings.append([(x + px, y + pz * lean, pz) for px, pz in outline(low, high, top, bottom, rt, rb, steps)])
    return loft(rings, material, "body")


def P(y, z, depth, width, r=0.006, back=None, rb=None, turn=0.0):
    """Station of a column: middle (y, z), depth along the weapon, width at the front and back, radii, tilt in degrees."""
    return (y, z, depth, width, width if back is None else back, r, r if rb is None else rb, turn)


def column(stations, material, smooth=1, steps=4, cap=0.0012, x=0.0):
    """Upright part such as a grip or a magazine, from top to bottom."""
    rows = _between(stations, smooth)
    if cap > 0:
        def smaller(row, along):
            y, z, depth, front, back, rf, rb, turn = row
            a = math.radians(turn)
            return (y - math.sin(a) * along, z + math.cos(a) * along, depth - 2 * cap, front - 2 * cap, back - 2 * cap, max(rf - cap, 0.0002), max(rb - cap, 0.0002), turn)
        rows = [smaller(rows[0], cap), *rows, smaller(rows[-1], -cap)]
    rings = []
    for y, z, depth, front, back, rf, rb, turn in rows:
        c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        rings.append([(x + px, y + along * c, z + along * s) for px, along in outline(-depth / 2, depth / 2, front, back, rf, rb, steps)])
    return loft(rings, material, "column")


def rounded(path, radius, steps=4):
    """Open line with round corners."""
    points = [Vector(p) for p in path]
    result = [points[0]]
    for a, here, b in zip(points, points[1:], points[2:]):
        before, after = a - here, b - here
        cut = min(radius, before.length * 0.48, after.length * 0.48)
        start, end = here + before.normalized() * cut, here + after.normalized() * cut
        result += [start.lerp(here, i / steps).lerp(here.lerp(end, i / steps), i / steps) for i in range(steps + 1)]
    return result + [points[-1]]


def curve(points, steps=3):
    """Soft line through points on a plane or in space."""
    points = [Vector(p) for p in points]
    result = []
    for i in range(len(points) - 1):
        p0, p1, p2, p3 = points[max(i - 1, 0)], points[i], points[i + 1], points[min(i + 2, len(points) - 1)]
        for step in range(steps):
            t = step / steps
            result.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    return result + [points[-1]]


def strip(path, width, thick, material, r=0.0008, x=0.0, closed=False, steps=2):
    """Bent bar in the side view: path is a line of (y, z)."""
    points = [Vector(p) for p in path]
    count = len(points)
    rings = []
    for i, point in enumerate(points):
        before = points[i - 1] if closed or i > 0 else None
        after = points[(i + 1) % count] if closed or i < count - 1 else None
        a = (point - before).normalized() if before is not None else (after - point).normalized()
        b = (after - point).normalized() if after is not None else a
        normal = Vector((-(a + b).y, (a + b).x)).normalized()
        stretch = 1 / max(0.45, normal.dot(Vector((-b.y, b.x))))
        size = thick[i] if isinstance(thick, (list, tuple)) else thick
        rings.append([(x + px, *(point + normal * h * stretch)) for px, h in outline(-size / 2, size / 2, width, width, r, r, steps)])
    return loft(rings, material, "strip", closed)


def wire(path, radius, material, sides=14, closed=False):
    """Round bar along a line in space."""
    points = [Vector(p) for p in path]
    direction = (points[1] - points[0]).normalized()
    side = direction.orthogonal().normalized()
    rings = []
    for i, point in enumerate(points):
        a = points[i - 1] if i > 0 or closed else point
        b = points[(i + 1) % len(points)] if i < len(points) - 1 or closed else point
        way = (b - a).normalized()
        side = (side - way * side.dot(way)).normalized()
        up = way.cross(side)
        size = radius[i] if isinstance(radius, (list, tuple)) else radius
        rings.append([point + side * size * math.cos(t) + up * size * math.sin(t) for t in (2 * math.pi * k / sides for k in range(sides))])
    return loft(rings, material, "wire", closed)


def knurled(profile, z, material, x=0.0, teeth=28, depth=0.0006, smooth_ends=1, most=1150):
    """Turned part with a rough surface for the fingers. The first and last rings stay round."""
    bm = bmesh.new()
    teeth = min(teeth, max(8, round(max(r for _, r in profile) * most)))
    sides, rings = teeth * 2, []
    for index, (y, r) in enumerate(profile):
        flat = index < smooth_ends or index >= len(profile) - smooth_ends
        rings.append([bm.verts.new((x + s * math.cos(a), y, z + s * math.sin(a)))
                      for a, s in ((2 * math.pi * i / sides, r if flat or i % 2 else r - depth) for i in range(sides))])
    for a, b in zip(rings, rings[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    return _finish(bm, "knurled", material, 0, 0)


# ---------- Changing parts ----------

def flat(parts):
    for part in parts:
        if isinstance(part, (list, tuple)):
            yield from flat(part)
        else:
            yield part


def move(item, matrix):
    for part in flat([item]):
        part.data.transform(matrix)
    return item


def shift(item, x=0.0, y=0.0, z=0.0):
    return move(item, Matrix.Translation((x, y, z)))


def upright(item):
    """Turns a part from the barrel direction to the vertical."""
    return move(item, Matrix.Rotation(math.radians(90), 4, "X"))


def sideways(item):
    """Turns a part from the barrel direction to the right side."""
    return move(item, Matrix.Rotation(math.radians(-90), 4, "Z"))


def around(item, degrees, z):
    """Turns a part around the barrel axis at the height z."""
    return move(item, Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(degrees), 4, "Y") @ Matrix.Translation((0, 0, -z)))


def _volume(mesh):
    bm = bmesh.new()
    bm.from_mesh(mesh)
    volume = abs(bm.calc_volume(signed=True))
    bm.free()
    return volume


def cut(item, *cutters):
    """Removes the volume of the cutters. They disappear afterwards."""
    cutters = list(flat(cutters))
    group = bpy.data.collections.new("cutters")
    for cutter in cutters:
        if not cutter.data.materials:
            cutter.data.materials.append(item.data.materials[0])
        group.objects.link(cutter)
    before = _volume(item.data)
    for solver in ("EXACT", "MANIFOLD"):
        # Cutters that overlap each other are taken one after the other.
        for cutter in cutters:
            modifier = item.modifiers.new("cut", "BOOLEAN")
            modifier.operation, modifier.object, modifier.solver, modifier.material_mode = "DIFFERENCE", cutter, solver, "TRANSFER"
        bpy.context.view_layer.update()
        mesh = bpy.data.meshes.new_from_object(item.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        item.modifiers.clear()
        # Touching faces sometimes make the exact solver throw away everything.
        if 0.02 * before < _volume(mesh) < before * 1.0001:
            break
    else:
        raise ValueError("cut left nothing over")
    bm = bmesh.new()
    bm.from_mesh(mesh)
    # First triangles, then cleaning: merged points would spoil faces with holes.
    bm.normal_update()
    split_faces(bm)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.00001)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=0.00001)
    bm.to_mesh(mesh)
    bm.free()
    item.data = mesh
    for cutter in cutters:
        bpy.data.objects.remove(cutter)
    bpy.data.collections.remove(group)
    return item


def paint(item, material, where, y=(), z=(), lines=()):
    """Another surface for all faces whose middle and normal fit: where(point, normal).
    The faces are cut at the given places first, so that the border is a clean line. lines are pairs of point and normal."""
    mesh = item.data
    planes = [((0, at, 0), (0, 1, 0)) for at in y] + [((0, 0, at), (0, 0, 1)) for at in z] + list(lines)
    if planes:
        shape = bmesh.new()
        shape.from_mesh(mesh)
        for point, normal in planes:
            bmesh.ops.bisect_plane(shape, geom=[*shape.verts, *shape.edges, *shape.faces], dist=0.00002, plane_co=point, plane_no=normal)
        shape.to_mesh(mesh)
        shape.free()
    mesh.materials.append(material)
    index = len(mesh.materials) - 1
    for face in mesh.polygons:
        if where(face.center, face.normal):
            face.material_index = index
    return item


def slot(y, z, length, height, x=0.0, depth=0.1, r=None):
    """Cutter for a long hole through the side."""
    r = height * 0.499 if r is None else r
    ends = [(y + sy * (length / 2 - r), z + sz * (height / 2 - r), a) for sy, sz, a in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270))]
    points = [(cy + r * math.cos(math.radians(a + t)), cz + r * math.sin(math.radians(a + t))) for cy, cz, a in ends for t in (0, 22.5, 45, 67.5, 90)]
    return prism(points, depth, None, x)


def prism(points, width, material, x=0.0):
    """Plain side view without rounded edges, mostly for cut-outs."""
    bm = bmesh.new()
    loops = [[bm.verts.new((x + side * width / 2, y, z)) for y, z in points] for side in (-1, 1)]
    for i in range(len(points)):
        j = (i + 1) % len(points)
        bm.faces.new((loops[0][i], loops[0][j], loops[1][j], loops[1][i]))
    bm.faces.new(loops[0])
    bm.faces.new(loops[1])
    return _finish(bm, "prism", material, 0, 0)


def block(y0, y1, z0, z1, width, x=0.0, material=None):
    return prism([(y0, z0), (y1, z0), (y1, z1), (y0, z1)], width, material, x)


def bore(y0, y1, radius, z, x=0.0, sides=28, material=None):
    return lathe([(y0, radius), (y1, radius)], z, material, x, sides=sides)


# ---------- Small parts ----------

def pin(y, z, x, m, radius=0.0028, sides=12):
    """End of a pushed-in pin on both sides: dark, with a bright rim and a small dent from the lathe."""
    parts = []
    for side in (-1, 1):
        head = lathe([(-0.001, radius), (0.0005, radius), (0.0009, radius - 0.0005), (0.0009, radius * 0.42), (0.0003, radius * 0.2)], 0, m["park"], sides=sides)
        rim = lathe([(-0.0002, radius + 0.0005), (0.00012, radius + 0.0005), (0.00012, radius)], 0, m["dark"], sides=sides)
        parts += move([head, rim], Matrix.Translation((side * x, y, z)) @ Matrix.Rotation(math.radians(-90 * side), 4, "Z"))
    return parts


def sideways_peg(side, y, z, x, radius, material, sides=16, height=0.0009):
    item = lathe([(-0.001, radius), (height - 0.0004, radius), (height, radius - 0.0005)], 0, material, sides=sides)
    return move(item, Matrix.Translation((side * x, y, z)) @ Matrix.Rotation(math.radians(-90 * side), 4, "Z"))


def bolt_head(y, z, x, m, radius=0.0036, side=1, material="park"):
    """Screw with a hexagonal hole."""
    item = lathe([(-0.003, radius), (0.0011, radius), (0.0017, radius - 0.0006), (0.0017, radius * 0.52), (0.0002, radius * 0.5)], 0, m[material], sides=12)
    hole = lathe([(0.0001, radius * 0.5), (0.0004, radius * 0.5)], 0, m["dark"], sides=6)
    return move([item, hole], Matrix.Translation((side * x, y, z)) @ Matrix.Rotation(math.radians(-90 * side), 4, "Z"))


def cap_screw(y, z, x, m, radius=0.0042, side=1, tall=0.0046, material="bright"):
    """Large bare screw with a real hexagonal hole and a washer below it."""
    head = lathe([(-0.002, radius), (tall - 0.0009, radius), (tall - 0.0003, radius - 0.0003), (tall, radius - 0.0009)], 0, m[material], sides=36)
    cut(head, lathe([(tall - 0.0026, radius * 0.56), (tall + 0.002, radius * 0.56)], 0, m["dark"], sides=6))
    washer = lathe([(-0.002, radius * 1.34), (0.0007, radius * 1.34), (0.001, radius * 1.27)], 0, m[material], sides=36)
    return move([head, washer], Matrix.Translation((side * x, y, z)) @ Matrix.Rotation(math.radians(-90 * side), 4, "Z"))


def slot_screw(y, z, x, m, radius=0.0036, side=1, turn=20.0, material="blued"):
    item = lathe([(-0.003, radius), (0.0008, radius), (0.0014, radius * 0.8)], 0, m[material], sides=20)
    line = box((0, 0.00125, 0), (radius * 0.32, 0.0008, radius * 1.75), m["dark"], 0.0)
    move(line, Matrix.Rotation(math.radians(turn + 40 * side), 4, "Y"))
    return move([item, line], Matrix.Translation((side * x, y, z)) @ Matrix.Rotation(math.radians(-90 * side), 4, "Z"))


def joint(y0, z0, y1, z1, x, m, width=0.0007):
    """Dark gap between two parts, on both sides."""
    length = math.hypot(y1 - y0, z1 - z0)
    parts = []
    for side in (-1, 1):
        line = box((0, 0, 0), (0.0005, length, width), m["dark"], 0.0)
        parts.append(move(line, Matrix.Translation((side * x, (y0 + y1) / 2, (z0 + z1) / 2)) @ Matrix.Rotation(math.atan2(z1 - z0, y1 - y0), 4, "X")))
    return parts


# What is engraved on the left side. Everything is invented, the crossed zero is the sign of the game.
ENGRAVED = {
    "pistol_standard": ("FINCH 9", "9 MM"), "pistol_revolver": ("MULE 44", "CAL .44"), "pistol_burst": ("WOODPECKER 9", "9 MM"), "pistol_dual": ("DUET 9", "9 MM"),
    "pistol_silenced": ("OWLET 9", "9 MM"), "pistol_auto": ("HORNET 9", "9 MM"), "shotgun_pump": ("BEAVER 12", "CAL 12"), "shotgun_sawed": ("FERRET 12", "CAL 12"),
    "shotgun_semi": ("MARTEN 12", "CAL 12"), "shotgun_auto": ("GLUTTON 12", "CAL 12"), "smg_compact": ("WASP 9", "9 MM"), "smg_cheap": ("MIDGE 45", "CAL .45"),
    "smg_fast": ("DRAGONFLY 10", "10 MM"), "smg_silenced": ("MOTH 9", "9 MM"), "smg_large": ("LOCUST 9", "9 MM"), "smg_piercing": ("STINGRAY 5", "5 MM"),
    "rifle_allround": ("KESTREL R5", "5.6 MM"), "rifle_heavy": ("BOAR R7", "7.6 MM"), "rifle_heavy_scoped": ("LYNX R8", "7.6 MM"), "rifle_budget": ("OWL A1", "5.6 MM"), "rifle_budget_b": ("JACKDAW B2", "5.6 MM"),
    "rifle_burst": ("CRANE B3", "7.6 MM"), "rifle_silenced": ("NIGHTJAR S4", "7.6 MM"), "rifle_scoped": ("SPARROWHAWK V8", "5.6 MM"), "sniper_light": ("HERON 30", "7.6 MM"),
    "sniper_heavy": ("HORIZON 50", "12.7 MM"), "sniper_auto": ("GOSHAWK A2", "7.6 MM"), "sniper_auto_b": ("BUZZARD D8", "7.6 MM"), "sniper_lever": ("OCELOT 38", "CAL .38"),
    "mg_light": ("HAMSTER L5", "5.6 MM"), "mg_medium": ("WALRUS M6", "7.6 MM"), "mg_heavy": ("BUFFALO X9", "7.6 MM"),
}


# Where the builders put letters: weapon_details.py draws them finer than a mesh can be. While DRAWN is set the raised letters are left out.
MARKS = []
DRAWN = []


def number(name, y, z, size, x, m):
    """Name, calibre and always the same invented number for the same weapon."""
    MARKS.append(("number", y, z, size, m["mark_light"] is m["dark"]))
    if DRAWN:
        return []
    serial = f"SZ {zlib.crc32(name.encode()) % 9000 + 1000}"
    if name not in ENGRAVED:
        return marking(serial, y, z, size, x, m["mark_light"])
    title, calibre = ENGRAVED[name]
    return [marking(f"\u00d8 {title}", y, z + size * 0.42, size * 0.86, x, m["mark_light"]), marking(f"{calibre}   {serial}", y, z - size * 0.48, size * 0.5, x, m["mark_light"])]


def sling_eye(y, z, m, radius=0.0085, turn=0):
    """Swivel with a foot, below the weapon."""
    parts = [upright(lathe([(-0.005, 0.0042), (0.003, 0.0042), (0.004, 0.003)], 0, m["park"], sides=16)),
             wire([(1.25 * radius * math.cos(a), 0, -radius * 0.95 + radius * 0.75 * math.sin(a)) for a in (2 * math.pi * i / 14 for i in range(14))], 0.0014, m["park"], 6, closed=True)]
    return move(parts, Matrix.Translation((0, y, z)) @ Matrix.Rotation(math.radians(turn), 4, "X"))


# ---------- Rails and handguards ----------

def rail(y0, y1, z, material, width=0.0212, x=0.0, roll=0.0, foot=0.003):
    """Mounting rail: one piece with a dovetail and cross slots. z is the upper side of what it sits on."""
    if not roll and not x:
        MARKS.append(("rail", y0, y1, z))
    half, neck = width / 2, width * 0.37
    tooth = [(neck, -foot), (half, 0.0052), (half - 0.0021, 0.0084)]
    low = [(neck, -foot), (neck, 0.004), (neck - 0.0002, 0.0052)]
    tooth, low = (points + [(-px, pz) for px, pz in reversed(points)] for points in (tooth, low))
    count = max(1, round((y1 - y0) / 0.01))
    step = (y1 - y0 - 0.0048) / max(count - 1, 1) if count > 1 else 0
    rings = []
    for i in range(count):
        start = y0 + i * step
        if i:
            rings.append([(px, start, pz) for px, pz in low])
        rings += [[(px, start, pz) for px, pz in tooth], [(px, start + 0.0048, pz) for px, pz in tooth]]
        if i < count - 1:
            rings.append([(px, start + 0.0048, pz) for px, pz in low])
    return move(loft(rings, material, "rail"), Matrix.Translation((x, 0, z)) @ Matrix.Rotation(math.radians(roll), 4, "Y"))


def tube_guard(y0, y1, radius, z, material, sides=8, inner=None, holes=(), round_=0.0, turn=22.5):
    """Handguard around the barrel. holes: (angle, first y, last y, count, length, height), the angle counts from the top to the right."""
    wall = 0.0032
    inner = inner or radius - wall
    c = 0.0012
    if sides <= 8:
        # Flat sides with softened edges.
        corner = []
        for i in range(sides):
            a = math.radians(turn) + 2 * math.pi * i / sides
            for d in (-0.09, 0.09):
                corner.append((a + d, 1 / math.cos(math.pi / sides - 0.09) * math.cos(math.pi / sides)))
        shape = [(math.cos(a) * k, math.sin(a) * k) for a, k in corner]
        outer = radius / math.cos(math.pi / sides)
    else:
        shape, outer = [(math.cos(2 * math.pi * i / sides), math.sin(2 * math.pi * i / sides)) for i in range(sides)], radius
    rings = [[(px * r, y, z + pz * r) for px, pz in shape] for y, r in ((y0, outer - c), (y0 + c, outer), (y1 - c, outer), (y1, outer - c))]
    item = loft(rings, material, "guard")
    cutters = [bore(y0 - 0.002, y1 + 0.002, inner, z, sides=40)]
    for angle, first, last, count, length, height in holes:
        for i in range(count):
            y = first + (last - first) * i / max(count - 1, 1)
            hole = slot(y, 0, length, height, x=radius, depth=radius * 1.1)
            cutters.append(move(hole, Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(angle - 90), 4, "Y")))
    return cut(item, *cutters)


# ---------- Barrels ----------

def barrel(profile, z, material, bore_radius, x=0.0, sides=32, crown=0.0016):
    """Turned barrel with a recessed muzzle and rifled-looking dark bore."""
    last, r = profile[-1]
    front = [(last - 0.0009, r), (last, r - 0.0009), (last, bore_radius + crown), (last - crown, bore_radius), (last - 0.03, bore_radius)]
    return lathe([*profile[:-1], *front], z, material, x, sides=sides)


def flash_hider(y0, y1, radius, z, m, slots=5, bore_radius=0.0052, material="park", start=90.0):
    """Tube with long slots all around except below."""
    item = lathe([(y0, radius * 0.86), (y0 + 0.003, radius * 0.93), (y0 + 0.007, radius * 0.93), (y0 + 0.008, radius), (y1 - 0.002, radius), (y1, radius - 0.002)], z, m[material], sides=32)
    length = y1 - y0
    cutters = [bore(y0 + length * 0.36, y1 + 0.01, radius * 0.66, z)]
    for i in range(slots):
        hole = slot((y0 + y1) / 2 + length * 0.14, 0, length * 0.5, 0.0032, x=radius, depth=radius * 1.6)
        angle = start - 90 + (i - (slots - 1) / 2) * 300 / slots
        cutters.append(move(hole, Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(angle - 90), 4, "Y")))
    return [cut(item, *cutters), lathe([(y0 + length * 0.3, radius * 0.6), (y0 + length * 0.4, radius * 0.6), (y0 + length * 0.4, bore_radius), (y0 + length * 0.4 - 0.02, bore_radius)], z, m["dark"], sides=24)]


def brake(y0, y1, width, height, z, m, ports=3, bore_radius=0.006, material="park", chamfer=0.003):
    """Muzzle brake with chambers that are open to both sides."""
    item = body([S(y0, z - height * 0.36, z + height * 0.36, width * 0.72, chamfer), S(y0 + 0.006, z - height / 2, z + height / 2, width, chamfer), S(y1, z - height / 2, z + height / 2, width, chamfer)], m[material], steps=2)
    cutters = [bore(y0 + 0.012, y1 + 0.01, bore_radius * 1.25, z)]
    room = (y1 - y0 - 0.012) / ports
    for i in range(ports):
        cutters.append(slot(y0 + 0.011 + room * (i + 0.5) - 0.0015, z, room * 0.58, height * 0.66, depth=width * 2, r=0.0016))
    return cut(item, *cutters)


def suppressor(y0, y1, radius, z, m, material="park", bore_radius=0.0055):
    """Long tube with a grooved end that is held while it is screwed on."""
    profile = [(y0, radius * 0.7), (y0 + 0.002, radius * 0.74), (y0 + 0.010, radius * 0.74), (y0 + 0.012, radius - 0.001), (y0 + 0.013, radius)]
    first = lathe([*profile, (y0 + 0.046, radius), (y0 + 0.047, radius - 0.0008)], z, m[material], sides=48)
    cutters = [move(box((0, y0 + 0.029, radius), (0.0032, 0.026, 0.0026), None, 0.0), Matrix.Translation((0, 0, z)) @ Matrix.Rotation(2 * math.pi * i / 16, 4, "Y")) for i in range(16)]
    tail = [(y0 + 0.046, radius - 0.0008), (y0 + 0.0485, radius - 0.0008), (y0 + 0.049, radius), (y1 - 0.022, radius), (y1 - 0.0215, radius - 0.0007), (y1 - 0.02, radius - 0.0007), (y1 - 0.0195, radius),
            (y1 - 0.0025, radius), (y1, radius - 0.0025), (y1, radius * 0.55), (y1 - 0.0035, radius * 0.5), (y1 - 0.0035, bore_radius), (y1 - 0.03, bore_radius)]
    notches = [move(box((0, y1, radius * 0.86), (0.0045, 0.005, 0.008), None, 0.0), Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.pi / 3 * i, 4, "Y")) for i in range(6)]
    return [cut(first, *cutters), cut(lathe(tail, z, m[material], sides=48), *notches)]


def gas_block(y, z, tube_z, m, radius=0.0105, length=0.026, material="park"):
    """Clamp between the barrel and the gas tube above it, with cross pins."""
    top = tube_z + 0.0075
    item = body([S(y - length / 2, z - radius - 0.003, top, 0.0175, 0.004, radius * 2.2, 0.006), S(y + length / 2, z - radius - 0.003, top, 0.0175, 0.004, radius * 2.2, 0.006)], m[material], cap=0.0015)
    return [item, pin(y - length * 0.22, z - radius * 0.72, radius * 1.02, m, 0.0016, 12), pin(y + length * 0.22, z - radius * 0.72, radius * 1.02, m, 0.0016, 12),
            knurled([(y + length / 2 - 0.001, 0.0052), (y + length / 2 + 0.002, 0.0058), (y + length / 2 + 0.006, 0.0058), (y + length / 2 + 0.007, 0.005)], tube_z, m["steel"], teeth=14, depth=0.0005)]


def tube_cap(m, y, radius, z, material="park"):
    """Rough cap at the front of a magazine tube."""
    return knurled([(y, radius * 0.95), (y + 0.001, radius), (y + 0.013, radius), (y + 0.016, radius * 0.86), (y + 0.0165, radius * 0.4)], z, m[material], teeth=24, depth=0.0007)


# ---------- Receivers ----------

def ejection_port(receiver, y0, y1, z0, z1, x, m, bolt="steel", depth=0.009, cover=True, r=0.0025, split=0.62):
    """Cuts the opening for the cases into the right side. Returns the receiver, the bolt inside and the open cover below."""
    y, z, length, height = (y0 + y1) / 2, (z0 + z1) / 2, y1 - y0, z1 - z0
    MARKS.append(("port", y0, y1, z0, z1, y0 + length * split))
    cut(receiver, shift(slot(y, z, length, height, depth=depth * 2, r=r), x=x))
    inner = x - depth
    seam = y0 + length * split
    carrier = lathe([(y0 - 0.004, height * 0.62), (seam, height * 0.62)], z, m[bolt], x=inner - height * 0.1, sides=32)
    # Notches for the forward assist and the hole of the gas
    cut(carrier, *[block(y0 + 0.004 + i * 0.0026, y0 + 0.0053 + i * 0.0026, z - height * 0.42, z - height * 0.12, 0.006, x=inner + height * 0.52) for i in range(8)],
        *[move(bore(-0.004, 0.004, 0.0011, 0), Matrix.Translation((inner + height * 0.5, seam - offset, z + high * height)) @ Matrix.Rotation(math.radians(90), 4, "Z")) for offset, high in ((0.012, 0.1), (0.0175, 0.1))])
    parts = [
        receiver, carrier,
        # The front part belongs to the barrel.
        lathe([(seam + 0.0008, height * 0.55), (y1 + 0.003, height * 0.55)], z, m["park"], x=inner - height * 0.1, sides=32),
        box((inner + height * 0.42, seam - 0.0055, z + height * 0.3), (0.003, 0.0165, height * 0.2), m["park"], 0.0006), peg((inner + height * 0.5, seam - 0.0085, z + height * 0.3), 0.0009, 0.0024, m["steel"], sides=12),
        box((inner + 0.0002, y, z), (0.0006, length, height), m["dark"], 0.0),
    ]
    if cover:
        # The open lid hangs on its rod: a frame with two pressed fields and the latch between them.
        low, wide = z0 - height * 0.42, length * 0.98
        lid = plate([(y - wide / 2, low - height * 0.36), (y + wide / 2, low - height * 0.36), (y + wide / 2, low + height * 0.36), (y - wide / 2, low + height * 0.36)], 0.0018, m["park"], 0.0006, 2, x=x + 0.0016)
        cut(lid, *[slot(y + side * wide * 0.265, low - height * 0.02, wide * 0.38, height * 0.46, x=x + 0.0028, depth=0.0014, r=0.0018) for side in (-1, 1)])
        parts += [lid, peg((x + 0.0024, y, low - height * 0.05), 0.0021, height * 0.5, m["steel"], axis="Z", sides=14), peg((x + 0.0024, y, low - height * 0.32), 0.0012, height * 0.16, m["park"], axis="Z", sides=12),
                  shift(sideways_rod(y0 - 0.005, y1 + 0.005, z0 - 0.0018, 0.0014, m["park"]), x=x + 0.0011), shift(sideways_rod(y1 + 0.0035, y1 + 0.0042, z0 - 0.0018, 0.0026, m["steel"]), x=x + 0.0011)]
        parts += [shift(sideways_rod(a, b, z0 - 0.0018, 0.0023, m["park"]), x=x + 0.0011) for a, b in ((y0 + length * 0.02, y0 + length * 0.3), (y0 + length * 0.7, y1 - length * 0.02))]
        turns = 11
        # Spring around the rod
        parts.append(wire([(x + 0.0011 + 0.0019 * math.cos(t), y0 + length * (0.31 + 0.38 * t / (turns * 2 * math.pi)), z0 - 0.0018 + 0.0019 * math.sin(t)) for t in (2 * math.pi * i / 8 for i in range(turns * 8 + 1))], 0.00038, m["steel"], sides=6))
    return parts


def sideways_rod(y0, y1, z, radius, material):
    return lathe([(y0, radius), (y1, radius)], z, material, sides=10)


def selector(y, z, x, m, angle=0.0, length=0.019, side=-1, dots=True):
    """Turning lever, with its positions marked by colored dots."""
    parts = [lathe([(-0.003, 0.0058), (0.0022, 0.0058), (0.003, 0.0048)], 0, m["park"], sides=24),
             loft([[(px * w, y1, pz * h) for px, pz in outline(-0.5, 0.5, 1, 1, 0.24, 0.24, 2)] for y1, w, h in ((0.0012, length, 0.0068), (0.0036, length, 0.0066), (0.0045, length - 0.002, 0.005))], m["park"])]
    shift(parts[1], x=length * 0.34)
    for i in range(3):
        parts.append(box((length * (0.42 + i * 0.13), 0.0046, 0), (0.0011, 0.0012, 0.0055), m["park"], 0.0002, 0, 1))
    move(parts, Matrix.Rotation(math.radians(angle), 4, "Y"))
    turn = Matrix.Translation((side * x, y, z)) @ Matrix.Rotation(math.radians(-90 * side), 4, "Z")
    move(parts, turn)
    if dots:
        # White is safe, red is fire.
        for a, material in ((angle + 95, "white"), (angle + 5, "red")):
            r = 0.0098
            dot = lathe([(-0.001, 0.0012), (0.00025, 0.0012)], 0, m[material], sides=12)
            move(dot, turn @ Matrix.Translation((r * math.cos(math.radians(a)) * -1, 0, r * math.sin(math.radians(a)))))
            parts.append(dot)
            if side < 0:
                where = (turn @ Matrix.Translation((-0.0138 * math.cos(math.radians(a)), 0, 0.0138 * math.sin(math.radians(a))))).to_translation()
                MARKS.append(("selector", "SAFE" if material == "white" else "FIRE", where.y, where.z))
                if not DRAWN:
                    parts.append(marking("S" if material == "white" else "F", where.y, where.z, 0.0042, x, m["mark_light"]))
    return parts


def button(y, z, x, m, side=1, length=0.011, height=0.0085, tall=0.0024, material="park"):
    """Catch of the magazine with grooves."""
    parts = [loft([[(px * length * k, y1, pz * height * k) for px, pz in outline(-0.5, 0.5, 1, 1, 0.22, 0.22, 2)] for y1, k in ((-0.003, 1), (tall - 0.0005, 1), (tall, 0.88))], m[material])]
    for i in range(3):
        parts.append(box((0, tall + 0.0002, (i - 1) * height * 0.26), (length * 0.72, 0.0008, 0.0009), m[material], 0.0002, 0, 1))
    return move(parts, Matrix.Translation((side * x, y, z)) @ Matrix.Rotation(math.radians(-90 * side), 4, "Z"))


def lever(points, x, m, side=-1, width=0.003, material="park", grooves=0):
    """Flat control on the side, given by its outline."""
    parts = [plate(points, width, m[material], min(0.0009, width * 0.3), 1, x=side * x)]
    ys = [p[0] for p in points]
    zs = [p[1] for p in points]
    for i in range(grooves):
        z = min(zs) + (max(zs) - min(zs)) * (i + 1) / (grooves + 1)
        parts.append(box((side * (x + width / 2 + 0.0002), (min(ys) + max(ys)) / 2, z), (0.0008, (max(ys) - min(ys)) * 0.6, 0.0009), m[material], 0.0002, 0, 1))
    return parts


def charging_knob(y, z, x, m, side=1, length=0.02, material="bright"):
    """Handle at the bolt that the hand pulls back, with a slim neck."""
    item = knurled([(-0.004, 0.0034), (length * 0.3, 0.0034), (length * 0.36, 0.0056), (length * 0.94, 0.0056), (length, 0.0046)], 0, m[material], teeth=16, depth=0.0005, smooth_ends=2)
    return move(item, Matrix.Translation((side * x, y, z)) @ Matrix.Rotation(math.radians(-90 * side), 4, "Z"))


def trigger_set(y, z, m, guard="park", width=0.0068, depth=0.033, reach=0.062, thick=0.0026, guard_width=0.0125, blade="park", flat_front=False, foot=0.0, back=0.0):
    """Curved trigger and the bow around it. y is the front of the grip, z the lower side of the receiver.

    Without a grip right behind it the bow needs a foot of its own: its length towards the rear.
    back: how much further the bow reaches to a grip that stands behind y.
    """
    x0 = y + reach * 0.4
    if flat_front:
        line = [(x0, z + 0.004), (x0 + 0.001, z - 0.006), (x0 + 0.0025, z - 0.016), (x0 + 0.005, z - 0.0245)]
    else:
        line = [(x0 + 0.002, z + 0.004), (x0 - 0.0005, z - 0.004), (x0 - 0.0015, z - 0.010), (x0 - 0.0002, z - 0.017), (x0 + 0.0035, z - 0.0235), (x0 + 0.006, z - 0.026)]
    line = [Vector(p) for p in line]
    size = [0.0062 - 0.003 * i / (len(line) - 1) for i in range(len(line))]
    start = [(y - 0.002 - back, z - depth + 0.004 + back * 0.4)] if foot <= 0 else [(y - foot, z + 0.0005), (y - 0.004, z - 0.001), (y - 0.001, z - depth + 0.002)]
    bow = rounded([*start, (y + 0.006, z - depth), (y + reach - 0.012, z - depth - 0.0005), (y + reach, z - depth + 0.012), (y + reach + 0.0012, z + 0.003)], 0.011, 5)
    return [strip(line, width, size, m[blade], 0.0014), strip(bow, guard_width, thick, m[guard], 0.0009)]


# ---------- Grips and stocks ----------

def grip(m, material="polymer", top=0.02, length=0.108, lean=17.0, width=0.0295, depth=0.042, texture="stipple", swell=0.0025, beaver=True, base=True, y=0.0):
    """Pistol grip of a rifle: rounded back, slight swell for the palm, rough panels. The hand sits at the origin."""
    slope = math.tan(math.radians(lean))
    rows = []
    shape = ((0.0, 1.12, 0.93, 0.0, 0.86), (0.12, 1.02, 0.95, 0.0, 0.84), (0.26, 0.95, 1.0, 0.0, 0.84), (0.46, 0.97, 1.0, 1.0, 0.88), (0.68, 0.98, 1.0, 0.8, 0.88), (0.88, 1.0, 1.0, 0.0, 0.88), (1.0, 1.03, 0.98, 0.0, 0.88))

    def at(t):
        """Middle, depth, width, share of the back and tilt at one height, from 0 at the top to 1."""
        i = max(k for k in range(len(shape) - 1) if shape[k][0] <= t)
        a, b = shape[i], shape[i + 1]
        f = (t - a[0]) / (b[0] - a[0])
        f = f * f * (3 - 2 * f)
        d, w, s, back = (a[k] + (b[k] - a[k]) * f for k in range(1, 5))
        z = top - length * t
        return y - (top - z) * slope * (0.55 + 0.45 * t) + 0.002, z, depth * d, width * w + swell * s, back, -lean * (0.35 + 0.65 * t)

    steps = 26
    for i in range(steps + 1):
        t = i / steps
        middle, z, d, w, back, tilt = at(t)
        # Hollows for three fingers, only at the front
        hollow = 0.0021 * (1 - math.cos(2 * math.pi * (t - 0.22) / 0.225)) / 2 if 0.22 < t < 0.895 else 0.0
        rows.append(P(middle - hollow / 2, z, d - hollow, w * 0.84, 0.0085, w * back, 0.0125, tilt))
    item = column(rows, m[material], smooth=1, steps=4, cap=0.0015)
    if texture:
        paint(item, m[texture], lambda p, n: top - length * 0.93 < p.z < top - length * 0.25 and abs(n.z) < 0.6, z=(top - length * 0.93, top - length * 0.25))
    parts = [item]
    if texture and "stipple" in texture:
        # Ribs across the panel, so that a wet hand does not slip
        for i in range(9):
            t = 0.33 + i * 0.062
            middle, z, d, w, back, tilt = at(t)
            for side in (-1, 1):
                rib = move(box((0, 0, 0), (0.0022, d * (0.5 - 0.012 * abs(i - 4)), 0.0026), m[material], 0.0008, 0, 1), Matrix.Rotation(math.radians(tilt), 4, "X"))
                parts.append(shift(rib, side * (w * (0.84 + back) / 4 - 0.0004), middle - d * 0.04, z))
    if beaver:
        parts.append(body([S(y - 0.043, top - 0.006, top + 0.004, width * 0.62, 0.003), S(y - 0.03, top - 0.013, top + 0.008, width * 0.84, 0.005), S(y + 0.005, top - 0.012, top + 0.009, width * 0.9, 0.004)], m[material], 3))
    if base:
        end = rows[-1]
        parts.append(shift(move(box((0, 0, 0), (width * 0.8, depth * 0.86, 0.004), m[material], 0.0014), Matrix.Rotation(math.radians(-lean), 4, "X")), 0, end[0] - 0.0005, end[1] - 0.0018))
    return parts


def pad(y, low, high, width, m, lean=0.0, thick=0.014, grooves=3, r=0.008):
    """Rubber plate at the end of the stock with grooves. y is its front side."""
    def edge(offset, small=0.0):
        return S(y - offset, low + small, high - small, width - 2 * small, r - small, lean=lean)
    rows = [edge(0, 0.0006), edge(0.0008)]
    step = (thick - 0.004) / max(grooves, 1)
    for i in range(grooves):
        start = 0.0014 + i * step
        rows += [edge(start), edge(start + 0.0004, 0.0009), edge(start + step * 0.36, 0.0009), edge(start + step * 0.36 + 0.0004)]
    rows += [edge(thick - 0.0024), edge(thick - 0.0008, 0.001), edge(thick, 0.003)]
    return body(rows[::-1], m["rubber"], cap=0, steps=3)


def buffer_tube(y0, y1, radius, z, m, notches=5):
    """Tube that carries an adjustable stock, with a nut at the front and holes below."""
    nut = lathe([(y1 - 0.0095, radius + 0.001), (y1 - 0.009, radius + 0.003), (y1 - 0.0036, radius + 0.003), (y1 - 0.003, radius + 0.001)], z, m["park"], sides=48)
    # Four wide notches for the wrench behind, small ones for the staking in front
    cutters = [(90 * i + 45, y1 - 0.0082, 0.0062, 0.005) for i in range(4)] + [(120 * i, y1 - 0.0034, 0.0024, 0.0034) for i in range(3)]
    cut(nut, *[move(block(at - long / 2, at + long / 2, -wide / 2, wide / 2, 0.0048, x=radius + 0.0036), Matrix.Translation((0, 0, z)) @ Matrix.Rotation(math.radians(angle), 4, "Y")) for angle, at, long, wide in cutters])
    parts = [lathe([(y0, radius - 0.001), (y0 + 0.001, radius), (y1, radius)], z, m["park"], sides=32), nut]
    parts.append(body([S(y0 + 0.004, z - radius - 0.0035, z - radius + 0.004, 0.0075, 0.0015), S(y1 - 0.012, z - radius - 0.0035, z - radius + 0.004, 0.0075, 0.0015)], m["park"]))
    return parts


# ---------- Magazines ----------

def _arc(y, z, length, bend, lean=0.0, count=9):
    """Points and tilts of a line that starts going down at (y, z) and bends forward by the given angle in degrees."""
    rows, angle = [(y, z, lean)], lean
    for i in range(count):
        step = length / count
        middle = angle + bend / count / 2
        y += math.sin(math.radians(middle)) * step
        z -= math.cos(math.radians(middle)) * step
        angle += bend / count
        rows.append((y, z, angle))
    return rows


def magazine(m, y, top, length, depth, width, bend=0.0, lean=0.0, style="steel", material=None, floor=None, start=0.0, floor_size=(0.006, 0.003, 0.0075)):
    """Box magazine. y is the middle of its upper end, bend the whole curve in degrees, lean its angle at the top.

    style: "steel" has pressed ribs along the curve, "polymer" ribs across, "plain" only a seam. start is the length that is hidden in the weapon.
    """
    material = material or ("polymer" if style == "polymer" else "park")
    floor = floor or ("polymer" if style != "steel" else "park")
    count = 1 if bend == 0 else max(6, round(abs(bend) / 4))
    line = _arc(y, top, length, bend, lean, count)
    rows = [P(py, pz, depth, width * 0.9, 0.0042, width, 0.0026, a) for py, pz, a in line]
    parts = [column(rows, m[material], steps=3, cap=0.0008)]

    def at(distance, along=0.0):
        """Point on the curve: distance from the top, along is the way to the front."""
        t = min(max(distance / length, 0.0), 1.0) * (len(line) - 1)
        i = min(int(t), len(line) - 2)
        (ay, az, aa), (by, bz, ba) = line[i], line[i + 1]
        f = t - i
        angle = aa + (ba - aa) * f
        return ay + (by - ay) * f + along * math.cos(math.radians(angle)), az + (bz - az) * f + along * math.sin(math.radians(angle)), angle

    def along_rib(offset, begin, end, wide, high):
        # Pressed out of the sheet: round across, and both ends run out in a curve
        reach = min(wide * 0.5, (end - begin) * 0.2)
        ends = [(reach * (1 - math.cos(a)), max(math.sin(a), 0.12)) for a in (math.pi / 2 * i / 5 for i in range(5))]
        steps = max(count, 2)
        line = [(begin + d, k) for d, k in ends] + [(begin + reach + (end - begin - 2 * reach) * i / steps, 1.0) for i in range(steps + 1)] + [(end - d, k) for d, k in reversed(ends)]
        return [strip([at(d, offset)[:2] for d, _ in line], high * 2, [wide * k for _, k in line], m[material], high * 1.6, x=side * (width / 2 - 0.0002), steps=4) for side in (-1, 1)]

    if style == "steel":
        parts += [along_rib(depth * 0.02, start + 0.012, length * 0.93, depth * 0.26, 0.0012), along_rib(-depth * 0.33, start + 0.006, length - 0.004, depth * 0.1, 0.0009), along_rib(depth * 0.32, start + 0.012, length * 0.93, depth * 0.07, 0.0009)]
    elif style == "polymer":
        usable = length - start - 0.03
        number_ = max(3, round(usable / 0.0165))
        for i in range(number_):
            py, pz, a = at(start + 0.018 + usable * i / (number_ - 1), -0.001)
            for side in (-1, 1):
                parts.append(shift(move(box((0, 0, 0), (0.0026, depth * 0.6, 0.0062), m[material], 0.0011, 0, 1), Matrix.Rotation(math.radians(a), 4, "X")), side * (width / 2 - 0.0002), py, pz))
            fy, fz, a = at(start + 0.018 + usable * i / (number_ - 1), depth / 2)
            parts.append(shift(move(box((0, 0, 0), (width * 0.62, 0.0022, 0.0062), m[material], 0.0009, 0, 1), Matrix.Rotation(math.radians(a), 4, "X")), 0, fy, fz))
        parts += [along_rib(-depth * 0.41, start + 0.012, length - 0.012, 0.002, 0.0009)]
        for i in range(5):
            # Windows that show the rounds
            py, pz, a = at(start + 0.026 + usable * (0.1 + 0.19 * i), -depth * 0.34)
            for side in (-1, 1):
                parts += [sideways_peg(side, py, pz, width / 2 - 0.0006, 0.0024, m["dark"], 12, 0.0009), sideways_peg(side, py, pz, width / 2 - 0.0004, 0.0016, m["brass"], 12, 0.0009)]
    else:
        parts += [along_rib(-depth * 0.36, start + 0.006, length - 0.004, depth * 0.09, 0.0007)]
        for i in range(5):
            # Holes that show how much is left
            py, pz, a = at(start + (length - start) * (0.25 + 0.14 * i), -depth * 0.2)
            parts += [sideways_peg(side, py, pz, width / 2 - 0.0009, 0.0021, m["dark"], 12, 0.0011) for side in (-1, 1)]
    py, pz, a = at(length)
    extra, side_extra, high = floor_size
    plate_ = body([S(-depth / 2 - extra * 0.35, -high, 0.0012, width + 2 * side_extra, 0.0016), S(depth / 2 + extra * 0.4, -high, 0.0012, width + 2 * side_extra, 0.0016), S(depth / 2 + extra, -high * 0.75, 0.0006, width + 0.5 * side_extra, 0.0016)], m[floor])
    parts.append(shift(move(plate_, Matrix.Rotation(math.radians(a), 4, "X")), 0, py, pz))
    return parts


# ---------- Sights ----------

def post_sight(y, z, high, m, ears=True, material="park", width=0.018):
    """Front sight: a post between two ears on a foot. z is the lower end, high the height of the tip."""
    parts = [body([S(y - 0.011, z - 0.003, z + 0.005, width * 0.8, 0.0015), S(y + 0.011, z - 0.003, z + 0.005, width * 0.8, 0.0015)], m[material]),
             upright(lathe([(z, 0.0028), (z + high * 0.62, 0.0026), (z + high * 0.64, 0.0012), (z + high, 0.0011)], 0, m["steel"], sides=12))]
    shift(parts[1], y=y)
    if ears:
        for side in (-1, 1):
            ear = plate([(y - 0.0095, z + 0.003), (y + 0.0095, z + 0.003), (y + 0.0062, z + high * 0.72), (y + 0.0035, z + high * 1.12), (y - 0.0035, z + high * 1.12), (y - 0.0062, z + high * 0.72)], 0.0024, m[material], 0.0007, 1)
            # The ears lean outwards at the top.
            move(ear, Matrix.Translation((side * width * 0.3, 0, z)) @ Matrix.Rotation(math.radians(side * 9), 4, "Y") @ Matrix.Translation((0, 0, -z)))
            parts.append(ear)
    return parts


def aperture_sight(y, z, high, m, material="park", hole=0.0026):
    """Rear sight with a small round opening, between protecting ears, and a wheel for the side."""
    parts = [body([S(y - 0.0125, z - 0.003, z + 0.006, 0.0195, 0.0016), S(y + 0.0125, z - 0.003, z + 0.006, 0.0195, 0.0016)], m[material])]
    leaf = plate([(-0.0062, z + 0.003), (0.0062, z + 0.003), (0.0062, z + high - 0.002), (0.0038, z + high + 0.0045), (-0.0038, z + high + 0.0045), (-0.0062, z + high - 0.002)], 0.0024, m[material], 0.0006, 1)
    move(leaf, Matrix.Translation((0, y, 0)) @ Matrix.Rotation(math.radians(90), 4, "Z"))
    parts.append(cut(leaf, bore(y - 0.01, y + 0.01, hole, z + high, sides=16)))
    for side in (-1, 1):
        parts.append(plate([(y - 0.009, z + 0.003), (y + 0.009, z + 0.003), (y + 0.0055, z + high * 0.95), (y + 0.001, z + high * 1.12), (y - 0.0055, z + high * 0.95)], 0.0024, m[material], 0.0007, 1, x=side * 0.0088))
    wheel = knurled([(0, 0.0046), (0.0005, 0.0052), (0.0035, 0.0052), (0.004, 0.0044)], 0, m[material], teeth=14, depth=0.0005)
    parts.append(move(wheel, Matrix.Translation((0.0096, y - 0.001, z + 0.0035)) @ Matrix.Rotation(math.radians(-90), 4, "Z")))
    return parts


def ghost_ring(y, z, axis, m, material="park", hole=0.0072, wall=0.0013, wings=0.0108):
    """Rear sight with a wide opening in a thin ring on a narrow stem: the front post and the target stay in view. z is the upper side of the foot, axis the middle
    of the opening. The wings that protect it end below the middle."""
    outer = hole + wall
    parts = [ring((0, y, axis), outer, hole, 0.0044, m[material], 40)]
    if axis - outer > z:
        parts.append(body([S(y - 0.0022, z - 0.001, axis - hole - wall * 0.4, 0.0052, 0.0006), S(y + 0.0022, z - 0.001, axis - hole - wall * 0.4, 0.0052, 0.0006)], m[material]))
    if wings:
        top = max(z + 0.004, axis - 0.004)
        parts += [plate([(y - 0.0095, z - 0.001), (y + 0.0095, z - 0.001), (y + 0.0055, top - 0.0015), (y + 0.0035, top), (y - 0.0035, top), (y - 0.0055, top - 0.0015)], 0.0022, m[material], 0.0007, 2, x=side * wings) for side in (-1, 1)]
    return parts


def folded_sight(y, z, m, material="park", rear=True):
    """Spare sight that lies flat on the rail, because another one is in use."""
    way = 1 if rear else -1
    parts = [body([S(y - 0.0125, z - 0.003, z + 0.0042, 0.0195, 0.0016), S(y + 0.0125, z - 0.003, z + 0.0042, 0.0195, 0.0016)], m[material]),
             plate([(y - way * 0.007, z + 0.003), (y + way * 0.021, z + 0.003), (y + way * 0.021, z + 0.0054), (y + way * 0.019, z + 0.0064), (y - way * 0.007, z + 0.0064)], 0.0105, m[material], 0.0007, 2),
             peg((0, y - way * 0.0065, z + 0.0044), 0.0023, 0.0208, m["steel"], sides=14)]
    parts += [plate([(y - 0.0095, z + 0.003), (y + 0.0095, z + 0.003), (y + 0.0065, z + 0.0078), (y - 0.0065, z + 0.0078)], 0.0022, m[material], 0.0007, 1, x=side * 0.0082) for side in (-1, 1)]
    return parts


def notch_sight(y, z, high, m, material="park", width=0.02, dots=True):
    """Rear sight with a square notch."""
    item = body([S(y - 0.006, z - 0.002, z + high, width, 0.0014, lean=0.12), S(y + 0.005, z - 0.002, z + high * 0.82, width, 0.0014, lean=0.12)], m[material])
    parts = [cut(item, box((0, y, z + high), (0.0036, 0.05, high * 0.95), None, 0.0))]
    if dots:
        parts += [lathe([(y - 0.0062 + z * 0, 0.0011), (y - 0.0052, 0.0011)], z + high * 0.52, m["white"], side * width * 0.27, sides=12) for side in (-1, 1)]
        for dot in parts[1:]:
            shift(dot, y=(z + high * 0.52) * 0.12)
    return parts


def ring_sight(m, y, z, length=0.046):
    """Compact sight without magnification: round tube on a clamp, open so that one can look through it."""
    axis = z + 0.0265
    outer, inner = 0.0172, 0.0143
    parts = [lathe([(y - length / 2, inner), (y - length / 2, outer - 0.0008), (y - length / 2 + 0.0008, outer), (y - length / 2 + 0.006, outer), (y - length / 2 + 0.0068, outer - 0.0012), (y + length / 2 - 0.0088, outer - 0.0012), (y + length / 2 - 0.008, outer), (y + length / 2 - 0.0008, outer), (y + length / 2, outer - 0.0008),
                    (y + length / 2, inner), (y + length / 2 - 0.004, inner - 0.0012), (y - length / 2 + 0.004, inner - 0.0012), (y - length / 2, inner)], axis, m["metal"], sides=52)]
    # Turned inside out at both ends: join the last ring with the first one.
    bm = bmesh.new()
    bm.from_mesh(parts[0].data)
    for face in [f for f in bm.faces if len(f.verts) > 20]:
        bm.faces.remove(face)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.00001)
    outwards(bm)
    bm.to_mesh(parts[0].data)
    bm.free()
    parts += [
        body([S(y - 0.019, z + 0.0085, axis - outer + 0.004, 0.014, 0.002, 0.021, 0.002), S(y + 0.017, z + 0.0085, axis - outer + 0.004, 0.014, 0.002, 0.021, 0.002)], m["metal"]),
        # Clamp around the rail with its screw
        body([S(y - 0.0185, z - 0.0002, z + 0.0092, 0.0225, 0.0016, 0.027, 0.0022), S(y + 0.0165, z - 0.0002, z + 0.0092, 0.0225, 0.0016, 0.027, 0.0022)], m["metal"]),
        *(cap_screw(at, z + 0.0042, 0.0133, m, 0.0028, side, 0.0028) for at in (y - 0.0095, y + 0.0085) for side in (-1, 1)),
        shift(upright(knurled([(0, 0.0056), (0.001, 0.0062), (0.0045, 0.0062), (0.0055, 0.0052)], 0, m["metal"], teeth=11)), 0, y - 0.002, axis + outer - 0.0025),
        move(knurled([(0, 0.0074), (0.001, 0.008), (0.006, 0.008), (0.007, 0.007)], 0, m["metal"], teeth=13), Matrix.Translation((outer - 0.0025, y - 0.002, axis)) @ Matrix.Rotation(math.radians(-90), 4, "Z")),
        move(knurled([(0, 0.0056), (0.001, 0.0062), (0.004, 0.0062), (0.005, 0.0052)], 0, m["metal"], teeth=11), Matrix.Translation((-outer + 0.0025, y - 0.002, axis)) @ Matrix.Rotation(math.radians(90), 4, "Z")),
        box((0, y + 0.012, axis - inner + 0.0014), (0.0035, 0.005, 0.0022), m["dark"], 0.0006),
    ]
    return parts


def scope(m, y0, y1, z, foot, tube_radius=0.0132, front=0.024, eye=0.0195, rings=(-0.05, 0.05), turret=0.021):
    """Sight with magnification. z is its axis, foot the upper side of the rail."""
    middle = (y0 + y1) / 2 + 0.004
    length = y1 - y0
    parts = [
        lathe([(y0 + 0.002, eye * 0.78), (y0, eye * 0.8), (y0, eye - 0.001), (y0 + 0.0015, eye), (y0 + 0.014, eye), (y0 + 0.0145, eye - 0.0012), (y0 + 0.0165, eye - 0.0012), (y0 + 0.017, eye), (y0 + length * 0.17, eye), (y0 + length * 0.25, tube_radius), (y1 - length * 0.36, tube_radius), (y1 - length * 0.2, front),
               (y1 - 0.016, front), (y1 - 0.0155, front - 0.0008), (y1 - 0.0135, front - 0.0008), (y1 - 0.013, front), (y1 - 0.0008, front), (y1, front - 0.0008), (y1, front - 0.0028), (y1 - 0.007, front - 0.0034)], z, m["metal"], sides=72),
        peg((0, y1 - 0.0068, z), front - 0.0032, 0.001, m["glass"], axis="Y", sides=72), peg((0, y0 + 0.0018, z), eye * 0.79, 0.001, m["glass"], axis="Y", sides=72),
        # Ring with ribs for the magnification
        knurled([(y0 + length * 0.17 + 0.002, eye - 0.0012), (y0 + length * 0.17 + 0.003, eye - 0.0002), (y0 + length * 0.17 + 0.012, eye - 0.0014), (y0 + length * 0.17 + 0.013, eye - 0.003)], z, m["metal"], teeth=48, depth=0.0009, most=2600),
        # Fine ring to focus the eyepiece
        knurled([(y0 + 0.0178, eye - 0.0006), (y0 + 0.0184, eye + 0.0008), (y0 + 0.0268, eye + 0.0008), (y0 + 0.0274, eye - 0.0006)], z, m["metal"], teeth=64, depth=0.0006, most=3600),
        # Eyecup of rubber around the rear lens, with two grooves
        lathe([(y0 + 0.0035, eye - 0.0002), (y0 + 0.0035, eye + 0.0013), (y0 + 0.0008, eye + 0.0013), (y0 + 0.0003, eye + 0.0006), (y0 - 0.0005, eye + 0.0006), (y0 - 0.001, eye + 0.0013), (y0 - 0.0032, eye + 0.0011), (y0 - 0.004, eye + 0.0002), (y0 - 0.004, eye - 0.0014), (y0 - 0.0032, eye * 0.84), (y0 + 0.001, eye * 0.8)], z, m["rubber"], sides=72),
        # Middle housing and the turrets
        lathe([(middle - 0.019, tube_radius), (middle - 0.0165, tube_radius + 0.0028), (middle + 0.0165, tube_radius + 0.0028), (middle + 0.019, tube_radius)], z, m["metal"], sides=48),
    ]
    for turn in (0, 90, -90):
        high = turret if turn >= 0 else turret * 0.72
        cap = knurled([(0.0, 0.0092), (high * 0.34, 0.0092), (high * 0.38, 0.0106), (high * 0.42, 0.0112), (high * 0.94, 0.0112), (high, 0.0102)], 0, m["metal"], teeth=36, depth=0.0008, smooth_ends=3)
        parts.append(move(upright(cap), Matrix.Translation((0, middle, z)) @ Matrix.Rotation(math.radians(turn), 4, "Y") @ Matrix.Translation((0, 0, tube_radius - 0.001))))
    for offset in rings:
        y = middle + offset
        parts += [ring((0, y, z), tube_radius + 0.0036, tube_radius - 0.0004, 0.016, m["metal"], 24),
                  body([S(y - 0.008, foot + 0.0075, z - tube_radius - 0.0012, 0.017, 0.0016, 0.0215, 0.0016), S(y + 0.008, foot + 0.0075, z - tube_radius - 0.0012, 0.017, 0.0016, 0.0215, 0.0016)], m["metal"]),
                  body([S(y - 0.0082, foot - 0.0002, foot + 0.0092, 0.0225, 0.0016, 0.027, 0.0022), S(y + 0.0082, foot - 0.0002, foot + 0.0092, 0.0225, 0.0016, 0.027, 0.0022)], m["metal"])]
        for side in (-1, 1):
            # Joint of the two halves of a ring
            parts += [box((side * (tube_radius + 0.0042), y, z), (0.0055, 0.0135, 0.009), m["metal"], 0.0012), box((side * (tube_radius + 0.0042), y, z), (0.0058, 0.0139, 0.0007), m["dark"], 0.0)]
            for step in (-0.0038, 0.0038):
                parts.append(shift(upright(lathe([(0, 0.0019), (0.0012, 0.0019), (0.0012, 0.001), (0.0004, 0.001)], 0, m["park"], sides=6)), side * (tube_radius + 0.0044), y + step, z + 0.0043))
        for side in (-1, 1):
            parts += cap_screw(y, foot + 0.0042, 0.0133, m, 0.0031, side, 0.0032)
    MARKS.append(("scope", middle, y0 + length * 0.17 + 0.0075, y0, y1, z, eye))
    return parts


# ---------- Bipod ----------

def bipod(m, y, z, length, spread=0.03, material="park"):
    """Two legs folded back along the barrel."""
    parts = [body([S(y - 0.014, z - 0.009, z + 0.011, spread + 0.014, 0.004), S(y + 0.012, z - 0.009, z + 0.011, spread + 0.014, 0.004)], m[material]), peg((0, y, z - 0.002), 0.0036, spread + 0.022, m["steel"], sides=16)]
    for side in (-1, 1):
        x = side * (spread / 2 + 0.001)
        parts += [
            lathe([(y - length * 0.62, 0.0062), (y - length * 0.62 + 0.001, 0.0068), (y - 0.006, 0.0068), (y - 0.004, 0.0055)], z - 0.004, m[material], x, sides=20),
            knurled([(y - length * 0.66, 0.0072), (y - length * 0.655, 0.0082), (y - length * 0.61, 0.0082), (y - length * 0.605, 0.0072)], z - 0.004, m[material], x, teeth=14),
            lathe([(y - length * 0.95, 0.0046), (y - length * 0.6, 0.0046)], z - 0.004, m["steel"], x, sides=16),
            lathe([(y - length, 0.005), (y - length + 0.003, 0.0078), (y - length * 0.93, 0.0078), (y - length * 0.92, 0.0052)], z - 0.004, m["rubber"], x, sides=16),
        ]
    return parts
