"""Shared kit for the vehicles: taut sheet metal with real gaps, glass, wheels, bumpers, surfaces and export.

In Blender the front looks towards +Y, up is +Z, the origin is on the ground in the middle.
A body is made of surfaces that are described by formulas. Panels are cut out of them by outlines. The direction of the light comes from the
formula and not from the triangles, so a panel is as flat as it was designed, however few triangles it has.
"""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modeling import *  # noqa: E402,F403
from modeling import bake  # noqa: E402

GAP = 0.006  # between two panels


# ---------- Curves ----------

def soft(knots, radius):
    """Straight lines between the knots, with corners that are rounded within the radius. This is what makes panels look taut."""
    xs, ys = np.array([k[0] for k in knots], float), np.array([k[1] for k in knots], float)
    first, last = (ys[1] - ys[0]) / (xs[1] - xs[0]), (ys[-1] - ys[-2]) / (xs[-1] - xs[-2])
    nodes, weights = np.polynomial.legendre.leggauss(12)

    def line(x):
        return np.where(x < xs[0], ys[0] + (x - xs[0]) * first, np.where(x > xs[-1], ys[-1] + (x - xs[-1]) * last, np.interp(x, xs, ys)))

    def value(x):
        x = np.asarray(x, float)
        return sum(w * line(x + n * radius) for n, w in zip(nodes, weights)) / 2
    return value


def rounded(points, radius, step=0.05, closed=True, angle=9):
    """Outline with round corners and enough points. A point may bring its own radius: (a, b, radius)."""
    count, result = len(points), []
    flat = [np.array(p[:2], float) for p in points]
    for i, point in enumerate(points):
        here = flat[i]
        if not closed and i in (0, count - 1):
            result.append(here)
            continue
        a, b = flat[i - 1] - here, flat[(i + 1) % count] - here
        la, lb = np.linalg.norm(a), np.linalg.norm(b)
        a, b = a / la, b / lb
        turn = math.pi - math.acos(max(-1, min(1, float(a @ b))))
        r = point[2] if len(point) > 2 else radius
        if turn < 0.02 or r <= 0:
            result.append(here)
            continue
        cut = min(r * math.tan(turn / 2), la * 0.48, lb * 0.48)
        r = cut / math.tan(turn / 2)
        middle = here + (a + b) / np.linalg.norm(a + b) * (r / math.cos(turn / 2))
        start, end = here + a * cut - middle, here + b * cut - middle
        steps = max(2, int(math.degrees(turn) / angle))
        for k in range(steps + 1):
            t = k / steps
            result.append(middle + (start * math.sin((1 - t) * turn) + end * math.sin(t * turn)) / math.sin(turn))
    return resample(result, step, closed)


def resample(points, step, closed=True):
    """Adds points to long sides."""
    result = []
    count = len(points)
    for i in range(count if closed else count - 1):
        a, b = np.array(points[i]), np.array(points[(i + 1) % count])
        parts = max(1, int(math.ceil(np.linalg.norm(b - a) / step - 1e-6)))
        result += [a + (b - a) * k / parts for k in range(parts)]
    if not closed:
        result.append(np.array(points[-1]))
    kept = [result[0]]
    for p in result[1:]:
        if np.linalg.norm(p - kept[-1]) > 1e-4:
            kept.append(p)
    if closed and np.linalg.norm(kept[0] - kept[-1]) < 1e-4:
        kept.pop()
    return np.array(kept)


def arc(center, radius, start, end, steps=24, squash=1.0):
    """Points on a circle, in degrees."""
    return [(center[0] + radius * math.cos(math.radians(start + (end - start) * k / steps)), center[1] + radius * squash * math.sin(math.radians(start + (end - start) * k / steps))) for k in range(steps + 1)]


def shrink(points, distance):
    """Moves an outline inwards."""
    points = np.array(points, float)
    before, after = np.roll(points, 1, 0), np.roll(points, -1, 0)
    side = 1 if area(points) > 0 else -1
    a, b = points - before, after - points
    a, b = a / np.linalg.norm(a, axis=1, keepdims=True), b / np.linalg.norm(b, axis=1, keepdims=True)
    na, nb = np.stack((-a[:, 1], a[:, 0]), 1) * side, np.stack((-b[:, 1], b[:, 0]), 1) * side
    return points + (na + nb) / np.maximum(1 + (na * nb).sum(1, keepdims=True), 0.35) * distance


def area(points):
    points = np.asarray(points, float)
    x, y = points[:, 0], points[:, 1]
    return float((x * np.roll(y, -1) - np.roll(x, -1) * y).sum() / 2)


def inside(points, outline):
    points, outline = np.asarray(points, float), np.asarray(outline, float)
    result = np.zeros(len(points), bool)
    for a, b in zip(outline, np.roll(outline, -1, 0)):
        cross = (a[1] > points[:, 1]) != (b[1] > points[:, 1])
        with np.errstate(divide="ignore", invalid="ignore"):
            result ^= cross & (points[:, 0] < (b[0] - a[0]) * (points[:, 1] - a[1]) / (b[1] - a[1]) + a[0])
    return result


# ---------- Surfaces ----------

class Face:
    """A surface over a plane. axis is the direction it looks along, height(a, b) the distance in that direction."""

    ORDER = {"x": (1, 2, 0), "y": (0, 2, 1), "z": (0, 1, 2)}

    def __init__(self, axis, height, sign=1):
        self.order, self.height, self.sign = self.ORDER[axis], height, sign

    def points(self, flat, depth=0.0):
        flat = np.asarray(flat, float).reshape(-1, 2)
        result = np.zeros((len(flat), 3))
        a, b, c = self.order
        result[:, a], result[:, b], result[:, c] = flat[:, 0], flat[:, 1], self.height(flat[:, 0], flat[:, 1])
        return result - self.normals(flat) * depth if depth else result

    def normals(self, flat):
        flat = np.asarray(flat, float).reshape(-1, 2)
        e = 0.0015
        a, b, c = self.order
        result = np.zeros((len(flat), 3))
        result[:, a] = -(self.height(flat[:, 0] + e, flat[:, 1]) - self.height(flat[:, 0] - e, flat[:, 1])) / (2 * e)
        result[:, b] = -(self.height(flat[:, 0], flat[:, 1] + e) - self.height(flat[:, 0], flat[:, 1] - e)) / (2 * e)
        result[:, c] = 1
        return unit(result) * self.sign


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


# ---------- Building ----------

