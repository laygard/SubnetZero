"""Builds large models such as maps out of simple shapes and writes them as glTF, without Blender.

All coordinates are those of the game: meters, y up. Every vertex carries a color that multiplies the surface.
It holds the paint of the part, and later also the dirt and the shade of its surroundings.
"""
import io
import json
import math
import struct
import sys

import numpy as np

import wood_grain

SIDES = {"-x": (0, -1), "+x": (0, 1), "-y": (1, -1), "+y": (1, 1), "-z": (2, -1), "+z": (2, 1)}
WHITE = (255, 255, 255)


def linear(color):
    """Colors are written as on the screen (0..255), but calculated in linear light."""
    value = np.array(color, dtype=float) / 255
    return np.where(value <= 0.04045, value / 12.92, ((value + 0.055) / 1.055) ** 2.4)


def unit(vector):
    vector = np.asarray(vector, dtype=float)
    return vector / np.linalg.norm(vector)


def round_sides(radius, sides, far=None):
    """Sides of a round part, at least so many that nobody sees corners. far: distance of a part that is never seen from close."""
    if sides < 5 or radius < 0.015:
        return sides
    if far is None:
        sides = max(sides, 40 if radius > 0.4 else 24 if radius >= 0.1 else 16 if radius > 0.045 else 12 if radius > 0.022 else 9)
    gap = 0.0016 if far is None else max(0.0016, 0.0011 * far)
    return max(sides, min(72, math.ceil(math.pi / math.acos(max(1 - gap / radius, -1)))))


def spread(low, high, step):
    count = 1 if step is None else max(1, round((high - low) / step))
    return np.linspace(low, high, count + 1)


def quads(index):
    """Two triangles for every cell of a grid of vertex numbers."""
    p, q, r, s = index[:-1, :-1].ravel(), index[1:, :-1].ravel(), index[1:, 1:].ravel(), index[:-1, 1:].ravel()
    return np.concatenate([np.stack([p, q, r], 1), np.stack([p, r, s], 1)])


def orient(positions, normals, faces):
    """Turns all triangles to the side their normals point to."""
    corner = positions[faces]
    cross = np.cross(corner[:, 1] - corner[:, 0], corner[:, 2] - corner[:, 0])
    wrong = np.einsum("ij,ij->i", cross, normals[faces].sum(1)) < 0
    faces[wrong] = faces[wrong][:, ::-1]
    return faces


