"""Clothes: tubes and strips of cloth with folds, seams and stitches, and the surface that shows them.

Every part carries two extra maps in meters. "cloth" is the place on the piece of cloth, measured from its middle,
"edge" its half width and height. From both the surface knows how far it is to the next seam.
The value "crease" of the points says how much the cloth is wrinkled there.
"""
import numpy as np

from modeling import *  # noqa: F403
from mathutils import Euler, noise as space_noise
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

FAR = 1000.0  # no seam in this direction


# ---------- Shapes ----------

def spline(rows, count):
    """The same curve with evenly spaced points. The first three values of a row are the place, all others follow."""
    rows = [tuple(row) for row in rows]
    lengths = [0.0]
    for a, b in zip(rows, rows[1:]):
        lengths.append(lengths[-1] + max((Vector(b[:3]) - Vector(a[:3])).length, 1e-5))

    def slope(i, k):
        a, b = max(i - 1, 0), min(i + 1, len(rows) - 1)
        return (rows[b][k] - rows[a][k]) / (lengths[b] - lengths[a])

    result, piece = [], 0
    for step in range(count):
        at = lengths[-1] * step / (count - 1)
        while piece < len(rows) - 2 and at > lengths[piece + 1]:
            piece += 1
        size = lengths[piece + 1] - lengths[piece]
        t = min(1.0, (at - lengths[piece]) / size)
        h = (2 * t ** 3 - 3 * t ** 2 + 1, t ** 3 - 2 * t ** 2 + t, 3 * t ** 2 - 2 * t ** 3, t ** 3 - t ** 2)
        result.append(tuple(h[0] * a + h[1] * size * slope(piece, k) + h[2] * b + h[3] * size * slope(piece + 1, k)
                            for k, (a, b) in enumerate(zip(rows[piece], rows[piece + 1]))))
    return result


def wrinkle(along, a, b, seed):
    """Height of a fold between about -1 and 1. The folds lie across the limb and run into each other."""
    bend = 0.7 * space_noise.noise(Vector((a * 1.1 + seed, b * 1.1, along * 7)))
    sharp = 1 - 3.2 * abs(space_noise.noise(Vector((a * 0.9, b * 0.9 + seed, along * 17 + bend * 2.2))))
    return 0.65 * sharp + 0.8 * space_noise.noise(Vector((a * 1.7, b * 1.7 - seed, along * 9)))


def _mapped(bm):
    return bm.loops.layers.uv.new("cloth"), bm.loops.layers.uv.new("edge"), bm.verts.layers.float.new("crease")


def _mesh(bm, name, material, outside=True):
    if outside:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    item = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(item)
    mesh.materials.append(material)
    return item


def cloth_tube(path, sizes, material, rings=24, sides=20, up=(0, 1, 0), power=2.0, folds=0.0, crease=None, hem=(False, False), seam=180, seed=0.0, name="part"):
    """Sleeve, leg or body of a garment. sizes: (along up, across) radius, crease: 0..1 for each point of the path.

    hem: whether the cloth is turned in at the start and at the end. seam: angle of the seam, 0 is the direction up.
    """
    rows = spline([(*p, *s, c) for p, s, c in zip(path, sizes, crease or [0.5] * len(path))], rings)
    places = [Vector(row[:3]) for row in rows]
    lengths = [0.0]
    for a, b in zip(places, places[1:]):
        lengths.append(lengths[-1] + (b - a).length)
    total = lengths[-1]
    bm = bmesh.new()
    cloth, edge, wrinkled = _mapped(bm)
    loops = []

    def circle(i, less=0.0, shift=0.0):
        way = (places[min(i + 1, rings - 1)] - places[max(i - 1, 0)]).normalized()
        first = (Vector(up) - way * way.dot(Vector(up))).normalized()
        second = way.cross(first)
        a, b, c = rows[i][3:6]
        points = []
        for k in range(sides):
            angle = math.radians(seam) + 2 * math.pi * k / sides
            x, y = math.cos(angle), math.sin(angle)
            x, y = math.copysign(abs(x) ** (2 / power), x), math.copysign(abs(y) ** (2 / power), y)
            high = folds * max(c, 0) * wrinkle(lengths[i] + shift, x, y, seed) if folds else 0.0
            vertex = bm.verts.new(places[i] + way * shift + first * x * (a + high - less) + second * y * (b + high - less))
            vertex[wrinkled] = max(c, 0)
            points.append(vertex)
        around = sum((points[k].co - points[k - 1].co).length for k in range(sides))
        loops.append((points, lengths[i] + shift - total / 2, around))

    if hem[0]:
        circle(0, 0.006, 0.022)
        circle(0, 0.005, 0.002)
    for i in range(rings):
        circle(i)
    if hem[1]:
        circle(rings - 1, 0.005, -0.002)
        circle(rings - 1, 0.006, -0.022)
    end = total / 2 if any(hem) else FAR
    for (a, ya, ra), (b, yb, rb) in zip(loops, loops[1:]):
        for k in range(sides):
            j = (k + 1) % sides
            face = bm.faces.new((a[k], a[j], b[j], b[k]))
            for loop, part, y, r in zip(face.loops, (k, k + 1, k + 1, k), (ya, ya, yb, yb), (ra, ra, rb, rb)):
                loop[cloth].uv = ((part / sides - 0.5) * r, y)
                loop[edge].uv = (r / 2, end)
    for points, y, _ in (loops[0], loops[-1]):
        face = bm.faces.new(points)
        for loop in face.loops:
            loop[cloth].uv, loop[edge].uv = (0, y), (FAR, FAR)
    return _mesh(bm, name, material)