class Body:
    """Collects triangles of all parts. Every part of the vehicle that can break on its own gets its own object."""

    def __init__(self, segments=2):
        """segments: how round the edges of boxes are when nothing else is said."""
        self.parts, self.segments = {}, segments

    def add(self, points, faces, material, normals=None, flat=None, part="body", both=False, crease=35):
        """normals per corner of the triangles or per point. flat are the texture coordinates in meters."""
        points, faces = np.asarray(points, float), np.asarray(faces, int).reshape(-1, 3)
        if len(faces) == 0:
            return
        if normals is None:
            corner = smooth_normals(points, faces, crease)
        else:
            normals = np.asarray(normals, float)
            corner = normals[faces] if normals.ndim == 2 else normals
            # The order of the corners follows the light.
            real = np.cross(points[faces[:, 1]] - points[faces[:, 0]], points[faces[:, 2]] - points[faces[:, 0]])
            wrong = (real * corner.sum(1)).sum(1) < 0
            faces, corner = faces.copy(), corner.copy()
            faces[wrong] = faces[wrong][:, ::-1]
            corner[wrong] = corner[wrong][:, ::-1]
        self.parts.setdefault(part, []).append((points, faces, corner, material, None if flat is None else np.asarray(flat, float)))
        if both:
            self.parts[part].append((points, faces[:, ::-1], -corner[:, ::-1], material, None if flat is None else np.asarray(flat, float) * (-1, 1)))

    def mirror(self, build, *args, **options):
        """The same part on both sides. build works on the side with x > 0. A part name with {} becomes _r and _l."""
        for side in (1, -1):
            other = Body(self.segments)
            other.side = side
            build(other, *args, **options)
            for name, items in other.parts.items():
                for points, faces, corner, material, flat in items:
                    if side < 0:
                        points, corner, faces = points * (-1, 1, 1), corner[:, ::-1] * (-1, 1, 1), faces[:, ::-1]
                        flat = None if flat is None else flat * (-1, 1)
                    self.parts.setdefault(name.format("r" if side > 0 else "l"), []).append((points, faces, corner, material, flat))

    def objects(self, items, matrix=None, part="body"):
        """Takes over shapes made with the helpers for weapons and props."""
        for item in items if isinstance(items, (list, tuple)) else [items]:
            if isinstance(item, (list, tuple)):
                self.objects(item, matrix, part)
                continue
            mesh = item.data
            if matrix is not None:
                mesh.transform(matrix)
            mesh.calc_loop_triangles()
            points = np.array([v.co for v in mesh.vertices])
            faces = np.array([t.vertices for t in mesh.loop_triangles])
            self.add(points, faces, mesh.materials[0], part=part)
            bpy.data.objects.remove(item)

    # ----- Sheet metal -----

    def panel(self, face, outline, material, holes=(), depth=0.0, lip=0.014, gap=GAP, round_=0.0025, part="body", grid=0.16, both=False, fine=9.0, joined=None, creases=None):
        """Sheet with rounded edges that turn inwards. The outline is the middle of the gap around it.

        joined are points of the outline where another sheet goes on without a gap. creases are points along folds of the surface.
        """
        outline = np.asarray(outline, float)
        loops = [shrink(outline, gap / 2)] + [shrink(hole, -gap / 2 if gap else 0) for hole in holes]
        inner = [shrink(loops[0], round_)] + [shrink(loop, -round_) for loop in loops[1:]] if lip > 0 else loops
        plain = np.zeros(len(outline), bool)
        if joined is not None:
            joined = np.asarray(joined, float)
            plain = np.array([np.min(((joined - p) ** 2).sum(1)) < 1e-10 for p in outline])
            loops[0][plain], inner[0][plain] = outline[plain], outline[plain]
        flat, faces = fill(face, inner, grid, fine, creases)
        self.add(face.points(flat, depth), faces, material, face.normals(flat), flat, part, both)
        if lip <= 0:
            return
        for k, (edge, start) in enumerate(zip(loops, inner)):
            count = len(edge)
            up = face.normals(start)
            side = unit(face.points(shrink(edge, -0.001 if k == 0 else 0.001)) - face.points(edge))
            rings = [(face.points(start, depth), up), (face.points(edge, depth + round_), side), (face.points(edge, depth + lip), side)]
            points = np.concatenate([r[0] for r in rings])
            normals = np.concatenate([r[1] for r in rings])
            way = 1 if k == 0 else -1
            uv = np.concatenate([start, shrink(edge, -round_ * 0.5 * way), shrink(edge, -lip * way)])
            faces = []
            for r in range(2):
                for i in range(count):
                    j = (i + 1) % count
                    if k == 0 and plain[i] and plain[j]:
                        continue
                    a, b, c, d = r * count + i, r * count + j, (r + 1) * count + j, (r + 1) * count + i
                    faces += [(a, b, c), (a, c, d)]
            self.add(points, faces, material, normals, uv, part)

    def strip(self, a, b, material, steps=6, pull=1.0, part="body", ends=0.0, offset=0.0, both=False, s0=0.0, s1=1.0, shift=(0, 0, 0)):
        """Rounded sheet between the edges of two surfaces. a and b are (points, directions away from their sheet, normals)."""
        (pa, ta, na), (pb, tb, nb) = a, b
        wide = np.linalg.norm(pb - pa, axis=1, keepdims=True) * pull
        rows, count = [], len(pa)
        ts = np.linspace(s0, s1, steps + 1)
        along = np.gradient(pa, axis=0)
        for t in ts:
            h00, h10, h01, h11 = 2 * t**3 - 3 * t**2 + 1, t**3 - 2 * t**2 + t, -2 * t**3 + 3 * t**2, t**3 - t**2
            d00, d10, d01, d11 = 6 * t**2 - 6 * t, 3 * t**2 - 4 * t + 1, -6 * t**2 + 6 * t, 3 * t**2 - 2 * t
            p = pa * h00 + ta * wide * h10 + pb * h01 - tb * wide * h11
            d = pa * d00 + ta * wide * d10 + pb * d01 - tb * wide * d11
            n = unit(np.cross(np.gradient(p, axis=0), d))
            guide = na * (1 - t) + nb * t
            n = np.where((n * guide).sum(1, keepdims=True) < 0, -n, n)
            if t < 1e-6:
                n = na
            elif t > 1 - 1e-6:
                n = nb
            rows.append((p - n * offset + shift, n))
        points, normals = np.concatenate([r[0] for r in rows]), np.concatenate([r[1] for r in rows])
        length = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(pa, axis=0), axis=1))))
        uv = np.concatenate([np.stack((length, np.full(count, t * float(wide.mean()))), 1) for t in ts])
        faces = []
        for r in range(steps):
            for i in range(count - 1):
                q, w, e, z = r * count + i, r * count + i + 1, (r + 1) * count + i + 1, (r + 1) * count + i
                faces += [(q, w, e), (q, e, z)]
        self.add(points, faces, material, normals, uv, part, both)
        return rows

    def hem(self, edge, material, depth=0.014, part="body"):
        """Turns the edge of a strip inwards."""
        points, away, normals = edge
        count = len(points)
        faces = []
        for i in range(count - 1):
            faces += [(i, i + 1, count + i + 1), (i, count + i + 1, count + i)]
        length = np.arange(count) * 0.02
        self.add(np.concatenate((points, points - normals * depth)), faces, material, np.concatenate((away, away)), np.concatenate((np.stack((length, length * 0), 1), np.stack((length, length * 0 + depth), 1))), part)

    def sweep(self, path, section, material, up=(0, 0, 1), closed=False, caps=True, crease=35, part="body", outward=None):
        """Moves a closed section (outwards, up) along a path."""
        path, up = np.asarray(path, float), np.asarray(up, float)
        way = unit(np.roll(path, -1, 0) - np.roll(path, 1, 0)) if closed else unit(np.gradient(path, axis=0))
        out = unit(np.cross(way, up)) if outward is None else unit(np.asarray(outward, float))
        tall = unit(np.cross(out, way)) if outward is not None else np.repeat(up[None], len(path), 0)
        if outward is not None:
            tall = np.where((tall @ up)[:, None] < 0, -tall, tall)
        # Corners keep the thickness.
        rings = []
        for i in range(len(path)):
            before = unit(path[i] - path[i - 1]) if i > 0 or closed else way[i]
            wider = 1 / max(0.5, abs(float(before @ way[i])))
            rings.append([path[i] + out[i] * s[0] * wider + tall[i] * s[1] for s in section])
        count, size = len(path), len(section)
        points = np.array(rings).reshape(-1, 3)
        faces = []
        for i in range(count if closed else count - 1):
            for k in range(size):
                a, b = i * size + k, i * size + (k + 1) % size
                c, d = ((i + 1) % count) * size + (k + 1) % size, ((i + 1) % count) * size + k
                faces += [(a, b, c), (a, c, d)]
        if caps and not closed:
            order = fan(np.asarray(section, float))
            faces += [tuple(t[::-1]) for t in order] + [tuple(v + (count - 1) * size for v in t) for t in order]
        faces = np.array(faces)
        if volume(points, faces) < 0:
            faces = faces[:, ::-1]
        self.add(points, faces, material, part=part, crease=crease)

    def block(self, center, size, material, edge=0.01, turn=(0, 0, 0), part="body", segments=None, taper=None):
        """Box with round edges. taper is (x, y): size of the upper side compared to the lower one."""
        item = box((0, 0, 0), size, material, edge, 0, segments or self.segments)
        if taper:
            for v in item.data.vertices:
                t = v.co.z / size[2] + 0.5
                v.co.x *= 1 + (taper[0] - 1) * t
                v.co.y *= 1 + (taper[1] - 1) * t
        rotation = Matrix.Rotation(math.radians(turn[2]), 4, "Z") @ Matrix.Rotation(math.radians(turn[1]), 4, "Y") @ Matrix.Rotation(math.radians(turn[0]), 4, "X")
        self.objects(item, Matrix.Translation(center) @ rotation, part)

    def pipe(self, points, radius, material, sides=10, part="body", closed=False):
        points = [Vector(p) for p in points]
        count = len(points)
        side = None
        rings = []
        for i, point in enumerate(points):
            before = points[i - 1] if i > 0 or closed else point
            after = points[(i + 1) % count] if i < count - 1 or closed else point
            way = (after - before).normalized()
            side = way.orthogonal().normalized() if side is None else (side - way * side.dot(way)).normalized()
            across = way.cross(side)
            rings.append([point + (side * math.cos(2 * math.pi * k / sides) + across * math.sin(2 * math.pi * k / sides)) * radius for k in range(sides)])
        faces = []
        for i in range(count if closed else count - 1):
            for k in range(sides):
                a, b, c, d = i * sides + k, i * sides + (k + 1) % sides, ((i + 1) % count) * sides + (k + 1) % sides, ((i + 1) % count) * sides + k
                faces += [(a, b, c), (a, c, d)]
        if not closed:
            faces += [(0, k + 1, k) for k in range(1, sides - 1)] + [((count - 1) * sides, (count - 1) * sides + k, (count - 1) * sides + k + 1) for k in range(1, sides - 1)]
        self.add(np.array(rings).reshape(-1, 3), faces, material, part=part, crease=50)

    def turned(self, center, profile, material, axis="x", sides=40, part="body", crease=32, closed=False, start=0.0, sweep=360.0, bowl=False):
        """Turned part. profile is a list of (along the axis, radius). A bowl is seen from inside."""
        full = sweep >= 360
        columns = sides if full else sides + 1
        angles = np.radians(start + sweep * np.arange(columns) / sides)
        points = []
        for along, r in profile:
            c, s = np.cos(angles) * r, np.sin(angles) * r
            l = np.full(columns, along)
            points.append(np.stack({"x": (l, c, s), "y": (s, l, c), "z": (c, s, l)}[axis], 1))
        points = np.concatenate(points) + np.asarray(center, float)
        faces = []
        rows = len(profile)
        for r in range(rows if closed else rows - 1):
            for i in range(sides):
                j = (i + 1) % columns
                n = (r + 1) % rows
                a, b, c, d = r * columns + i, r * columns + j, n * columns + j, n * columns + i
                if profile[r][1] > 1e-6:
                    faces.append((a, b, c) if profile[n][1] > 1e-6 else (a, b, c))
                if profile[n][1] > 1e-6:
                    faces.append((a, c, d))
        faces = np.array(faces)
        if (volume(points - np.asarray(center, float), faces) < 0) != bowl:
            faces = faces[:, ::-1]
        self.add(points, faces, material, part=part, crease=crease)

    # ----- Result -----

    def build(self, name, size=None, preview=False):
        """One object for each part. All share the same baked pictures."""
        result = []
        for part, items in self.parts.items():
            points, faces, corners, uvs, numbers, mapped, materials = [], [], [], [], [], [], []
            start = 0
            for p, f, n, material, flat in items:
                if material not in materials:
                    materials.append(material)
                points.append(p)
                faces.append(f + start)
                corners.append(n.reshape(-1, 3))
                uvs.append(flat[f].reshape(-1, 2) if flat is not None else np.zeros((len(f) * 3, 2)))
                mapped.append(np.full(len(f), flat is not None))
                numbers.append(np.full(len(f), materials.index(material)))
                start += len(p)
            points, faces, corners, uvs, mapped, numbers = (np.concatenate(v) for v in (points, faces, corners, uvs, mapped, numbers))
            big = np.linalg.norm(np.cross(points[faces[:, 1]] - points[faces[:, 0]], points[faces[:, 2]] - points[faces[:, 0]]), axis=1) > 1e-10
            faces, mapped, numbers = faces[big], mapped[big], numbers[big]
            corners, uvs = corners.reshape(-1, 3, 3)[big].reshape(-1, 3), uvs.reshape(-1, 3, 2)[big].reshape(-1, 2)
            mesh = bpy.data.meshes.new(part)
            mesh.from_pydata(points.tolist(), [], faces.tolist())
            for material in materials:
                mesh.materials.append(material)
            mesh.polygons.foreach_set("material_index", numbers)
            layer = mesh.uv_layers.new(name="UVMap")
            layer.data.foreach_set("uv", uvs.ravel())
            item = bpy.data.objects.new(part, mesh)
            bpy.context.scene.collection.objects.link(item)
            mesh.polygons.foreach_set("use_smooth", np.ones(len(faces), bool))
            mesh.normals_split_custom_set(unit(corners).tolist())
            if not preview:
                _unfold(item, mapped)
            result.append(item)
        return result