class Mesh:
    """Collects triangles, sorted by part of the map and by material."""

    def __init__(self):
        self.pieces = []
        self.group = "map"
        # Ends of pipes and cables as (point, direction outwards, radius, length, piece, who built it), for loose_ends.py
        self.ends = []
        self.weld = False  # makes large models smaller

    def add(self, material, positions, normals, faces, tint=WHITE, uv=None, alpha=1.0):
        positions, normals = np.asarray(positions, dtype=float), np.asarray(normals, dtype=float)
        faces = orient(positions, normals, np.array(faces, dtype=np.int64))
        if material == "window" and uv is None:
            uv = np.full((len(positions), 2), 0.05)  # plain glass, see window_sheet.py
        self.pieces.append({
            "group": self.group, "material": material, "positions": positions, "normals": normals, "faces": faces,
            "tint": np.tile(linear(tint), (len(positions), 1)), "uv": None if uv is None else np.asarray(uv, dtype=float),
            "alpha": np.broadcast_to(alpha, len(positions)).astype(float),
        })

    def distance(self, place):
        """How far away a part of the surroundings is for somebody at the edge of a map. None for parts one can touch."""
        return None if self.group != "far" else max(math.hypot(place[0], place[2]) - 30, 2.0)

    # ---------- Shapes ----------

    def box(self, low, high, material, tint=WHITE, bevel=0.012, step=None, skip=()):
        """Box with cut edges, whose normals make the cuts look round. step splits large sides, so that they can hold dirt and shade."""
        low, high = np.minimum(low, high).astype(float), np.maximum(low, high).astype(float)
        bevel = min(bevel, (high - low).min() * 0.3)
        # Next to a side that is left out there is no edge to cut.
        lines = [spread(low[i] + bevel * (f"-{axis}" not in skip), high[i] - bevel * (f"+{axis}" not in skip), step) for i, axis in enumerate("xyz")]
        positions, normals, faces, start, borders = [], [], [], 0, {}
        for name, (axis, side) in SIDES.items():
            if name in skip:
                continue
            a, b = (axis + 1) % 3, (axis + 2) % 3
            grid = np.zeros((len(lines[a]), len(lines[b]), 3))
            grid[..., axis] = high[axis] if side > 0 else low[axis]
            grid[..., a], grid[..., b] = lines[a][:, None], lines[b][None, :]
            index = start + np.arange(grid.shape[0] * grid.shape[1]).reshape(grid.shape[:2])
            normal = np.zeros(3)
            normal[axis] = side
            positions.append(grid.reshape(-1, 3))
            normals.append(np.tile(normal, (index.size, 1)))
            faces.append(quads(index))
            start += index.size
            for other, end, border in ((a, -1, index[0]), (a, 1, index[-1]), (b, -1, index[:, 0]), (b, 1, index[:, -1])):
                borders[(axis, side, other, end)] = border
        if bevel > 0:
            for (axis, side, other, end), border in borders.items():
                partner = borders.get((other, end, axis, side))
                if axis < other and partner is not None:
                    faces.append(quads(np.stack([border, partner])))
            for x in (-1, 1):
                for y in (-1, 1):
                    for z in (-1, 1):
                        corner = [borders.get(key) for key in ((0, x, 1, y), (1, y, 0, x), (2, z, 0, x))]
                        if all(border is not None for border in corner):
                            faces.append([[corner[0][-(z > 0)], corner[1][-(z > 0)], corner[2][-(y > 0)]]])
        self.add(material, np.concatenate(positions), np.concatenate(normals), np.concatenate(faces), tint)

    def sheet(self, origin, right, up, width, height, material, tint=WHITE, step=None, uv=None, alpha=1.0):
        """Flat rectangle that is seen from one side, from which right and up are right and up."""
        origin, right, up = np.asarray(origin, dtype=float), unit(right), unit(up)
        x, y = spread(0, width, step), spread(0, height, step)
        grid = origin + x[:, None, None] * right + y[None, :, None] * up
        index = np.arange(len(x) * len(y)).reshape(len(x), len(y))
        picture = None
        if uv is not None:
            u, v = np.meshgrid(np.linspace(uv[0], uv[2], len(x)), np.linspace(uv[3], uv[1], len(y)), indexing="ij")
            picture = np.stack([u.ravel(), v.ravel()], 1)
        self.add(material, grid.reshape(-1, 3), np.tile(np.cross(right, up), (index.size, 1)), quads(index), tint, picture, alpha)

    def lathe(self, base, axis, profile, material, tint=WHITE, sides=16, caps=True, inside=False, exact=False):
        """Turned part: profile is a list of (distance along the axis, radius). Sharp corners of the profile stay sharp.

        More sides are used where one would see corners. exact: only as many as asked for."""
        base, axis = np.asarray(base, dtype=float), unit(axis)
        sides = sides if exact else round_sides(max(r for _, r in profile), sides, self.distance(base))
        side = unit(np.cross(axis, (0, 0, 1) if abs(axis[2]) < 0.9 else (1, 0, 0)))
        angles = np.linspace(0, 2 * math.pi, sides + 1)
        ring = np.cos(angles)[:, None] * side + np.sin(angles)[:, None] * np.cross(axis, side)
        profile = np.asarray(profile, dtype=float)
        slopes = [unit((a[1] - b[1], b[0] - a[0])) for a, b in zip(profile, profile[1:])]
        flip = -1 if inside else 1
        positions, normals, faces = [], [], []
        for i, slope in enumerate(slopes):
            for end in (0, 1):
                near = i + (1 if end else -1)
                soft = 0 <= near < len(slopes) and slope @ slopes[near] > 0.75
                normal = unit(slope + slopes[near]) if soft else slope
                along, radius = profile[i + end]
                positions.append(base + along * axis + radius * ring)
                normals.append((normal[0] * axis + normal[1] * ring) * flip)
            faces.append(quads(np.arange(2 * (sides + 1)).reshape(2, -1) + i * 2 * (sides + 1)))
        self.add(material, np.concatenate(positions), np.concatenate(normals), np.concatenate(faces), tint)
        for (along, radius), direction in ((profile[0], -axis), (profile[-1], axis)):
            if caps and radius > 1e-4:
                points = base + along * axis + radius * ring[:-1]
                fan = np.stack([np.zeros(sides - 2, int), np.arange(sides - 2) + 1, np.arange(sides - 2) + 2], 1)
                self.add(material, points, np.tile(direction, (sides, 1)), fan, tint)

    def rod(self, a, b, radius, material, tint=WHITE, sides=8, caps=True):
        a, b = np.asarray(a, dtype=float), np.asarray(b, dtype=float)
        self.lathe(a, b - a, [(0, radius), (np.linalg.norm(b - a), radius)], material, tint, sides, caps)
        self.keep_ends(a, b, unit(a - b), unit(b - a), radius, np.linalg.norm(b - a))

    def keep_ends(self, a, b, before, after, radius, length):
        maker = sys._getframe(2)
        maker = f"{maker.f_code.co_name}:{maker.f_lineno} from {maker.f_back.f_code.co_name}:{maker.f_back.f_lineno}"
        self.ends += [(a, before, radius, length, self.pieces[-1], maker), (b, after, radius, length, self.pieces[-1], maker)]

    def tube(self, points, radius, material, tint=WHITE, sides=10, bend=None, flanges=0.0, caps=False, exact=False):
        """Pipe along a line with round bends, or sharp ones for bend=0. flanges is the distance between two joints. caps: closes both ends."""
        points = [np.asarray(p, dtype=float) for p in points]
        sides = sides if exact else round_sides(radius, sides, self.distance(points[0]))
        bend = radius * 2.5 if bend is None else bend
        way = [points[0]]
        for before, here, after in zip(points, points[1:], points[2:]):
            a, b = unit(before - here), unit(after - here)
            cut = min(bend, np.linalg.norm(before - here) * 0.45, np.linalg.norm(after - here) * 0.45)
            for t in np.linspace(0, 1, 5) if bend > 0 else (0.5,):
                way.append((1 - t) ** 2 * (here + a * cut) + 2 * t * (1 - t) * here + t * t * (here + b * cut))
        way.append(points[-1])
        directions = [unit(b - a) for a, b in zip(way, way[1:])]
        tangents = [directions[0], *(unit(a + b) for a, b in zip(directions, directions[1:])), directions[-1]]
        side = np.cross(tangents[0], (0, 1, 0) if abs(tangents[0][1]) < 0.9 else (1, 0, 0))
        angles = np.linspace(0, 2 * math.pi, sides + 1)
        positions, normals = [], []
        for point, tangent in zip(way, tangents):
            side = unit(side - tangent * (side @ tangent))
            ring = np.cos(angles)[:, None] * side + np.sin(angles)[:, None] * np.cross(tangent, side)
            positions.append(point + ring * radius)
            normals.append(ring)
        self.add(material, np.concatenate(positions), np.concatenate(normals), quads(np.arange(len(way) * (sides + 1)).reshape(len(way), -1)), tint)
        self.keep_ends(way[0], way[-1], -directions[0], directions[-1], radius, sum(np.linalg.norm(b - a) for a, b in zip(points, points[1:])))
        for end, way_out in ((0, -directions[0]), (-1, directions[-1])) if caps else ():
            rim = positions[end][:-1]
            fan = np.stack([np.zeros(sides - 2, int), np.arange(sides - 2) + 1, np.arange(sides - 2) + 2], 1)
            self.add(material, rim, np.tile(way_out, (sides, 1)), fan, tint)
        for a, b in zip(points, points[1:]) if flanges else ():
            length = np.linalg.norm(b - a)
            for distance in np.arange(flanges / 2, length - radius * 3, flanges):
                self.lathe(a + (b - a) / length * distance, b - a, [(-0.03, radius * 1.4), (0.03, radius * 1.4)], material, tint, sides, exact=exact)

    def beam(self, a, b, width, height, material, tint=WHITE):
        """Straight bar in any direction, for frames and trusses."""
        a, b = np.asarray(a, dtype=float), np.asarray(b, dtype=float)
        way = unit(b - a)
        side = unit(np.cross(way, (0, 1, 0) if abs(way[1]) < 0.99 else (1, 0, 0)))
        up = np.cross(side, way)
        corners = [side * width / 2 * s + up * height / 2 * t for s, t in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for i in range(4):
            p, q = corners[i], corners[(i + 1) % 4]
            self.add(material, [a + p, a + q, b + q, b + p], np.tile(unit(p + q), (4, 1)), [[0, 1, 2], [0, 2, 3]], tint)

    def extrude(self, outline, low, high, axis, material, tint=WHITE):
        """Convex outline of (other horizontal axis, y) with a thickness along x (axis 0) or z (axis 2)."""
        def place(point, depth):
            return (depth, point[1], point[0]) if axis == 0 else (point[0], point[1], depth)
        count = len(outline)
        middle = np.mean([place(p, (low + high) / 2) for p in outline], axis=0)
        fan = np.stack([np.zeros(count - 2, int), np.arange(count - 2) + 1, np.arange(count - 2) + 2], 1)
        for depth, side in ((low, -1), (high, 1)):
            normal = np.zeros(3)
            normal[axis] = side
            self.add(material, [place(p, depth) for p in outline], np.tile(normal, (count, 1)), fan, tint)
        for a, b in zip(outline, outline[1:] + outline[:1]):
            points = np.array([place(a, low), place(b, low), place(b, high), place(a, high)], dtype=float)
            normal = unit(np.cross(points[1] - points[0], points[3] - points[0]))
            normal = normal if normal @ (points.mean(0) - middle) > 0 else -normal
            self.add(material, points, np.tile(normal, (4, 1)), [[0, 1, 2], [0, 2, 3]], tint)

    # ---------- Result ----------

    def triangle_count(self):
        return sum(len(piece["faces"]) for piece in self.pieces)

    def write(self, path, materials, pictures, joints=None):
        """materials: name -> glTF material without its name. pictures: list of (PIL image, "png" or "jpeg").

        joints: name of a part -> (point it turns around, name of the part it hangs on or None), for models that move.
        """
        joints = joints or {}
        data, views, accessors = io.BytesIO(), [], []

        def store(blob, target=None):
            data.write(b"\0" * (-data.tell() % 4))
            views.append({"buffer": 0, "byteOffset": data.tell(), "byteLength": len(blob), **({"target": target} if target else {})})
            data.write(blob)
            return len(views) - 1

        def accessor(array, kind, component, target=34962, **more):
            accessors.append({"bufferView": store(array.tobytes(), target), "componentType": component, "count": len(array), "type": kind, **more})
            return len(accessors) - 1

        names = sorted({piece["material"] for piece in self.pieces})
        meshes = []
        for group in dict.fromkeys(piece["group"] for piece in self.pieces):
            primitives = []
            for number, name in enumerate(names):
                parts = [p for p in self.pieces if p["group"] == group and p["material"] == name]
                if not parts:
                    continue
                offsets = np.cumsum([0] + [len(p["positions"]) for p in parts])
                positions = (np.concatenate([p["positions"] for p in parts]) - joints.get(group, ((0, 0, 0), None))[0]).astype("<f4")
                normals = np.concatenate([p["normals"] for p in parts])
                normals = (normals / np.linalg.norm(normals, axis=1, keepdims=True)).astype("<f4")
                colors = np.concatenate([np.column_stack([p["tint"], p["alpha"]]) for p in parts])
                if name == wood_grain.WOOD:
                    colors[:, 3] = wood_grain.grain(positions, np.concatenate([p["faces"] + o for p, o in zip(parts, offsets)]))
                colors = (np.clip(colors, 0, 1) * 255 + 0.5).astype(np.uint8)
                indices = np.concatenate([p["faces"] + o for p, o in zip(parts, offsets)]).reshape(-1, 1)
                uv = np.concatenate([p["uv"] for p in parts]) if all(p["uv"] is not None for p in parts) else None
                if self.weld:
                    # Corners that are the same in everything are stored once. Differences below a tenth of a millimeter or half a degree cannot be seen.
                    positions = (np.round(positions, 4) + 0.0).astype("<f4")
                    normals = (np.round(normals, 2) + 0.0).astype("<f4")
                    normals /= np.linalg.norm(normals, axis=1, keepdims=True)
                    rows = np.concatenate([np.ascontiguousarray(a).view(np.uint8).reshape(len(positions), -1) for a in (positions, normals, colors) + (() if uv is None else (uv,))], 1)
                    _, chosen, fresh = np.unique(rows, axis=0, return_index=True, return_inverse=True)
                    positions, normals, colors, indices = positions[chosen], normals[chosen], colors[chosen], fresh.reshape(-1)[indices]
                    uv = None if uv is None else uv[chosen]
                small = len(positions) < 65535
                attributes = {
                    "POSITION": accessor(positions, "VEC3", 5126, min=positions.min(0).tolist(), max=positions.max(0).tolist()),
                    "NORMAL": accessor(normals, "VEC3", 5126),
                    "COLOR_0": accessor(colors, "VEC4", 5121, normalized=True),
                }
                if uv is not None:
                    # Inside of a picture two bytes for each number are exact enough and take half of the room.
                    if uv.min() >= 0 and uv.max() <= 1:
                        attributes["TEXCOORD_0"] = accessor((uv * 65535 + 0.5).astype("<u2"), "VEC2", 5123, normalized=True)
                    else:
                        attributes["TEXCOORD_0"] = accessor(uv.astype("<f4"), "VEC2", 5126)
                primitives.append({"attributes": attributes, "material": number,
                                   "indices": accessor(indices.astype("<u2" if small else "<u4"), "SCALAR", 5123 if small else 5125, 34963)})
            meshes.append({"name": group, "primitives": primitives})
        nodes, top = [{"name": mesh["name"], "mesh": i} for i, mesh in enumerate(meshes)], list(range(len(meshes)))
        order = [mesh["name"] for mesh in meshes]
        for name, (pivot, parent) in joints.items():
            nodes[order.index(name)]["translation"] = [float(v) for v in np.subtract(pivot, joints[parent][0] if parent else (0, 0, 0))]
            if parent:
                nodes[order.index(parent)].setdefault("children", []).append(order.index(name))
                top.remove(order.index(name))
        images = []
        for picture, kind in pictures:
            blob = io.BytesIO()
            picture.save(blob, "PNG" if kind == "png" else "JPEG", **({"optimize": True} if kind == "png" else {"quality": 88}))
            images.append({"bufferView": store(blob.getvalue()), "mimeType": f"image/{kind}"})
        data.write(b"\0" * (-data.tell() % 4))
        body = data.getvalue()
        document = {
            "asset": {"version": "2.0", "generator": "SubnetZero tools/assets"}, "scene": 0,
            "scenes": [{"nodes": top}],
            "nodes": nodes, "meshes": meshes,
            "materials": [{"name": name, **materials.get(name, {})} for name in names],
            "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": len(body)}],
            "extensionsUsed": ["KHR_materials_emissive_strength"],
        }
        if images:
            document["images"] = images
            document["textures"] = [{"source": i, "sampler": 0} for i in range(len(images))]
            document["samplers"] = [{"magFilter": 9729, "minFilter": 9987, "wrapS": 33071, "wrapT": 33071}]
        text = json.dumps(document, separators=(",", ":")).encode()
        text += b" " * (-len(text) % 4)
        with open(path, "wb") as file:
            file.write(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(body)))
            file.write(struct.pack("<I4s", len(text), b"JSON") + text)
            file.write(struct.pack("<I4s", len(body), b"BIN\0") + body)