def rings_of_cloth(rows, material, hem=(False, False), crease=0.5, name="part"):
    """Tube through given rings of points, bottom first. The seam is where the rings begin."""
    middle = [sum(row, Vector()) / len(row) for row in rows]
    lines = [(row, 0.0) for row in rows]
    if hem[0]:
        lines = [([p + (middle[0] - p) * 0.06 + (middle[1] - middle[0]).normalized() * 0.022 for p in rows[0]], 0.022), ([p + (middle[0] - p) * 0.05 for p in rows[0]], 0.0)] + lines
    if hem[1]:
        lines += [([p + (middle[-1] - p) * 0.05 for p in rows[-1]], 0.0), ([p + (middle[-1] - p) * 0.06 + (middle[-2] - middle[-1]).normalized() * 0.022 for p in rows[-1]], -0.022)]
    sides, bm = len(rows[0]), bmesh.new()
    cloth, edge, wrinkled = _mapped(bm)
    grid, ways, way = [], [], 0.0
    for i, (row, _) in enumerate(lines):
        if i:
            way += sum((a - b).length for a, b in zip(row, lines[i - 1][0])) / sides
        ways.append(way)
        grid.append([bm.verts.new(p) for p in row])
        for vertex in grid[-1]:
            vertex[wrinkled] = crease
    around = [sum((row[k] - row[k - 1]).length for k in range(sides)) for row, _ in lines]
    end = ways[-1] / 2 if any(hem) else FAR
    for i in range(len(grid) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            face = bm.faces.new((grid[i][k], grid[i][j], grid[i + 1][j], grid[i + 1][k]))
            for loop, a, b in zip(face.loops, (k, k + 1, k + 1, k), (i, i, i + 1, i + 1)):
                loop[cloth].uv = ((a / sides - 0.5) * around[b], ways[b] - ways[-1] / 2)
                loop[edge].uv = (around[b] / 2, end)
    item = _mesh(bm, name, material, outside=False)
    bm = bmesh.new()
    bm.from_mesh(item.data)
    bm.normal_update()
    if sum(face.normal.dot(face.calc_center_median() - sum(middle, Vector()) / len(middle)) for face in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(item.data)
    bm.free()
    return item


def around(tree, levels, material, room=0.01, sides=36, hollow=1.0, folds=0.0, seed=0.0, seam=90, middle=(0.0, -0.02), hem=(False, False), crease=0.5, limit=9.0, name="part"):
    """Garment around the trunk or the neck. room: distance from what is below it, one value or one for each height.

    hollow: 1 follows the surface, 0 spans all hollows like stiff material. limit: largest distance from the middle.
    """
    from mathutils.geometry import convex_hull_2d
    rooms = room if isinstance(room, (list, tuple)) else [room] * len(levels)
    rows = []
    for z, space in zip(levels, rooms):
        flat = []
        for k in range(sides):
            angle = math.radians(seam) + 2 * math.pi * k / sides
            way = Vector((math.cos(angle), math.sin(angle), 0))
            start = Vector((*middle, z))
            hit = tree.ray_cast(start + way * 0.5, -way, 0.5)[0]
            flat.append((way, min((hit - start).length, limit) if hit else 0.05))
        points = [Vector((way.x, way.y)) * far for way, far in flat]
        corners = [points[i] for i in convex_hull_2d(points)]
        row = []
        for way, far in flat:
            outer = far
            for a, b in zip(corners, corners[1:] + corners[:1]):
                side = Vector((b.y - a.y, a.x - b.x))
                against = side.x * way.x + side.y * way.y
                if abs(against) > 1e-9:
                    t = (side.x * a.x + side.y * a.y) / against
                    place = Vector((way.x, way.y)) * t
                    if t > 0 and (place - a).dot(b - a) >= -1e-9 and (place - b).dot(a - b) >= -1e-9:
                        outer = max(outer, t)
            wave = folds * wrinkle(z, way.x, way.y, seed) if folds else 0.0
            row.append(Vector((*middle, z)) + way * (far * hollow + outer * (1 - hollow) + space + wave))
        # Single points that hit a fold do not show in stiff material.
        rows.append([(row[k - 1] + row[k] * 2 + row[(k + 1) % sides]) / 4 for k in range(sides)])
    return rings_of_cloth(rows, material, hem, crease, name)


def facing(normal):
    """Turn of a part whose outer side is +Y, so that it lies on a surface with this normal."""
    return math.degrees(math.asin(max(-1, min(1, normal.z)))), 0, -math.degrees(math.atan2(normal.x, normal.y))


def spot(tree, angle, z, middle=(0.0, -0.02), reach=0.5):
    """Place and normal on the outside at one height. angle: 0 is the front, 90 the right side."""
    way = Vector((math.sin(math.radians(angle)), math.cos(math.radians(angle)), 0))
    start = Vector((*middle, z))
    place, normal, _, _ = tree.ray_cast(start + way * reach, -way, reach)
    if place is None:
        place, normal, _, _ = tree.find_nearest(start + way * 0.12)
    return place, normal if normal.dot(way) > 0 else -normal


def tree_of(*parts):
    """Search tree of finished parts, so that straps and pockets can lie on them."""
    points, faces = [], []
    for part in parts:
        start = len(points)
        points += [vertex.co.copy() for vertex in part.data.vertices]
        faces += [[start + index for index in face.vertices] for face in part.data.polygons]
    return BVHTree.FromPolygons(points, faces)


def _strip(rows, normals, thickness, width, length, material, closed, name, sink=0.004, crease=0.0):
    """Cloth on something else. rows[i][j] are points of its upper side, i along, j across."""
    bm = bmesh.new()
    cloth, edge, wrinkled = _mapped(bm)
    grid = []
    for line, normal in zip(rows, normals):
        low = [p - n * (thickness + sink) for p, n in zip(line, normal)]
        grid.append([bm.verts.new(p) for p in (low[0], *line, low[-1])])
    if not closed:
        # Both ends are turned down as well.
        for at, i in ((0, 0), (len(grid), -1)):
            grid.insert(at, [bm.verts.new(p - n * (thickness + sink)) for p, n in zip((rows[i][0], *rows[i], rows[i][-1]), (normals[i][0], *normals[i], normals[i][-1]))])
    for line in grid:
        for vertex in line:
            vertex[wrinkled] = crease
    count, across = len(grid), len(grid[0])
    for i in range(count if closed else count - 1):
        for j in range(across - 1):
            following = (i + 1) % count
            face = bm.faces.new((grid[i][j], grid[following][j], grid[following][j + 1], grid[i][j + 1]))
            for loop, a, b in zip(face.loops, (i, i + 1, i + 1, i), (j, j, j + 1, j + 1)):
                along = a / count if closed else min(max((a - 1) / (count - 3), 0), 1)
                loop[cloth].uv = ((min(max((b - 1) / (across - 3), 0), 1) - 0.5) * width, (along - 0.5) * length)
                loop[edge].uv = (width / 2, FAR if closed else length / 2)
    # The strip is open below, and there Blender only guesses which side is outside. All faces were made in the same order, so
    # the upper side tells it for all of them. A part that is inside out would be baked as if it was in the dark.
    bm.normal_update()
    first = 0 if closed else 1
    upper = [(grid[first + i][1 + j].co, away) for i, line in enumerate(normals) for j, away in enumerate(line)]
    nearest = KDTree(len(upper))
    for i, (point, _) in enumerate(upper):
        nearest.insert(point, i)
    nearest.balance()
    if sum(face.normal.dot(upper[nearest.find(face.calc_center_median())[1]][1]) * face.calc_area() for face in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    return _mesh(bm, name, material, outside=False)


def strap(points, width, material, on, count=20, thickness=0.003, across=3, smooth=2, bulge=0.0, even=0, name="part"):
    """Strip that lies on other parts: harness, belt, pocket. points are only roughly on the surface. even: how far it spans what is below it."""
    middle = [Vector(p[:3]) for p in spline(points, count)]

    def snap(point):
        place, normal, _, _ = on.find_nearest(point)
        return place, normal if (point - place).dot(normal) > -0.5 * (point - place).length else -normal

    found = [snap(p) for p in middle]
    for _ in range(smooth):
        found = [(found[i][0] if i in (0, count - 1) else (found[i - 1][0] + found[i][0] * 2 + found[i + 1][0]) / 4,
                  (found[max(i - 1, 0)][1] + found[i][1] * 2 + found[min(i + 1, count - 1)][1]).normalized()) for i in range(count)]
    rows, normals, heights = [], [], np.zeros((count, across))
    for i, (place, normal) in enumerate(found):
        way = (found[min(i + 1, count - 1)][0] - found[max(i - 1, 0)][0]).normalized()
        side = way.cross(normal).normalized()
        line, directions = [], []
        for j in range(across):
            t = j / (across - 1) * 2 - 1
            point = place + side * t * width / 2
            low, away = snap(point + normal * 0.01)
            # Straps are tight: they do not sink into every small fold.
            heights[i, j] = max((low - place).dot(normal), -0.004 - width * 0.12)
            line.append(point + normal * (thickness + bulge * (1 - t * t) * (0.25 + 0.75 * math.sin(math.pi * i / (count - 1)))))
            directions.append(normal)
        rows.append(line)
        normals.append(directions)
    raw = heights
    for _ in range(even):
        wide = np.pad(heights, 1, "edge")
        heights = np.maximum((wide[:-2, 1:-1] + wide[2:, 1:-1] + wide[1:-1, :-2] + wide[1:-1, 2:] + 2 * wide[1:-1, 1:-1]) / 6, raw - 0.004)
    rows = [[point + away * float(height) for point, away, height in zip(*line)] for line in zip(rows, normals, heights)]
    length = sum((a[0] - b[0]).length for a, b in zip(found, found[1:]))
    return _strip(rows, normals, thickness, width, length, material, False, name)


def band(center, axis, width, material, on, count=28, thickness=0.004, across=3, bulge=0.0, part=None, front=(0, 1, 0), reach=0.3, folds=0.0, sink=0.004, inside=False, even=0, name="part"):
    """Strip around a limb or the body. part: (from, to) in degrees around the axis if it is not closed, 0 is the direction front.

    sink: how deep its edges reach into what it lies on. Pads on joints need more, or a gap opens when the limb bends.
    inside: measured from the middle of the limb, because something else is next to it.
    even: how far it spans the folds below it, like stiff cloth does.
    """
    center, axis = Vector(center), Vector(axis).normalized()
    first = (Vector(front) - axis * axis.dot(Vector(front))).normalized()
    second = axis.cross(first)
    rows, normals = [], []
    for i in range(count):
        angle = math.radians(360 * i / count if part is None else part[0] + (part[1] - part[0]) * i / (count - 1))
        way = first * math.cos(angle) + second * math.sin(angle)
        line = []
        for j in range(across):
            t = j / (across - 1) * 2 - 1
            start = center + axis * t * width / 2
            hit = on.ray_cast(start, way, reach)[0] if inside else on.ray_cast(start + way * reach, -way, reach)[0]
            line.append(((hit - start).dot(way) if hit else 0.03, start, t))
        rows.append((way, line))
    if even:
        far = np.array([[value for value, *_ in line] for _, line in rows])
        raw = far
        for _ in range(even):
            wide = np.pad(far, ((1, 1), (0, 0)), "wrap" if part is None else "edge")
            wide = np.pad((wide[:-2] + 2 * far + wide[2:]) / 4, ((0, 0), (1, 1)), "edge")
            far = np.maximum((wide[:, :-2] + 2 * wide[:, 1:-1] + wide[:, 2:]) / 4, raw - 0.003)
        rows = [(way, [(float(value), *rest) for value, (_, *rest) in zip(values, line)]) for values, (way, line) in zip(far, rows)]
    result = []
    for i, (way, line) in enumerate(rows):
        points = []
        for j, (_, start, t) in enumerate(line):
            near = [rows[(i + step) % count if part is None else min(max(i + step, 0), count - 1)][1][j][0] for step in (-1, 0, 1)]
            radius = max(near[1] - 0.001, (near[0] + 2 * near[1] + near[2]) / 4)
            end = 1.0 if part is None else math.sin(math.pi * min(max(i / (count - 1), 0.12), 0.88)) ** 0.5
            wave = folds * wrinkle(t * width / 2, way.x, way.y, 3.3)
            points.append(start + way * (radius + thickness + bulge * (1 - t * t) * end + wave))
        result.append(points)
        normals.append([way] * across)
    length = sum((a[0] - b[0]).length for a, b in zip(result, result[1:]))
    return _strip(result, normals, thickness, width, length, material, part is None, name, sink)


def pad(center, size, material, turn=(0, 0, 0), bevel=0.008, segments=2, taper=0.0):
    """Block with stitches along its edges: pouch, flap, buckle, box. taper: how much smaller it is at the bottom."""
    item = box((0, 0, 0), size, material, min(bevel, min(size) * 0.45), segments=segments)
    mesh = item.data
    cloth, edge = mesh.uv_layers.new(name="cloth"), mesh.uv_layers.new(name="edge")
    for face in mesh.polygons:
        away = max(range(3), key=lambda k: abs(face.normal[k]))
        a, b = [k for k in range(3) if k != away]
        for index in face.loop_indices:
            point = mesh.vertices[mesh.loops[index].vertex_index].co
            cloth.data[index].uv = (point[a], point[b])
            edge.data[index].uv = (size[a] / 2, size[b] / 2)
    for vertex in mesh.vertices:
        less = 1 - taper * (0.5 - vertex.co.z / size[2])
        vertex.co.x *= less
        vertex.co.y *= less
    mesh.transform(Matrix.Translation(center) @ Euler([math.radians(v) for v in turn]).to_matrix().to_4x4())
    return item


# ---------- Surface ----------

def cloth(name, color, roughness=0.92, folds=0.0022, weave=0.00035, stitches=0.0, wear=0.3, faded=(1.45, 1.4, 1.32), dirt=0.3, mud=0.0, rib=0.0, metallic=0.0, cut=False,
          twill=0.0, crumple=0.0, grain=0.0, tack=0.0, check=0.0, knees=0.0, panel=None, picture=None):
    """Cloth, leather or canvas for the bake. Lengths in meters.

    folds: height of the fine wrinkles, weave: height of the threads, stitches: how bright the thread of the seams is,
    dirt: stains, mud: dried mud that comes from below, rib: distance of knitted lines.
    cut: for garments from garments.py, which know the distance to their seams.
    twill: distance of the slanted threads one can see, crumple: height of hard creases as in cloth that was folded away,
    grain: height of the grain of leather, tack: distance of the bars that hold a webbing strap down, check: strength of woven lines,
    knees: dust on the knees, panel: (color, roughness) of the parts where the points have the value "panel",
    picture: image over the whole piece, for patches.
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

    def between(value, low, high):
        """0 below low, 1 above high."""
        item = nodes.new("ShaderNodeMapRange")
        item.interpolation_type = "SMOOTHSTEP"
        links.new(value, item.inputs["Value"])
        turned = low > high
        item.inputs["From Min"].default_value, item.inputs["From Max"].default_value = (high, low) if turned else (low, high)
        item.inputs["To Min"].default_value, item.inputs["To Max"].default_value = (1, 0) if turned else (0, 1)
        return item.outputs["Result"]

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

    def spots(vector, scale, detail=3.0, rough=0.55, bent=0.0):
        item = nodes.new("ShaderNodeTexNoise")
        for key, value in (("Scale", scale), ("Detail", detail), ("Roughness", rough), ("Distortion", bent)):
            item.inputs[key].default_value = value
        links.new(vector, item.inputs["Vector"])
        return item.outputs[0]

    def split(layer):
        source = nodes.new("ShaderNodeUVMap")
        source.uv_map = layer
        item = nodes.new("ShaderNodeSeparateXYZ")
        links.new(source.outputs[0], item.inputs[0])
        return item.outputs[0], item.outputs[1]

    place = nodes.new("ShaderNodeTexCoord").outputs["Object"]
    height_above = nodes.new("ShaderNodeSeparateXYZ")
    links.new(place, height_above.inputs[0])

    def value_of(name):
        item = nodes.new("ShaderNodeAttribute")
        item.attribute_name = name
        return item.outputs["Fac"]

    crease = value_of("crease")
    if cut:
        x, y = calc("ADD", height_above.outputs[0], calc("MULTIPLY", height_above.outputs[1], 0.7)), value_of("along")
        to_x, to_y = calc("MINIMUM", calc("MINIMUM", calc("ABSOLUTE", value_of("seam")), calc("ABSOLUTE", value_of("seam2"))), calc("ABSOLUTE", value_of("seam3"))), value_of("hem")
    else:
        x, y = split("cloth")
        half_x, half_y = split("edge")
        to_x, to_y = calc("SUBTRACT", half_x, calc("ABSOLUTE", x)), calc("SUBTRACT", half_y, calc("ABSOLUTE", y))

    # Wrinkles across the limb, on both sides of the body different ones.
    flat = nodes.new("ShaderNodeCombineXYZ")
    links.new(calc("MULTIPLY", x, 9.0), flat.inputs[0])
    links.new(calc("MULTIPLY", y, 30.0), flat.inputs[1])
    links.new(calc("MULTIPLY", height_above.outputs[0], 1.5), flat.inputs[2])
    lines = calc("SUBTRACT", 1.0, calc("MULTIPLY", calc("ABSOLUTE", calc("SUBTRACT", spots(flat.outputs[0], 1.0, 2.0, 0.5, 0.9), 0.5)), 5.0))
    soft = spots(place, 26.0, 3.0)
    fold = calc("MULTIPLY", calc("ADD", calc("MULTIPLY", lines, 0.6), soft), calc("ADD", calc("MULTIPLY", crease, 0.95), 0.08))
    height = calc("MULTIPLY", fold, folds)
    height = calc("ADD", height, calc("MULTIPLY", spots(place, 650.0, 2.0), weave))
    threads = None
    if twill:
        # Slanted threads, a little uneven, and thicker ones between them
        slant = calc("MULTIPLY", calc("ADD", x, y), 2 * math.pi / twill)
        threads = calc("MULTIPLY", calc("ADD", calc("SINE", calc("ADD", slant, calc("MULTIPLY", spots(place, 90.0, 2.0), 3.0))), 1.0), calc("MULTIPLY_ADD", spots(place, 300.0, 2.0), 0.7, 0.15))
        height = calc("ADD", height, calc("MULTIPLY", threads, twill * 0.055))
    pressed = None
    if crumple:
        def creased(scale, width):
            """Net of sharp lines. The place is bent, so that no line is straight for long."""
            cells, bent, push = nodes.new("ShaderNodeTexVoronoi"), nodes.new("ShaderNodeVectorMath"), nodes.new("ShaderNodeTexNoise")
            cells.feature = "DISTANCE_TO_EDGE"
            cells.inputs["Scale"].default_value, push.inputs["Scale"].default_value = scale, scale * 0.55
            links.new(place, push.inputs["Vector"])
            bent.operation = "MULTIPLY_ADD"
            links.new(push.outputs["Color"], bent.inputs[0])
            bent.inputs[1].default_value = (1.1 / scale,) * 3
            links.new(place, bent.inputs[2])
            links.new(bent.outputs[0], cells.inputs["Vector"])
            return between(cells.outputs["Distance"], width, 0.0)
        pressed = calc("MULTIPLY", calc("ADD", calc("MULTIPLY", creased(17.0, 0.16), 0.75), calc("MULTIPLY", creased(38.0, 0.2), 0.4)), calc("MULTIPLY", between(spots(place, 12.0, 2.0), 0.38, 0.62), calc("ADD", calc("MULTIPLY", crease, 0.75), 0.3)))
        height = calc("ADD", height, calc("MULTIPLY", pressed, crumple))
    if grain:
        skin_ = nodes.new("ShaderNodeTexVoronoi")
        skin_.inputs["Scale"].default_value = 420.0
        links.new(place, skin_.inputs["Vector"])
        height = calc("SUBTRACT", height, calc("MULTIPLY", between(skin_.outputs["Distance"], 0.25, 0.75), grain))
    if tack:
        # Every loop of the webbing is sewn down on both sides, between the bars it stands off a little.
        far = calc("ABSOLUTE", calc("SUBTRACT", calc("FRACT", calc("ADD", calc("DIVIDE", y, tack), 0.5)), 0.5))
        height = calc("ADD", height, calc("MULTIPLY", between(far, 0.03, 0.16), 0.0022))
        height = calc("ADD", height, calc("MULTIPLY", calc("SINE", calc("MULTIPLY", x, 2 * math.pi / 0.0034)), 0.00022))
    if rib:
        height = calc("ADD", height, calc("MULTIPLY", calc("MULTIPLY", calc("SINE", calc("MULTIPLY", x, 2 * math.pi / rib)), rib * 0.11), calc("MINIMUM", calc("MULTIPLY", crease, 4.0), 1.0)))

    # Seam: a groove, next to it the cloth is double and held by a row of stitches.
    distance = calc("MINIMUM", to_x, to_y)
    along = calc("ADD", calc("MULTIPLY", y, calc("LESS_THAN", to_x, to_y)), calc("MULTIPLY", x, calc("GREATER_THAN", to_x, to_y)))
    height = calc("SUBTRACT", height, calc("MULTIPLY", between(distance, 0.0032, 0.0008), 0.0014))
    height = calc("ADD", height, calc("MULTIPLY", between(distance, 0.0105, 0.0085), 0.0007))
    # The thread pulls the cloth together, small waves run away from every seam.
    pucker = nodes.new("ShaderNodeCombineXYZ")
    links.new(calc("MULTIPLY", along, 95.0), pucker.inputs[0])
    links.new(calc("MULTIPLY", distance, 22.0), pucker.inputs[1])
    waves = calc("MULTIPLY", spots(pucker.outputs[0], 1.0, 1.0), between(distance, 0.024, 0.004))
    height = calc("ADD", height, calc("MULTIPLY", waves, min(folds, 0.0024) * 0.9))
    thread = calc("MULTIPLY", between(calc("ABSOLUTE", calc("SUBTRACT", distance, 0.0066)), 0.0013, 0.0006), between(calc("SINE", calc("MULTIPLY", along, 2 * math.pi / 0.0085)), -0.35, 0.1))
    height = calc("SUBTRACT", height, calc("MULTIPLY", thread, 0.0005))

    large = spots(place, 7.0, 5.0, 0.62)
    dark, light = tuple(v * 0.66 for v in color), tuple(v * w for v, w in zip(color, faded))
    final = blend(tuple(color), dark, calc("MULTIPLY", between(large, 0.42, 0.68), 0.6))
    # Cloth fades where it sticks out and stays dark in the folds.
    final = blend(final, light, calc("MULTIPLY", calc("MULTIPLY", between(calc("ADD", calc("MULTIPLY", lines, 0.5), soft), 0.62, 1.05), calc("ADD", crease, 0.12)), min(1.0, 0.25 + wear)))
    # Valleys of the folds hold dust and get less light, sharp creases and seams rub through first.
    final = blend(final, tuple(v * 0.5 for v in color), calc("MULTIPLY", between(lines, 0.35, -0.25), calc("MULTIPLY", crease, 0.55 if folds > 0.0008 else 0.0)))
    if threads is not None:
        final = blend(final, tuple(v * 0.72 for v in color), calc("MULTIPLY", calc("SUBTRACT", 1.0, threads), 0.42))
    if pressed is not None:
        final = blend(final, light, calc("MULTIPLY", pressed, 0.25 + wear * 0.6))
    final = blend(final, light, calc("MULTIPLY", calc("MULTIPLY", waves, between(distance, 0.014, 0.004)), 0.35 + wear * 0.8))
    if check:
        woven = calc("MAXIMUM", between(calc("ABSOLUTE", calc("SUBTRACT", calc("FRACT", calc("DIVIDE", x, 0.021)), 0.5)), 0.13, 0.09), between(calc("ABSOLUTE", calc("SUBTRACT", calc("FRACT", calc("DIVIDE", y, 0.021)), 0.5)), 0.13, 0.09))
        final = blend(final, tuple(v * 0.42 for v in color), calc("MULTIPLY", woven, check))
    normal = nodes.new("ShaderNodeNewGeometry").outputs["Normal"]
    rounded = nodes.new("ShaderNodeBevel")
    rounded.samples = 6
    rounded.inputs["Radius"].default_value = 0.0035
    dot = nodes.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    links.new(rounded.outputs[0], dot.inputs[0])
    links.new(normal, dot.inputs[1])
    worn = calc("MULTIPLY", calc("MULTIPLY", calc("SUBTRACT", 1.0, dot.outputs["Value"]), 8.0), calc("MULTIPLY_ADD", spots(place, 120.0, 4.0, 0.7), 2.4, -0.6))
    worn = calc("MULTIPLY", calc("MINIMUM", calc("MAXIMUM", worn, 0.0), 1.0), wear)
    final = blend(final, tuple(min(1.0, v * 1.8 + 0.012) for v in light), worn)
    if stitches:
        final = blend(final, tuple(min(1.0, v * 2.0 + 0.03) for v in color), calc("MULTIPLY", thread, stitches))
    stains = calc("MULTIPLY", between(spots(place, 15.0, 6.0, 0.66, 0.6), 0.56, 0.72), dirt)
    final = blend(final, tuple(0.4 * v + 0.012 * w for v, w in zip(color, (1.0, 0.82, 0.6))), stains)
    if cut and folds > 0.0008:
        # Real folds: the sun and the hands reach the ridges, dust and shade stay between them.
        relief = value_of("relief")
        final = blend(final, light, calc("MULTIPLY", between(calc("MULTIPLY_ADD", calc("SUBTRACT", soft, 0.5), 0.8, relief), 0.12, 0.85), 0.45 + wear * 0.4))
        final = blend(final, tuple(v * 0.42 for v in color), calc("MULTIPLY", between(relief, -0.12, -0.8), 0.75))
        # Borders that hands and boots touch all day
        final = blend(final, tuple(0.45 * v + 0.006 for v in color), calc("MULTIPLY", between(to_y, 0.04, 0.002), calc("MULTIPLY_ADD", large, 0.7, 0.1)))
    if knees:
        sides_ = nodes.new("ShaderNodeSeparateXYZ")
        links.new(normal, sides_.inputs[0])
        kneel = calc("MULTIPLY", between(calc("ABSOLUTE", calc("SUBTRACT", height_above.outputs[2], 0.5)), 0.12, 0.03), between(sides_.outputs[1], 0.1, 0.7))
        final = blend(final, (0.2, 0.155, 0.105), calc("MULTIPLY", calc("MULTIPLY", kneel, between(spots(place, 24.0, 6.0, 0.7), 0.36, 0.62)), knees))
    if mud:
        level = calc("ADD", height_above.outputs[2], calc("MULTIPLY", calc("SUBTRACT", spots(place, 11.0, 6.0, 0.7), 0.5), 0.9))
        final = blend(final, (0.17, 0.125, 0.08), calc("MULTIPLY", between(level, 0.46, 0.0), mud))
    corner, wide = nodes.new("ShaderNodeAmbientOcclusion"), nodes.new("ShaderNodeAmbientOcclusion")
    corner.samples = wide.samples = 10
    corner.inputs["Distance"].default_value, wide.inputs["Distance"].default_value = 0.012, 0.05
    grime = calc("MULTIPLY", between(corner.outputs["AO"], 0.85, 0.25), calc("MULTIPLY_ADD", large, 0.8, 0.2))
    final = blend(final, tuple(0.3 * v + 0.004 for v in color), grime)

    rough = calc("ADD", calc("MULTIPLY_ADD", large, 0.16, roughness - 0.08), calc("SUBTRACT", calc("MULTIPLY", stains, 0.1), calc("MULTIPLY", worn, 0.12)))
    if panel:
        patch = value_of("panel")
        worn_panel = blend(panel[0], tuple(min(1.0, v * 1.6 + 0.008) for v in panel[0]), calc("MULTIPLY", between(calc("ADD", soft, calc("MULTIPLY", large, 0.5)), 0.7, 1.05), 0.5))
        final = blend(final, blend(worn_panel, tuple(v * 0.35 for v in panel[0]), grime), between(patch, 0.35, 0.65))
        rough = calc("ADD", rough, calc("MULTIPLY", patch, panel[1] - roughness))
    if picture is not None:
        # The piece knows its size, so the picture fills it.
        flat_ = nodes.new("ShaderNodeCombineXYZ")
        links.new(calc("SUBTRACT", 0.5, calc("DIVIDE", y, calc("MULTIPLY", half_y, 2.0))), flat_.inputs[0])
        links.new(calc("ADD", 0.5, calc("DIVIDE", x, calc("MULTIPLY", half_x, 2.0))), flat_.inputs[1])
        shown = nodes.new("ShaderNodeTexImage")
        shown.image, shown.extension = picture, "EXTEND"
        links.new(flat_.outputs[0], shown.inputs["Vector"])
        final = blend(shown.outputs["Color"], tuple(0.4 * v for v in color), calc("MULTIPLY", calc("MAXIMUM", stains, grime), 0.8))
    rough = calc("MINIMUM", calc("MAXIMUM", rough, 0.05), 1.0)
    orm = nodes.new("ShaderNodeCombineColor")
    links.new(calc("POWER", wide.outputs["AO"], 1.15), orm.inputs[0])
    links.new(rough, orm.inputs[1])
    orm.inputs[2].default_value = metallic
    return finish(material, final, orm, height)


def finish(material, final, orm, height):
    """The nodes the bake looks for."""
    nodes, links = material.node_tree.nodes, material.node_tree.links
    emission, diffuse = nodes.new("ShaderNodeEmission"), nodes.new("ShaderNodeBsdfDiffuse")
    bumps = nodes.new("ShaderNodeBump")
    bumps.inputs["Strength"].default_value, bumps.inputs["Distance"].default_value = 1.0, 1.0
    if height is not None:
        links.new(height, bumps.inputs["Height"])
    links.new(bumps.outputs[0], diffuse.inputs["Normal"])
    output, image = nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeTexImage")
    nodes.active = image
    material.node_tree["parts"] = [final.node.name, orm.name, emission.name, diffuse.name, output.name, image.name]
    return material