def _unfold(item, mapped):
    """Shapes without own coordinates are unfolded by Blender, in the same scale as the others."""
    if mapped.all():
        return
    bpy.ops.object.select_all(action="DESELECT")
    item.select_set(True)
    bpy.context.view_layer.objects.active = item
    keep = np.zeros(len(item.data.loops) * 2)
    item.data.uv_layers[0].data.foreach_get("uv", keep)
    bpy.ops.object.mode_set(mode="OBJECT")
    item.data.polygons.foreach_set("select", ~mapped)
    item.data.edges.foreach_set("select", np.zeros(len(item.data.edges), bool))
    item.data.vertices.foreach_set("select", np.zeros(len(item.data.vertices), bool))
    item.data.polygons.foreach_set("select", ~mapped)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.context.tool_settings.mesh_select_mode = (False, False, True)
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.002, margin_method="FRACTION")
    bpy.ops.object.mode_set(mode="OBJECT")
    done = np.zeros(len(item.data.loops) * 2)
    item.data.uv_layers[0].data.foreach_get("uv", done)
    chosen = np.repeat(~mapped, 6)
    keep[chosen] = done[chosen]
    item.data.uv_layers[0].data.foreach_set("uv", keep)


def fan(section):
    """Triangles of a simple outline."""
    count = len(section)
    points, _, found, sources, _, _ = delaunay_2d_cdt([Vector(p) for p in section], [(i, (i + 1) % count) for i in range(count)], [], 0, 1e-7, True)
    middle = np.array([[sum(points[i][k] for i in t) / 3 for k in (0, 1)] for t in found])
    keep = inside(middle, section)
    return [tuple(sources[i][0] for i in t) for t, k in zip(found, keep) if k and all(sources[i] for i in t)]


def volume(points, faces):
    a, b, c = (points[faces[:, i]] for i in range(3))
    return float((a * np.cross(b, c)).sum() / 6)


def smooth_normals(points, faces, angle):
    """Light per corner: rounded over small angles, hard over large ones."""
    keys = np.round(points / 1e-5).astype(np.int64)
    _, same = np.unique(keys, axis=0, return_inverse=True)
    same = same.ravel()
    raw = np.cross(points[faces[:, 1]] - points[faces[:, 0]], points[faces[:, 2]] - points[faces[:, 0]])
    face = unit(raw)
    around = [[] for _ in range(int(same.max()) + 1)]
    weights = np.zeros((len(faces), 3))
    for k in range(3):
        a, b = points[faces[:, (k + 1) % 3]] - points[faces[:, k]], points[faces[:, (k + 2) % 3]] - points[faces[:, k]]
        weights[:, k] = np.arccos(np.clip((unit(a) * unit(b)).sum(1), -1, 1))
        for f, v in enumerate(same[faces[:, k]]):
            around[v].append((f, k))
    limit = math.cos(math.radians(angle))
    result = np.repeat(face[:, None], 3, 1)
    big = np.linalg.norm(raw, axis=1)
    for entries in around:
        fs, ks = np.array([e[0] for e in entries]), np.array([e[1] for e in entries])
        near = face[fs] @ face[fs].T > limit
        # Larger faces count more, so that flat sides stay flat next to round edges.
        total = near @ (face[fs] * (weights[fs, ks] * np.minimum(big[fs], 0.05))[:, None])
        result[fs, ks] = unit(total)
    return result


def fill(face, loops, grid, fine, creases=None):
    """Triangles inside of outlines, more of them where the surface bends."""
    outline = np.concatenate(loops)
    edges, start = [], 0
    for loop in loops:
        edges += [(start + i, start + (i + 1) % len(loop)) for i in range(len(loop))]
        start += len(loop)
    low, high = loops[0].min(0), loops[0].max(0)

    def valid(points):
        ok = inside(points, loops[0])
        for hole in loops[1:]:
            ok &= ~inside(points, hole)
        return ok

    def clear(points, others, distance):
        return np.array([np.min(((others - p) ** 2).sum(1)) > distance**2 for p in points], bool)

    count = np.maximum(((high - low) / grid).astype(int), 1)
    a, b = np.meshgrid(*(np.linspace(low[k], high[k], count[k] + 1)[1:-1] if count[k] > 1 else np.array([(low[k] + high[k]) / 2]) for k in (0, 1)))
    extra = np.stack((a.ravel(), b.ravel()), 1)
    extra = extra[valid(extra)] if len(extra) else extra
    if len(extra):
        extra = extra[clear(extra, outline, grid * 0.35)]
    lines_ = []
    if creases is not None and fine > 0:
        lines_ = np.asarray(creases, float)
        lines_ = lines_[valid(lines_)]
        lines_ = lines_[clear(lines_, outline, 0.008)] if len(lines_) else lines_
        if len(lines_) and len(extra):
            extra = extra[clear(extra, lines_, grid * 0.3)]
        extra = np.concatenate((extra, lines_)) if len(extra) else lines_
    for turn in range(5):
        points = np.concatenate((outline, extra)) if len(extra) else outline
        found, _, faces, sources, _, _ = delaunay_2d_cdt([Vector(p) for p in points], edges, [], 0, 1e-7, True)
        found = np.array([tuple(p) for p in found])
        faces = np.array(faces, int)
        faces = faces[valid(found[faces].mean(1))]
        if turn == 4 or fine <= 0:
            break
        normals = face.normals(found)
        new = []
        for i, j in ((0, 1), (1, 2), (2, 0)):
            p, q = faces[:, i], faces[:, j]
            bent = (normals[p] * normals[q]).sum(1) < math.cos(math.radians(fine))
            far = np.linalg.norm(found[p] - found[q], axis=1) > 0.012
            new.append(((found[p] + found[q]) / 2)[bent & far])
        new = np.unique(np.round(np.concatenate(new), 6), axis=0)
        if len(new):
            new = new[valid(new)]
        if len(new):
            new = new[clear(new, points, 0.006)]
        if len(new) and creases is not None and len(lines_):
            # The rows along a fold are enough, more points would only disturb them.
            new = new[clear(new, lines_, 0.058)]
        if not len(new):
            break
        extra = np.concatenate((extra, new)) if len(extra) else new
    used, order = np.unique(faces, return_inverse=True)
    return found[used], order.reshape(-1, 3)


def edge_of(face, flat, away):
    """Edge of a sheet for strip(). away points out of the sheet, as (a, b), one for all or one for each point."""
    flat = np.asarray(flat, float)
    points, normals = face.points(flat), face.normals(flat)
    along = np.gradient(flat, axis=0)
    away = np.broadcast_to(np.asarray(away, float), flat.shape)
    side = unit(np.stack((-along[:, 1], along[:, 0]), 1))
    side = np.where((side * away).sum(1, keepdims=True) < 0, -side, side)
    direction = unit(face.points(flat + side * 0.002) - points)
    # At a right angle to the edge
    line = unit(np.gradient(points, axis=0))
    direction = unit(direction - line * (direction * line).sum(1, keepdims=True))
    return points, direction, normals


def together(*edges):
    return tuple(np.concatenate([e[k] for e in edges]) for k in range(3))


def lines(points, counts):
    """Points on straight lines, with a given number of steps for each. Two edges with the same counts fit together."""
    result = [np.asarray(points[0], float)]
    for a, b, count in zip(points, points[1:], counts):
        a, b = np.asarray(a, float), np.asarray(b, float)
        result += [a + (b - a) * k / count for k in range(1, count + 1)]
    return np.array(result)


# ---------- Materials ----------

def skin(name, color, roughness, metallic=0.0, dirt=0.0, rust=0.0, fade=0.0, bump=0.0, bump_scale=300.0, low=0.2, high=0.55, grain=0.0, burnt=0.0, planks=None):
    """Large surfaces: dust that rises from the ground, streaks of rain, rust in the gaps, paint bleached by the sun.

    dirt, rust and fade go from 0 to 1. low and high are the heights between which the dirt gets less.
    """
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()

    def calc(operation, a, b=None, c=None):
        item = nodes.new("ShaderNodeMath")
        item.operation = operation
        for index, value in enumerate((a, b, c)):
            if isinstance(value, (int, float)):
                item.inputs[index].default_value = value
            elif value is not None:
                links.new(value, item.inputs[index])
        return item.outputs[0]

    def clamp(value):
        return calc("MINIMUM", calc("MAXIMUM", value, 0.0), 1.0)

    def blend(a, b, factor):
        item = nodes.new("ShaderNodeMix")
        item.data_type = "RGBA"
        links.new(factor, item.inputs[0])
        for socket, value in ((item.inputs[6], a), (item.inputs[7], b)):
            if isinstance(value, tuple):
                socket.default_value = (*value, 1)
            else:
                links.new(value, socket)
        return item.outputs[2]

    where = nodes.new("ShaderNodeTexCoord").outputs["Object"]

    def noise(scale, detail=4.0, stretch=(1, 1, 1), distortion=0.0):
        place = nodes.new("ShaderNodeMapping")
        place.inputs["Scale"].default_value = stretch
        links.new(where, place.inputs["Vector"])
        item = nodes.new("ShaderNodeTexNoise")
        item.inputs["Scale"].default_value, item.inputs["Detail"].default_value, item.inputs["Roughness"].default_value = scale, detail, 0.6
        item.inputs["Distortion"].default_value = distortion
        links.new(place.outputs[0], item.inputs["Vector"])
        return item.outputs[0]

    split = nodes.new("ShaderNodeSeparateXYZ")
    links.new(where, split.inputs[0])
    height = split.outputs[2]
    up = nodes.new("ShaderNodeSeparateXYZ")
    links.new(nodes.new("ShaderNodeNewGeometry").outputs["Normal"], up.inputs[0])
    cloud, fine = noise(1.6, 5.0), noise(bump_scale, 3.0)
    base = tuple(color)
    grey = sum(color) / 3
    rough = calc("MULTIPLY_ADD", cloud, 0.12, roughness - 0.06)
    if grain > 0:
        wood = noise(9.0, 7.0, (1, 0.06, 1) if planks != "x" else (0.06, 1, 1), 0.8)
        base = blend(base, tuple(v * 0.45 for v in color), clamp(calc("MULTIPLY_ADD", wood, 3.4 * grain, -1.3 * grain)))
        fine = wood
    if fade > 0:
        # The sun reaches what looks up.
        pale = tuple(0.55 * v + 0.45 * (0.35 * grey + 0.3) for v in color)
        amount = clamp(calc("MULTIPLY", calc("MULTIPLY_ADD", up.outputs[2], 0.6, 0.35), calc("MULTIPLY_ADD", cloud, 2.0, -0.55)))
        base = blend(base, pale, calc("MULTIPLY", amount, fade))
        rough = calc("ADD", rough, calc("MULTIPLY", amount, fade * 0.3))
    near = nodes.new("ShaderNodeAmbientOcclusion")
    near.samples = 12
    near.inputs["Distance"].default_value = 0.035
    corner = calc("SUBTRACT", 1.0, near.outputs["AO"])
    if rust > 0:
        spots = noise(5.5, 8.0)
        crumbs = noise(48.0, 6.0)
        # From the edges and from below
        start = calc("ADD", calc("MULTIPLY", corner, 0.22), clamp(calc("MULTIPLY_ADD", height, -0.55, 0.34)))
        eaten = calc("ADD", calc("ADD", calc("MULTIPLY", spots, 1.0), calc("MULTIPLY", crumbs, 0.35)), start)
        amount = clamp(calc("MULTIPLY", calc("SUBTRACT", eaten, 1.17 - 0.32 * rust), 16.0))
        halo = clamp(calc("MULTIPLY", calc("SUBTRACT", eaten, 1.10 - 0.32 * rust), 6.0))
        brown = blend((0.16, 0.06, 0.022), (0.05, 0.022, 0.012), clamp(calc("MULTIPLY_ADD", crumbs, 3.0, -1.0)))
        base = blend(base, (0.23, 0.12, 0.055), calc("MULTIPLY", halo, 0.35))
        base = blend(base, brown, amount)
        rough = calc("MAXIMUM", rough, calc("MULTIPLY", amount, 0.92))
    else:
        amount = None
    if burnt > 0:
        # Bare grey-brown metal, soot where the fire was, white ash on top
        soot, ash = noise(2.2, 7.0), noise(7.0, 8.0)
        base = blend(base, (0.012, 0.011, 0.01), clamp(calc("MULTIPLY_ADD", soot, 3.6, -1.55 + 0.6 * max(0, burnt - 1))))
        base = blend(base, (0.34, 0.3, 0.27), calc("MULTIPLY", clamp(calc("MULTIPLY_ADD", ash, 7.0, -4.1)), 0.6))
        base = blend(base, (0.17, 0.07, 0.03), calc("MULTIPLY", clamp(calc("MULTIPLY_ADD", noise(3.7, 8.0), 6.0, -3.2)), 0.85))
    if dirt > 0:
        slope = clamp(calc("DIVIDE", calc("SUBTRACT", high, height), high - low))
        spray = noise(14.0, 6.0)
        amount_ = clamp(calc("MULTIPLY", calc("ADD", slope, calc("MULTIPLY_ADD", spray, 0.7, -0.42)), calc("MULTIPLY", slope, 1.35)))
        streak = noise(1.0, 3.0, (11, 11, 0.5))
        rain = calc("MULTIPLY", clamp(calc("MULTIPLY_ADD", streak, 4.0, -2.1)), calc("SUBTRACT", 1.0, calc("ABSOLUTE", up.outputs[2])))
        film = calc("MULTIPLY", clamp(calc("MULTIPLY_ADD", up.outputs[2], 0.8, 0.0)), calc("MULTIPLY_ADD", cloud, 0.7, -0.1))
        total = clamp(calc("ADD", calc("ADD", calc("MULTIPLY", amount_, 0.85), calc("MULTIPLY", rain, 0.60)), calc("ADD", calc("MULTIPLY", film, 0.55), calc("MULTIPLY", corner, 0.35))))
        base = blend(base, (0.115, 0.090, 0.062), calc("MULTIPLY", total, dirt))
        rough = calc("ADD", rough, calc("MULTIPLY", total, dirt * 0.5))
    rough = calc("MINIMUM", calc("MAXIMUM", rough, 0.04), 1.0)
    shade = nodes.new("ShaderNodeAmbientOcclusion")
    shade.samples = 16
    shade.inputs["Distance"].default_value = 0.25
    orm = nodes.new("ShaderNodeCombineColor")
    links.new(shade.outputs["AO"], orm.inputs[0])
    links.new(rough, orm.inputs[1])
    links.new(calc("MULTIPLY", metallic, calc("SUBTRACT", 1.0, amount)) if amount else calc("ADD", metallic, 0.0), orm.inputs[2])
    final = blend(base, base, calc("ADD", 0.0, 0.0)) if isinstance(base, tuple) else base
    bumps = nodes.new("ShaderNodeBump")
    bumps.inputs["Distance"].default_value = bump
    level = fine if amount is None else calc("MULTIPLY_ADD", amount, 0.8, calc("MULTIPLY", fine, calc("MULTIPLY_ADD", amount, 0.8, 0.2)))
    links.new(level, bumps.inputs["Height"])
    diffuse, emission = nodes.new("ShaderNodeBsdfDiffuse"), nodes.new("ShaderNodeEmission")
    links.new(bumps.outputs[0], diffuse.inputs["Normal"])
    output, image = nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeTexImage")
    nodes.active = image
    material["sockets"] = name
    material.node_tree["parts"] = [final.node.name, orm.name, emission.name, diffuse.name, output.name, image.name]
    return material


def glass(name, color=(0.03, 0.045, 0.045), alpha=0.42, roughness=0.05):
    """See-through. It is not part of the bake."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    shader, output = nodes.new("ShaderNodeBsdfPrincipled"), nodes.new("ShaderNodeOutputMaterial")
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Alpha"].default_value = alpha
    links.new(shader.outputs[0], output.inputs[0])
    material.surface_render_method = "BLENDED"
    material["glass"] = True
    return material


def materials(paint, **options):
    """Everything a vehicle needs. paint are the values for skin()."""
    dirt = options.get("dirt", 0.8)
    rust = options.get("rust", 0.0)
    return {
        "paint": skin("paint", **paint),
        "dark": skin("dark", (0.012, 0.012, 0.013), 0.8),
        "under": skin("under", (0.028, 0.026, 0.024), 0.85, 0.2, dirt=dirt, rust=0.4),
        "rubber": skin("rubber", (0.016, 0.016, 0.017), 0.62),
        "tyre": skin("tyre", (0.022, 0.022, 0.023), 0.82, dirt=dirt * 0.8, low=0.0, high=0.7, bump=0.0004),
        "plastic": skin("plastic", (0.035, 0.036, 0.038), 0.58, dirt=dirt * 0.8, bump=0.0004, bump_scale=700, fade=0.35),
        "steel": skin("steel", (0.42, 0.43, 0.44), 0.42, 0.85, dirt=dirt, rust=0.35 + rust * 0.5, low=0.0, high=0.8),
        "chrome": skin("chrome", (0.72, 0.73, 0.74), 0.14, 1.0, dirt=dirt * 0.4, rust=rust),
        "mirror": skin("mirror", (0.8, 0.82, 0.84), 0.03, 1.0),
        "reflector": skin("reflector", (0.62, 0.64, 0.65), 0.16, 0.9),
        "amber": skin("amber", (0.75, 0.2, 0.008), 0.16),
        "red": skin("red_lamp", (0.42, 0.008, 0.008), 0.14),
        "white": skin("white_lamp", (0.62, 0.61, 0.58), 0.16),
        "cloth": skin("cloth", (0.05, 0.055, 0.065), 0.95, bump=0.001, bump_scale=500),
        "plate": skin("number_plate", (0.72, 0.72, 0.69), 0.4, dirt=dirt * 0.4, low=0.2, high=0.8),
        "ink": skin("ink", (0.012, 0.012, 0.014), 0.5),
        "glass": glass("glass"),
        "lens": glass("lens", (0.6, 0.62, 0.62), 0.22, 0.04),
    }


# ---------- Parts that every vehicle needs ----------

def wheel(body, m, center, radius, width, rim, part="body", style="holes", side=1, sides=34, flat=0.0, lugs=False, hub="steel", bolts=4, rim_material="steel"):
    """Wheel that looks towards +X. rim is the radius of the steel. side -1 turns it around."""
    b = Body()
    w = width / 2
    # The wall of the tyre bulges, the tread is nearly flat.
    wall = [(w * 0.80, rim * 0.985), (w * 0.93, rim * 1.015), (w * 1.0, rim + (radius - rim) * 0.36), (w * 0.985, rim + (radius - rim) * 0.62), (w * 0.90, radius - (radius - rim) * 0.13), (w * 0.80, radius * 0.988)]
    tread = []
    if lugs:
        tread = [(w * 0.4, radius * 0.985), (0, radius * 0.985), (-w * 0.4, radius * 0.985)]
    else:
        for k in (0.42, 0.0, -0.42):
            groove = 0.035
            tread += [(w * (k + groove), radius), (w * k, radius - 0.008), (w * (k - groove), radius)]
    b.turned((0, 0, 0), wall + tread + [(-a, r) for a, r in reversed(wall)], m["tyre"], sides=sides, crease=38)
    if lugs:
        count = 18
        for k in range(count * 2):
            hand = 1 if k % 2 else -1
            a = math.pi * k / count
            item = box((0, 0, 0), (w * 1.12, max(0.05, radius * 0.11), radius * 0.075), m["tyre"], 0.006, 0, 1)
            item.data.transform(Matrix.Rotation(a, 4, "X") @ Matrix.Translation((hand * w * 0.46, 0, radius * 0.985)) @ Matrix.Rotation(math.radians(hand * 40), 4, "Z"))
            b.objects(item)
    # Rim: flange, bed and the pressed disc
    lip = w * 0.86
    steel = m[rim_material]
    b.turned((0, 0, 0), [(lip - 0.012, rim * 0.93), (lip - 0.002, rim * 0.945), (lip + 0.004, rim * 0.985), (lip - 0.001, rim * 1.01), (lip - 0.008, rim * 1.012)], steel, sides=sides, crease=60)
    b.turned((0, 0, 0), [(-lip, rim * 0.96), (-w * 0.2, rim * 0.86), (lip - 0.03, rim * 0.875), (lip - 0.012, rim * 0.93)], steel, sides=sides, crease=60, bowl=True)
    deep = lip - 0.012
    profile = soft([(0, -0.012), (rim * 0.30, -0.012), (rim * 0.36, -0.030), (rim * 0.50, -0.034), (rim * 0.72, -0.004), (rim * 0.83, -0.014), (rim * 0.93, -0.055)], rim * 0.045)
    disc = Face("x", lambda y, z: deep + profile(np.hypot(y, z)))
    round_ = np.array(arc((0, 0), rim * 0.9, 0, 360, sides)[:-1])
    holes = []
    if style == "holes":
        for k in range(8):
            a = 2 * math.pi * (k + 0.5) / 8
            holes.append(np.array([(rim * 0.72 * math.cos(a) + rim * (0.085 * math.cos(b_) * math.cos(a) - 0.105 * math.sin(b_) * math.sin(a)),
                                    rim * 0.72 * math.sin(a) + rim * (0.085 * math.cos(b_) * math.sin(a) + 0.105 * math.sin(b_) * math.cos(a))) for b_ in (2 * math.pi * i / 10 for i in range(10))]))
    elif style == "slots":
        for k in range(10):
            a = 2 * math.pi * (k + 0.5) / 10
            holes.append(np.array([(rim * r * math.cos(a + t / r), rim * r * math.sin(a + t / r)) for r, t in ((0.70, -0.07), (0.70, 0.07), (0.76, 0.1), (0.82, 0.08), (0.82, -0.08), (0.76, -0.1))]))
    b.panel(disc, round_, steel, holes, gap=0, lip=0.012 if holes else 0, round_=0.002, grid=rim * 0.4, fine=24)
    b.turned((deep - 0.055, 0, 0), [(0, rim * 0.88), (0.001, 0.0)], m["dark"], sides=24)
    for k in range(bolts):
        a = 2 * math.pi * (k + 0.25) / bolts
        b.turned((deep - 0.031, rim * 0.43 * math.cos(a), rim * 0.43 * math.sin(a)), [(0, 0.0125), (0.013, 0.0125), (0.017, 0.009), (0.017, 0)], m["chrome"], sides=6, crease=20)
    cap = rim * 0.21
    b.turned((deep - 0.012, 0, 0), [(-0.004, cap), (0.012, cap), (0.021, cap * 0.86), (0.024, cap * 0.5), (0.0245, 0)], m[hub], sides=20)
    matrix = np.array([[side, 0, 0], [0, side, 0], [0, 0, 1]])
    for points, faces, corner, material, uv in b.parts["body"]:
        points, corner = points @ matrix.T, corner @ matrix.T
        if flat > 0:
            # Without air the lower side is wide and flat.
            points = points.copy()
            low = np.clip((-points[:, 2] - radius * 0.55) / (radius * 0.45), 0, 1)
            ring_ = np.hypot(points[:, 1], points[:, 2]) > rim * 1.03
            points[:, 0] *= 1 + 0.32 * low * ring_
            points[:, 2] = np.where(ring_, np.maximum(points[:, 2], -radius + flat), points[:, 2])
            points[:, 2] -= flat
            corner = smooth_normals(points, faces, 38)
        body.parts.setdefault(part, []).append((points + np.asarray(center, float), faces, corner, material, uv))



def flip(b):
    """The last part that was added is seen from its other side."""
    points, faces, corner, material, uv = b.parts["body"][-1]
    b.parts["body"][-1] = (points, faces[:, ::-1], -corner[:, ::-1], material, uv)



def clean(points):
    """Without points that lie on each other."""
    kept = []
    for p in np.asarray(points, float):
        if not kept or np.linalg.norm(p - kept[-1]) > 0.0008:
            kept.append(p)
    if np.linalg.norm(kept[0] - kept[-1]) < 0.0008:
        kept.pop()
    return np.array(kept)



def mirrored(points):
    """Closed outline from its right half, which begins and ends near the middle."""
    points = np.asarray(points, float)
    return np.concatenate((points, points[::-1] * (-1, 1)))



def flip_if(b, eye):
    """A bowl is seen from its open side."""
    points, faces, corner, material, uv = b.parts["body"][-1]
    middle_ = points[faces].mean(1)
    if ((np.asarray(eye) - middle_) * corner.mean(1)).sum(1).mean() < 0:
        flip(b)


def wheel_arch(b, m, side, y, axle, radius, low, inner=0.46, material="paint", lip=0.0065):
    """Folded edge around a wheel and the dark house behind it."""
    start = math.degrees(math.asin((low - axle) / radius))
    spot = side.points(np.array(arc((y, axle), radius - 0.001, start, 180 - start, 26)))
    out = np.repeat([[1.0, 0, 0]], len(spot), 0)
    b.sweep(spot, [(-0.03, -0.001), (lip - 0.001, -0.001), (lip + 0.001, 0.004), (lip, 0.013), (0.000, 0.021), (-0.03, 0.021)], m[material], outward=out, up=(0, 0, 1), caps=False)
    outer = float(spot[:, 0].min()) - 0.03
    b.turned((0, y, axle), [(outer, radius + 0.004), (inner, radius + 0.015), (inner - 0.001, 0.0)], m["dark"], sides=20, start=-10, sweep=200, bowl=True)


def handle(b, m, side, y, z, wide=0.17):
    """Shell in the door and the flap in it."""
    x = float(side.points([(y, z)])[0, 0])
    w = wide / 2
    b.panel(side, rounded([(y - w, z - 0.022), (y - w, z + 0.022), (y + w, z + 0.022), (y + w, z - 0.022)], 0.012, 0.08), m["plastic"], depth=-0.004, gap=0, lip=0.006)
    b.block((x + 0.011, y, z + 0.005), (0.016, wide - 0.028, 0.021), m["plastic"], 0.006)


def wiper(b, m, face, root, tip, blade, axis="z"):
    """Arm from the root to the middle of the blade, all as places on the glass."""
    def on(p, up):
        return Vector(face.points([p])[0] + face.normals([p])[0] * up)
    b.turned(on(root, 0.010), [(-0.02, 0.014), (0.006, 0.014), (0.012, 0.009), (0.012, 0)], m["plastic"], axis, 12)
    mid = np.asarray(blade[len(blade) // 2], float)
    root = np.asarray(root, float)
    b.pipe([on(root, 0.018), on(root * 0.7 + mid * 0.3, 0.022), on(mid, 0.013)], 0.0055, m["plastic"], 6)
    b.pipe([on(p, 0.008) for p in blade], 0.0045, m["rubber"], 6)


def pick(edge, i, j):
    return tuple(v[i:j] for v in edge)


def round_lamp(b, m, face, place, radius, part, ring_="chrome", deep=0.6, lens="lens"):
    """Round headlight with a ring, on the nose."""
    x, z = place
    y = float(face.points([place])[0, 1])
    b.turned((x, y - 0.006, z), [(0.0, radius * 0.93), (-radius * deep * 0.3, radius * 0.86), (-radius * deep * 0.75, radius * 0.6), (-radius * deep, radius * 0.25), (-radius * deep, 0)], m["reflector"], "y", 24)
    flip_if(b, (x, y + 0.5, z))
    b.turned((x, y - radius * deep, z), [(-0.004, radius * 0.18), (radius * 0.3, radius * 0.18), (radius * 0.38, radius * 0.1), (radius * 0.38, 0)], m["chrome"], "y", 10)
    b.turned((x, y, z), [(-0.03, radius * 1.1), (0.004, radius * 1.1), (0.011, radius * 1.05), (0.010, radius * 0.97), (-0.012, radius * 0.93)], m[ring_], "y", 28)
    b.turned((x, y - 0.002, z), [(0.0, radius * 0.96), (radius * 0.10, radius * 0.7), (radius * 0.16, radius * 0.35), (radius * 0.175, 0)], m[lens], "y", 24, part=part)


def window(b, m, face, hole, part, seal=0.014, grid=0.16, proud=-0.001, frame="rubber"):
    """Glass with a rubber seal in a hole of a panel."""
    inner = shrink(hole, seal)
    b.panel(face, shrink(hole, -0.003), m[frame], [inner], depth=proud, gap=0, lip=0.009, round_=0.0015)
    b.panel(face, shrink(inner, -0.004), m["glass"], depth=proud + 0.006, lip=0, gap=0, part=part, grid=grid)


def bumper(b, m, half, section, material, front=True, crease=28, part="body"):
    """Along the plan of one half (x, y), from the side to the middle."""
    half = np.asarray(half, float)
    path = np.concatenate((half, half[-2::-1] * (-1, 1)))
    path = path if front else path[::-1]
    b.sweep(np.column_stack((path, np.zeros(len(path)))), section, m[material], crease=crease, part=part)


def letters(body, text, place, size, material, turn=0.0, tilt=0.0, part="body"):
    """Flat text that is read by somebody who looks at the front (turn 180), at the rear (turn 0) or at a side."""
    curve = bpy.data.curves.new("text", "FONT")
    curve.body, curve.size, curve.extrude, curve.align_x, curve.align_y, curve.resolution_u = text, size, 0.0004, "CENTER", "CENTER", 2
    item = bpy.data.objects.new("text", curve)
    bpy.context.scene.collection.objects.link(item)
    mesh = bpy.data.meshes.new_from_object(item)
    bpy.data.objects.remove(item)
    mesh.materials.clear()
    mesh.materials.append(material)
    item = bpy.data.objects.new("text", mesh)
    bpy.context.scene.collection.objects.link(item)
    body.objects(item, Matrix.Translation(place) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Rotation(math.radians(90 - tilt), 4, "X"), part)


def number_plate(body, m, text, place, front, tilt=0.0, size=(0.52, 0.11), part="body"):
    turn = 180 if front else 0
    body.block(place, (size[0], 0.006, size[1]), m["plate"], 0.002, (-tilt if not front else -tilt, 0, turn), part)
    way = 1 if front else -1
    letters(body, text, (place[0], place[1] + way * 0.0034, place[2]), size[1] * 0.92, m["ink"], turn, tilt, part)


def seat(body, m, x, y, z, width=0.5, back=20.0, head=True, height=0.58):
    """Seat that looks to the front."""
    body.block((x, y, z + 0.09), (width, 0.5, 0.16), m["cloth"], 0.045, (4, 0, 0), segments=3)
    up = math.radians(back)
    for part_x in (x - width * 0.42, x + width * 0.42):
        body.block((part_x, y - 0.25 - math.sin(up) * height * 0.45, z + 0.12 + math.cos(up) * height * 0.45), (0.09, 0.13, height * 0.8), m["cloth"], 0.035, (back, 0, 0), segments=2)
    body.block((x, y - 0.26 - math.sin(up) * height / 2, z + 0.12 + math.cos(up) * height / 2), (width * 0.86, 0.12, height), m["cloth"], 0.045, (back, 0, 0), segments=3)
    if head:
        body.block((x, y - 0.27 - math.sin(up) * (height + 0.12), z + 0.12 + math.cos(up) * (height + 0.12)), (0.26, 0.09, 0.17), m["cloth"], 0.035, (back * 0.6, 0, 0), segments=3)
        for k in (-0.06, 0.06):
            body.pipe([(x + k, y - 0.27 - math.sin(up) * height, z + 0.12 + math.cos(up) * height), (x + k, y - 0.27 - math.sin(up) * (height + 0.06), z + 0.12 + math.cos(up) * (height + 0.06))], 0.006, m["chrome"], 6)


def steering_wheel(body, m, center, radius, lean):
    """lean is the angle of the column against the ground."""
    turn = Matrix.Translation(center) @ Matrix.Rotation(math.radians(90 - lean), 4, "X")
    ring_ = [turn @ Vector((radius * math.cos(a), radius * math.sin(a), 0)) for a in (2 * math.pi * k / 24 for k in range(24))]
    body.pipe(ring_, 0.013, m["rubber"], 8, closed=True)
    for a in (200, 340, 90):
        body.pipe([turn @ Vector((0, 0, -0.02)), turn @ Vector((radius * math.cos(math.radians(a)), radius * math.sin(math.radians(a)), 0))], 0.012, m["rubber"], 6)
    body.pipe([turn @ Vector((0, 0, 0.0)), turn @ Vector((0, 0, -0.35))], 0.03, m["rubber"], 10)


# ---------- Boxes with round edges, for cabs, bonnets and weights ----------

class RoundBox:
    """Box with round edges and corners whose sides are surfaces of their own, so that panels can be cut out of them.

    Two sides meet in the middle of the round edge, at the same points and with the same light. Below it is open.
    """

    def __init__(self, low, high, radius, step=0.13):
        self.low, self.high, self.radius, self.step = np.asarray(low, float), np.asarray(high, float), radius, step

    def face(self, axis, sign=1):
        a, b, c = Face.ORDER[axis]
        r = self.radius
        # The lower edge is not round.
        low, high = self.low + r, self.high - r
        low[2] = -99

        def height(u, v):
            du = np.maximum(np.maximum(u - high[a], low[a] - u), 0)
            dv = np.maximum(np.maximum(v - high[b], low[b] - v), 0)
            deep = np.sqrt(np.maximum(r * r - du * du - dv * dv, 1e-9)) - r
            return self.high[c] + deep if sign > 0 else self.low[c] - deep
        return Face(axis, height, sign)

    def _bend(self):
        """Edge of a side around a corner: how far it goes into both round edges."""
        r = self.radius
        t = np.linspace(0, r / math.sqrt(3), 4)[1:]
        along = np.sqrt((r * r - t * t) / 2)
        return [(a, s) for a, s in zip(along, t)] + [(s, a) for a, s in zip(along[-2::-1], t[-2::-1])]

    def rim(self, axis):
        """The upper three edges of a side that stands (from the high end over the top to the low end), or all four of the top."""
        a, b, _ = Face.ORDER[axis]
        r, half = self.radius, self.radius / math.sqrt(2)
        l, h = self.low + r, self.high - r
        line = lambda p, q: resample([p, q], self.step, False)  # noqa: E731
        bend = np.array(self._bend())
        first = np.array((h[a], h[b])) + bend
        second = np.array([(l[a] - u, h[b] + s) for u, s in bend])[::-1]
        if axis != "z":
            return np.concatenate((line((h[a] + half, self.low[2]), (h[a] + half, h[b])), first, line((h[a], h[b] + half), (l[a], h[b] + half)), second, line((l[a] - half, h[b]), (l[a] - half, self.low[2]))))
        third = np.array([(l[a] - u, l[b] - s) for u, s in bend])
        fourth = np.array([(h[a] + u, l[b] - s) for u, s in bend])[::-1]
        return clean(np.concatenate((line((h[a] + half, l[b]), (h[a] + half, h[b])), first, line((h[a], h[b] + half), (l[a], h[b] + half)), second,
                                     line((l[a] - half, h[b]), (l[a] - half, l[b])), third, line((l[a], l[b] - half), (h[a], l[b] - half)), fourth)))


def warp(b, change):
    """Bends everything that was built so far. The light follows."""
    for items in b.parts.values():
        for k, (points, faces, corner, material, uv) in enumerate(items):
            e = 1e-4
            sides = np.stack([(change(points + step) - change(points - step)) / (2 * e) for step in np.eye(3) * e], 2)
            back = np.linalg.inv(sides).transpose(0, 2, 1)
            items[k] = (change(points), faces, unit(np.einsum("nkij,nkj->nki", back[faces], corner)), material, uv)


# ---------- Pictures and files ----------

def studio(path, view, size=(1280, 720), samples=40, target=(0, 0, 0.66), distance=9.0, lens=60, ortho=None):
    """Picture under open sky on concrete. view is a direction or a name."""
    scene = bpy.context.scene
    ways = {"front": (0, 1, 0.03), "rear": (0, -1, 0.03), "side": (1, 0, 0.02), "left": (-1, 0, 0.02), "front34": (0.78, 1, 0.36), "rear34": (0.85, -1, 0.42), "top": (0, 0.001, 1)}
    if "studio" not in scene:
        scene["studio"] = True
        world = bpy.data.worlds.new("w")
        scene.world = world
        world.use_nodes = True
        nodes, links = world.node_tree.nodes, world.node_tree.links
        # Bright sky, darker ground: this shows every wave in the metal.
        where, split, ramp = nodes.new("ShaderNodeTexCoord"), nodes.new("ShaderNodeSeparateXYZ"), nodes.new("ShaderNodeValToRGB")
        links.new(where.outputs["Generated"], split.inputs[0])
        links.new(split.outputs[2], ramp.inputs[0])
        ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.0, (0.5, 0.52, 0.54, 1)
        ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.7, (0.22, 0.34, 0.56, 1)
        ramp.color_ramp.elements.new(0.04).color = (0.72, 0.76, 0.8, 1)
        links.new(ramp.outputs[0], nodes["Background"].inputs[0])
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        sun.data.energy, sun.data.angle = 3.6, 0.02
        sun.rotation_euler = [math.radians(v) for v in (48, 0, 128)]
        scene.collection.objects.link(sun)
        bpy.ops.mesh.primitive_plane_add(size=80)
        ground = bpy.context.object
        stone = bpy.data.materials.new("stone")
        stone.use_nodes = True
        stone.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.21, 0.205, 0.195, 1)
        stone.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
        ground.data.materials.append(stone)
        camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
        scene.collection.objects.link(camera)
        scene.camera = camera
    camera = scene.camera
    way = Vector(ways.get(view, view)).normalized()
    camera.data.lens = lens
    camera.data.type = "ORTHO" if ortho else "PERSP"
    if ortho:
        camera.data.ortho_scale = ortho
    camera.location = Vector(target) + way * distance
    camera.rotation_euler = (-way).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.cycles.samples, scene.cycles.use_denoising = samples, True
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def sheet(files, target, columns=2, wide=800):
    """Several pictures on one."""
    from PIL import Image
    pictures = [Image.open(f).convert("RGB") for f in files]
    tall = round(wide * pictures[0].height / pictures[0].width)
    rows = (len(files) + columns - 1) // columns
    whole = Image.new("RGB", (columns * wide + (columns - 1) * 4, rows * tall + (rows - 1) * 4), (30, 30, 30))
    for i, picture in enumerate(pictures):
        whole.paste(picture.resize((wide, tall), Image.LANCZOS), ((i % columns) * (wide + 4), (i // columns) * (tall + 4)))
    whole.save(target, quality=88)


def main_(build, name, target=(0, 0, 0.66), distance=9.0, views=("front34", "rear34", "side", "front")):
    """python <script> preview <folder> [view ...]"""
    reset()
    folder = sys.argv[2]
    body = build()
    items = body.build(name, preview=True)
    print("triangles", sum(triangles(i) for i in items), {i.name: triangles(i) for i in items})
    for material in bpy.data.materials:
        if "parts" in material.node_tree:
            show(material)
    wanted = sys.argv[3:] or views
    files = []
    for view in wanted:
        files.append(os.path.join(folder, f"{name}_{view}.png"))
        studio(files[-1], view, target=target, distance=distance)
    sheet(files, os.path.join(folder, f"{name}.jpg"), 2 if len(files) > 1 else 1)
