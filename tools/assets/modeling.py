"""Shared helpers for the Blender scripts: simple shapes, procedural surfaces, baking and export.

In Blender the weapons point to +Y and up is +Z. The glTF export turns that into -Z and +Y.
"""
import math
import os

import bpy  # isort: skip  (makes the other modules available)
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 12
    scene.view_settings.view_transform = "Standard"


def _object(name, mesh, material):
    item = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(item)
    if material:
        mesh.materials.append(material)
    return item


def _finish(bm, name, material, bevel, segments):
    if bevel > 0:
        edges = [edge for edge in bm.edges if len(edge.link_faces) == 2 and edge.calc_face_angle(0) > math.radians(28)]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=segments, profile=0.5, affect="EDGES", clamp_overlap=True)
    outwards(bm)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return _object(name, mesh, material)


def outwards(bm):
    """All faces of a closed shape look outwards. Blender alone gets some hollow parts such as barrels wrong."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bm.calc_volume(signed=True) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)


def _round_corners(points, radius, segments):
    """Replaces every corner of an outline by a small curve."""
    result = []
    count = len(points)
    for i, point in enumerate(points):
        here = Vector(point)
        before, after = Vector(points[i - 1]) - here, Vector(points[(i + 1) % count]) - here
        cut = min(radius, before.length * 0.42, after.length * 0.42)
        start, end = here + before.normalized() * cut, here + after.normalized() * cut
        for step in range(segments + 1):
            t = step / segments
            result.append(start.lerp(here, t).lerp(here.lerp(end, t), t))
    return result


def _shrink(points, distance):
    """Moves all sides of an outline inwards by the same distance."""
    points = [Vector(p) for p in points]
    count = len(points)
    area = sum(points[i].cross(points[(i + 1) % count]) for i in range(count))
    side = 1 if area > 0 else -1
    result = []
    for i, point in enumerate(points):
        a, b = (point - points[i - 1]).normalized(), (points[(i + 1) % count] - point).normalized()
        a, b = Vector((-a.y, a.x)) * side, Vector((-b.y, b.x)) * side
        result.append(point + (a + b) / max(1 + a.dot(b), 0.35) * distance)
    return result


def plate(points, width, material, bevel=0.002, segments=2, x=0.0):
    """Side view (y, z) with a thickness along x. All edges are rounded."""
    corner, steps = bevel * 1.6, 3 if bevel > 0.0025 else 2
    bevel = min(bevel, width * 0.48)
    rings = []
    for step in range(segments + 1):
        angle = math.pi / 2 * step / segments
        rings.append((width / 2 - bevel * (1 - math.sin(angle)), _round_corners(_shrink(points, bevel * (1 - math.cos(angle))), corner, steps)))
    bm = bmesh.new()
    loops = [[bm.verts.new((x - w, *p)) for p in ring_] for w, ring_ in reversed(rings)]
    loops += [[bm.verts.new((x + w, *p)) for p in ring_] for w, ring_ in rings]
    for a, b in zip(loops, loops[1:]):
        for i in range(len(loops[0])):
            j = (i + 1) % len(loops[0])
            bm.faces.new((a[i], b[i], b[j], a[j]))
    bm.faces.new(loops[0])
    bm.faces.new(loops[-1])
    return _finish(bm, "plate", material, 0, 0)


def box(center, size, material, bevel=0.002, tilt=0.0, segments=2):
    """tilt is a rotation around the x axis in degrees."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, verts=bm.verts, vec=size)
    item = _finish(bm, "box", material, bevel, segments)
    item.data.transform(Matrix.Translation(center) @ Matrix.Rotation(math.radians(tilt), 4, "X"))
    return item


def tube(y0, y1, radius, z, material, x=0.0, end_radius=None, hole=0.0, sides=32, bevel=0.001):
    """Round part along the barrel direction, optionally with an opening at the front."""
    return lathe([(y0, radius), (y1, end_radius if end_radius is not None else radius)], z, material, x, hole, sides, bevel)


def lathe(profile, z, material, x=0.0, hole=0.0, sides=32, bevel=0.0):
    """Turned part: profile is a list of (y, radius)."""
    profile = list(profile)
    if bevel > 0:
        (first, r0), (last, r1) = profile[0], profile[-1]
        profile = [(first, r0 - bevel), (first + bevel, r0), *profile[1:-1], (last - bevel, r1), (last, r1 - bevel)]
    if hole > 0:
        last = profile[-1][0]
        profile += [(last, hole), (last - 0.03, hole)]
    bm = bmesh.new()
    rings = [[bm.verts.new((x + r * math.cos(a), y, z + r * math.sin(a)))
              for a in (2 * math.pi * i / sides for i in range(sides))] for y, r in profile]
    for a, b in zip(rings, rings[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    return _finish(bm, "lathe", material, 0, 0)


def peg(center, radius, length, material, axis="X", sides=20, bevel=0.0008):
    item = lathe([(-length / 2, radius), (length / 2, radius)], 0, material, sides=sides, bevel=bevel)
    turn = Matrix.Rotation(math.radians(90), 4, "Z") if axis == "X" else Matrix.Rotation(math.radians(90), 4, "X") if axis == "Z" else Matrix()
    item.data.transform(Matrix.Translation(center) @ turn)
    return item


def rail(y0, y1, z, material, width=0.021):
    """Mounting rail with teeth."""
    parts = [box((0, (y0 + y1) / 2, z + 0.002), (width * 0.75, y1 - y0, 0.004), material, 0.0005)]
    count = int((y1 - y0) / 0.01)
    for i in range(count):
        parts.append(box((0, y0 + (i + 0.5) * (y1 - y0) / count, z + 0.0055), (width, 0.0055, 0.0045), material, 0.0008, segments=1))
    return parts


def ring(center, outer, inner, length, material, sides=40):
    """Open tube such as a sight housing."""
    bm = bmesh.new()
    circles = []
    for y, r in ((-0.5, inner), (-0.5, outer - 0.001), (-0.46, outer), (0.46, outer), (0.5, outer - 0.001), (0.5, inner)):
        circles.append([bm.verts.new((center[0] + r * math.cos(a), center[1] + y * length, center[2] + r * math.sin(a)))
                        for a in (2 * math.pi * i / sides for i in range(sides))])
    for a, b in zip(circles, circles[1:] + circles[:1]):
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((a[i], a[j], b[j], b[i]))
    return _finish(bm, "ring", material, 0, 0)


def trigger(y, z, metal, guard, width=0.006):
    """Trigger and the bow around it. y is the rear end of the opening."""
    parts = [plate([(y + 0.014, z), (y + 0.021, z), (y + 0.018, z - 0.012), (y + 0.022, z - 0.024), (y + 0.018, z - 0.025), (y + 0.012, z - 0.012)],
                   width, metal, 0.001)]
    # One closed bow, so that there are no gaps between straight pieces.
    outer, inner = [], []
    for i in range(15):
        a = math.pi * i / 14
        for points, wide, deep in ((outer, 0.0275, 0.033), (inner, 0.0237, 0.0292)):
            c, s = math.cos(a), math.sin(a)
            points.append((y + 0.0275 + wide * math.copysign(abs(c) ** 0.55, c), z - deep * abs(s) ** 0.6))
    parts.append(plate(outer + inner[::-1], 0.011, guard, 0.0008, 1))
    return parts


def screw(center, radius, material, slot_material, turn=0.5):
    """Head of a screw on the side of the weapon. It looks away from the middle."""
    x, y, z = center
    side = math.copysign(1, x)
    head = peg((x, y, z), radius, 0.0022, material, sides=20, bevel=0.0005)
    cut = box((0, 0, 0), (0.0008, radius * 1.7, radius * 0.32), slot_material, 0.0001, 0, 1)
    cut.data.transform(Matrix.Translation((x + side * 0.0009, y, z)) @ Matrix.Rotation(turn, 4, "X"))
    return [head, cut]


def pins(places, x, radius, material, slot_material):
    """The same screws on both sides."""
    return [screw((side * x, y, z), radius, material, slot_material, 0.4 + 7.1 * y + side) for y, z in places for side in (-1, 1)]


def seam(y0, z0, y1, z1, x, material, width=0.0009):
    """Fine gap between two parts, on both sides."""
    length = math.hypot(y1 - y0, z1 - z0)
    parts = []
    for side in (-1, 1):
        line = box((0, 0, 0), (0.0006, length, width), material, 0.0, 0, 1)
        line.data.transform(Matrix.Translation((side * x, (y0 + y1) / 2, (z0 + z1) / 2)) @ Matrix.Rotation(math.atan2(z1 - z0, y1 - y0), 4, "X"))
        parts.append(line)
    return parts


def port(y0, y1, z0, z1, x, frame, dark, bolt):
    """Opening for the empty cases: dark, with a frame, and the bolt can be seen inside."""
    y, z, length, height = (y0 + y1) / 2, (z0 + z1) / 2, y1 - y0, z1 - z0
    edge = 0.0022
    return [
        box((x, y, z), (0.0012, length, height), dark, 0.0002, 0, 1), box((x + 0.0004, y0 + length * 0.36, z - height * 0.04), (0.0018, length * 0.66, height * 0.62), bolt, 0.0006),
        box((x + 0.0008, y, z1 + edge / 2), (0.003, length + 2 * edge, edge), frame, 0.0007), box((x + 0.0008, y, z0 - edge / 2), (0.003, length + 2 * edge, edge), frame, 0.0007),
        box((x + 0.0008, y0 - edge / 2, z), (0.003, edge, height), frame, 0.0007), box((x + 0.0008, y1 + edge / 2, z), (0.003, edge, height), frame, 0.0007),
    ]


def marking(text, y, z, size, x, material):
    """Engraved number on the left side."""
    curve = bpy.data.curves.new("marking", "FONT")
    curve.body, curve.size, curve.extrude, curve.align_x, curve.align_y = text, size, 0.0002, "CENTER", "CENTER"
    curve.resolution_u = 2
    item = bpy.data.objects.new("marking", curve)
    bpy.context.scene.collection.objects.link(item)
    mesh = bpy.data.meshes.new_from_object(item)
    bpy.data.objects.remove(item)
    # Upright and readable for somebody who looks at the left side.
    mesh.transform(Matrix.Translation((-x, y, z)) @ Matrix.Rotation(math.radians(-90), 4, "Z") @ Matrix.Rotation(math.radians(90), 4, "X"))
    return _object("marking", mesh, material)


def loop(y, z, material, radius=0.009):
    """Eye for a sling below the weapon."""
    item = ring((0, 0, 0), radius, radius - 0.0024, 0.003, material, 24)
    item.data.transform(Matrix.Translation((0, y, z)) @ Matrix.Rotation(math.radians(90), 4, "Z"))
    return item


# ---------- Surfaces ----------

# Photographs that replace the calculated colors of surfaces: name of the surface: (picture, width of it in meters, boards in it or None,
# relief in meters). use_photos() fills it. Boards lie across the picture, every part of a model gets one of them for itself.
PHOTOS = {}
_WOOD = ("raw_plank_wall", 1.87, 19, 0.0012)
_KINDS = {
    "wood": _WOOD, "pine": _WOOD, "sacking": ("hessian_230", 0.27, None, 0.0016), "canvas": ("rough_linen", 0.4, None, 0.0006), "cream": ("rough_linen", 0.4, None, 0.0006),
    "straps": ("rough_linen", 0.3, None, 0.0006), "fabric": ("rough_linen", 0.3, None, 0.0006),
    "towel_a": ("terry_cloth", 0.37, None, 0.0012), "towel_b": ("terry_cloth", 0.37, None, 0.0012), "towel_c": ("terry_cloth", 0.37, None, 0.0012),
}


def use_photos(folder):
    """folder has the pictures of Poly Haven (CC0) as polyhaven-<name>-diffuse.jpg."""
    PHOTOS.update({name: (os.path.join(folder, f"polyhaven-{values[0]}-diffuse.jpg"), *values[1:]) for name, values in _KINDS.items()})


def _tinted(path, color):
    """The photograph with the given average color, and its brightness as relief."""
    source = bpy.data.images.load(path)
    if max(source.size) > 2048:
        source.scale(2048, 2048)
    pixels = np.empty(len(source.pixels), "f4")
    source.pixels.foreach_get(pixels)
    pixels = pixels.reshape(-1, 4)
    # As it comes from the file, so it has to be made linear first.
    light = np.where(pixels[:, :3] <= 0.04045, pixels[:, :3] / 12.92, ((pixels[:, :3] + 0.055) / 1.055) ** 2.4)
    grey = light @ np.array((0.2126, 0.7152, 0.0722), "f4")
    # Some of the own colors stay, so old boards are grey between brown ones.
    light = grey[:, None] / grey.mean() * (1 - 0.6) + light / light.mean(0) * 0.6
    result = bpy.data.images.new("photo", *source.size, float_buffer=True)
    result.colorspace_settings.name = "Non-Color"
    result.pixels.foreach_set(np.column_stack([light * np.array(color, "f4"), np.clip(grey / grey.mean() * 0.5, 0, 1)]).astype("f4").ravel())
    result.alpha_mode = "CHANNEL_PACKED"
    bpy.data.images.remove(source)
    return result


def _lay_photos(parts):
    """Second texture coordinates in meters: along the longest side of every part, and at another place of the picture for each."""
    rng = np.random.default_rng(len(parts))
    for part in parts:
        mesh = part.data
        if not mesh.uv_layers:
            mesh.uv_layers.new(name="UVMap")
        kinds = [PHOTOS.get(slot.material.get("sockets")) if slot.material else None for slot in part.material_slots]
        photo = next((kind for kind in kinds if kind), None)
        layer = mesh.uv_layers.new(name="photo", do_init=False)
        mesh.uv_layers.active_index = 0
        if photo is None or not len(mesh.vertices):
            continue
        _, wide, boards, _ = photo
        corners = np.array([part.matrix_world @ vertex.co for vertex in mesh.vertices])
        low, high = corners.min(0), corners.max(0)
        size, middle = high - low, (low + high) / 2
        long_first = np.argsort(-size)
        zoom, shift = 1.0, rng.uniform(0, 1, 2)
        if boards:
            row = wide / boards
            zoom = max(1.0, size[long_first[1]] / row) if size[long_first[1]] < 0.32 else 1.0
            # The seams of the picture lie between its boards, the middle of this part on the middle of one of them.
            shift[1] = 1 - (25.5 / 500 + rng.integers(0, boards) / boards)
        values = np.zeros((len(mesh.loops), 2), "f4")
        for face in mesh.polygons:
            across = int(np.argmax(np.abs(face.normal)))
            u, v = (axis for axis in long_first if axis != across)
            for loop in face.loop_indices:
                place = (corners[mesh.loops[loop].vertex_index] - middle) / (wide * zoom)
                values[loop] = place[u] + shift[0], place[v] + shift[1]
        layer.data.foreach_set("uv", values.ravel())


# Drawings of etch.py for the weapon that is built now: view: (picture, y0, y1, low, high, near, far).
ETCHED = {}


def use_etching(etching):
    """The surfaces that are made afterwards carry these fine details. None ends it."""
    ETCHED.clear()
    for side in etching.sides() if etching else ():
        drawn = np.asarray(side.picture(), "f4")[::-1] / 255
        picture = bpy.data.images.new(f"etched_{side.view}", drawn.shape[1], drawn.shape[0], is_data=True)
        picture.alpha_mode = "CHANNEL_PACKED"
        picture.pixels.foreach_set(drawn.ravel())
        picture.pack()
        colors = None
        if side.tint:
            drawn = np.asarray(side.tint, "f4")[::-1] / 255
            colors = bpy.data.images.new(f"tint_{side.view}", drawn.shape[1], drawn.shape[0], is_data=True)
            colors.alpha_mode = "CHANNEL_PACKED"
            colors.pixels.foreach_set(drawn.ravel())
            colors.pack()
        ETCHED[side.view] = (picture, side.y0, side.y1, side.low, side.high, side.near, side.far, colors)


def surface(name, color, roughness, metallic, wear=0.0, wear_color=(0.5, 0.5, 0.5), grain=None, bump=0.0, bump_scale=600.0, pattern=None, rounding=0.0, touch=0.0, dusty=1.0):
    """Material whose values are read by the bake: base color with dirt, brighter worn edges, fine structure.

    grain is (second color, scale, stretch) for wood. pattern "checker" cuts small diamonds of the size 1 / bump_scale, "brushed" draws fine lines along the weapon,
    "rings" makes yearly rings and pores of wood. rounding softens all hard edges in the normal picture by this radius.
    touch is how much hands have polished the places given to touched().
    """
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()

    def node(kind, **inputs):
        item = nodes.new(kind)
        for key, value in inputs.items():
            item.inputs[key.replace("_", " ")].default_value = value
        return item

    def math_node(operation, a, b=None, c=None):
        item = nodes.new("ShaderNodeMath")
        item.operation = operation
        for index, value in enumerate((a, b, c)):
            if value is None:
                continue
            if isinstance(value, (int, float)):
                item.inputs[index].default_value = value
            else:
                links.new(value, item.inputs[index])
        return item.outputs[0]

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

    position = nodes.new("ShaderNodeTexCoord").outputs["Object"]
    large = node("ShaderNodeTexNoise", Scale=22.0, Detail=6.0, Roughness=0.6)
    fine = node("ShaderNodeTexNoise", Scale=bump_scale, Detail=3.0)
    links.new(position, large.inputs["Vector"])
    links.new(position, fine.inputs["Vector"])
    base = tuple(color)
    height = fine.outputs[0]
    etched = None
    if ETCHED:
        place, facing = nodes.new("ShaderNodeSeparateXYZ"), nodes.new("ShaderNodeSeparateXYZ")
        links.new(position, place.inputs[0])
        links.new(nodes.new("ShaderNodeNewGeometry").outputs["Normal"], facing.inputs[0])
        # Everywhere else: level, no paint, not scratched
        etched, sunk = (128 / 255, 0.0, 0.0), 0.0
        tints = []
        for view, (picture, y0, y1, low, high, near, far, colors) in ETCHED.items():
            along = math_node("DIVIDE", math_node("SUBTRACT", y1, place.outputs[1]) if view == "left" else math_node("SUBTRACT", place.outputs[0 if view == "back" else 1], y0), y1 - y0)
            up = math_node("DIVIDE", math_node("SUBTRACT", high, place.outputs[0]) if view == "top" else math_node("SUBTRACT", place.outputs[2], low), high - low)
            flat = nodes.new("ShaderNodeCombineXYZ")
            links.new(along, flat.inputs[0])
            links.new(up, flat.inputs[1])
            drawing = nodes.new("ShaderNodeTexImage")
            drawing.image, drawing.extension = picture, "REPEAT"
            links.new(flat.outputs[0], drawing.inputs[0])
            channel, sign = {"left": (0, -1.0), "right": (0, 1.0), "top": (2, 1.0), "back": (1, -1.0)}[view]
            looks = math_node("GREATER_THAN", math_node("MULTIPLY", facing.outputs[channel], sign), 0.68)
            third = place.outputs[2] if view == "top" else math_node("MULTIPLY", place.outputs[1], -1.0) if view == "back" else math_node("ABSOLUTE", place.outputs[0])
            looks = math_node("MULTIPLY", looks, math_node("MULTIPLY", math_node("GREATER_THAN", third, near), math_node("LESS_THAN", third, far)))
            etched = blend(etched, drawing.outputs[0], looks)
            if colors:
                tint = nodes.new("ShaderNodeTexImage")
                tint.image = colors
                links.new(flat.outputs[0], tint.inputs[0])
                tints.append((tint.outputs[0], math_node("MULTIPLY", tint.outputs[1], looks)))
            sunk = math_node("ADD", sunk, math_node("MULTIPLY", drawing.outputs[1], looks))
        channels = nodes.new("ShaderNodeSeparateColor")
        links.new(etched, channels.inputs[0])
        etched = channels.outputs
    if grain and pattern in ("rings", "checker"):
        second, scale, stretch = grain
        mapping = nodes.new("ShaderNodeMapping")
        mapping.inputs["Scale"].default_value = (scale, scale * stretch, scale)
        links.new(position, mapping.inputs["Vector"])
        warp = node("ShaderNodeTexNoise", Scale=0.55, Detail=2.0, Roughness=0.5, Distortion=0.6)
        links.new(mapping.outputs[0], warp.inputs["Vector"])
        # Contour lines of a slow noise look like yearly rings that were cut lengthwise.
        lines = math_node("FRACT", math_node("MULTIPLY", warp.outputs[0], 13.0))
        lines = math_node("POWER", lines, 2.2)
        pores = nodes.new("ShaderNodeMapping")
        pores.inputs["Scale"].default_value = (scale * 26, scale * 0.9, scale * 26)
        links.new(position, pores.inputs["Vector"])
        pore = node("ShaderNodeTexNoise", Scale=1.0, Detail=3.0, Roughness=0.7)
        links.new(pores.outputs[0], pore.inputs["Vector"])
        pore = math_node("MULTIPLY", math_node("MAXIMUM", math_node("SUBTRACT", pore.outputs[0], 0.52), 0.0), 5.0)
        if etched:
            # Close to the eyes also the fine dark fibres between the rings
            fibres = nodes.new("ShaderNodeMapping")
            fibres.inputs["Scale"].default_value = (scale * 85, scale * 2.2, scale * 85)
            links.new(position, fibres.inputs["Vector"])
            fibre = node("ShaderNodeTexNoise", Scale=1.0, Detail=2.0, Roughness=0.6)
            links.new(fibres.outputs[0], fibre.inputs["Vector"])
            pore = math_node("ADD", pore, math_node("MULTIPLY", math_node("MAXIMUM", math_node("SUBTRACT", fibre.outputs[0], 0.5), 0.0), 4.0))
            lines = math_node("MULTIPLY", lines, 1.5)
        cloud = math_node("MULTIPLY_ADD", warp.outputs[0], 1.6, -0.45)
        base = blend(base, second, math_node("MINIMUM", math_node("MAXIMUM", math_node("ADD", math_node("ADD", math_node("MULTIPLY", lines, 0.5), math_node("MULTIPLY", pore, 0.45)), math_node("MULTIPLY", cloud, 0.45)), 0.0), 1.0))
        height = math_node("SUBTRACT", 1.0, math_node("ADD", math_node("MULTIPLY", pore, 0.7), math_node("MULTIPLY", lines, 0.15)))
    elif grain:
        second, scale, stretch = grain
        mapping = nodes.new("ShaderNodeMapping")
        mapping.inputs["Scale"].default_value = (scale, scale * stretch, scale)
        links.new(position, mapping.inputs["Vector"])
        rings = node("ShaderNodeTexNoise", Scale=1.0, Detail=8.0, Roughness=0.62, Distortion=1.4)
        links.new(mapping.outputs[0], rings.inputs["Vector"])
        contrast = math_node("SMOOTH_MIN", math_node("MULTIPLY_ADD", rings.outputs[0], 3.2, -1.1), 1.0, 0.1)
        base = blend(base, second, math_node("MAXIMUM", contrast, 0.0))
        height = rings.outputs[0]
    if name in PHOTOS:
        path, _, _, bump = PHOTOS[name]
        flat = nodes.new("ShaderNodeUVMap")
        flat.uv_map = "photo"
        photo = nodes.new("ShaderNodeTexImage")
        photo.image = _tinted(path, color)
        links.new(flat.outputs[0], photo.inputs[0])
        base, height = photo.outputs[0], photo.outputs[1]
    base = blend(base, tuple(v * 0.62 for v in color), math_node("MULTIPLY", math_node("SUBTRACT", large.outputs[0], 0.35), 0.9))

    if pattern == "checker":
        split = nodes.new("ShaderNodeSeparateXYZ")
        links.new(position, split.inputs[0])
        ways = []
        for sign in (1.0, -1.0):
            # Two sets of cuts across each other leave small pyramids.
            along = math_node("ADD", math_node("MULTIPLY", split.outputs[1], bump_scale * 0.5), math_node("MULTIPLY", math_node("ADD", split.outputs[0], split.outputs[2]), bump_scale * 0.87 * sign))
            ways.append(math_node("PINGPONG", along, 0.5))
        peak = math_node("MULTIPLY", math_node("MINIMUM", ways[0], ways[1]), 2.0)
        height = peak
        base = blend(tuple(v * 0.35 for v in color), base, math_node("MINIMUM", math_node("MULTIPLY_ADD", peak, 1.6, 0.25), 1.0))
    elif pattern == "brushed":
        mapping = nodes.new("ShaderNodeMapping")
        mapping.inputs["Scale"].default_value = (1600.0, 22.0, 1600.0)
        links.new(position, mapping.inputs["Vector"])
        lines = node("ShaderNodeTexNoise", Scale=1.0, Detail=2.0)
        links.new(mapping.outputs[0], lines.inputs["Vector"])
        height = lines.outputs[0]

    # Edges: compare the real normal with one that is rounded off.
    soft = nodes.new("ShaderNodeBevel")
    soft.samples = 16 if ETCHED else 8
    soft.inputs["Radius"].default_value = 0.001 if ETCHED else 0.0015
    normal = nodes.new("ShaderNodeNewGeometry").outputs["Normal"]
    dot = nodes.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    links.new(soft.outputs[0], dot.inputs[0])
    links.new(normal, dot.inputs[1])
    edge = math_node("SUBTRACT", 1.0, dot.outputs["Value"])
    scratch = node("ShaderNodeTexNoise", Scale=130.0, Detail=5.0, Roughness=0.7)
    links.new(position, scratch.inputs["Vector"])
    worn = math_node("MULTIPLY", edge, 22.0 if etched else 13.0)
    # Chipped, not blurred: bare metal shows in small spots with a clear border.
    worn = math_node("MULTIPLY", worn, math_node("MULTIPLY_ADD", scratch.outputs[0], 5.0, -1.7 if etched else -1.95))
    worn = math_node("MULTIPLY", math_node("MINIMUM", math_node("MAXIMUM", worn, 0.0), 1.0), wear)
    # Fine scratches along the weapon, only where it is touched and laid down often.
    lines = nodes.new("ShaderNodeMapping")
    lines.inputs["Scale"].default_value = (900.0, 26.0, 900.0)
    lines.inputs["Rotation"].default_value = (0.22, 0.0, 0.0)
    links.new(position, lines.inputs["Vector"])
    hair = node("ShaderNodeTexNoise", Scale=1.0, Detail=2.0)
    links.new(lines.outputs[0], hair.inputs["Vector"])
    hair = math_node("MULTIPLY", math_node("MAXIMUM", math_node("SUBTRACT", hair.outputs[0], 0.66), 0.0), 6.0)
    hair = math_node("MULTIPLY", hair, math_node("MAXIMUM", math_node("MULTIPLY_ADD", large.outputs[0], 3.0, -1.35), 0.0))
    worn = math_node("MINIMUM", math_node("ADD", worn, math_node("MULTIPLY", hair, wear * 0.55)), 1.0)
    if etched:
        worn = math_node("MINIMUM", math_node("ADD", worn, math_node("MULTIPLY", etched[2], min(1.0, wear * 1.3))), 1.0)
    final = blend(base, tuple(wear_color), worn)
    if etched and metallic > 0.2:
        # What is scratched deeply shines brighter than an edge that was rubbed bare slowly.
        final = blend(final, (0.62, 0.61, 0.59), math_node("MAXIMUM", math_node("MULTIPLY_ADD", etched[2], 2.2, -1.2), 0.0))
    if etched:
        # Letters filled with paint that has rubbed off here and there
        final = blend(final, (0.74, 0.74, 0.7), math_node("MULTIPLY", etched[1], math_node("MINIMUM", math_node("MAXIMUM", math_node("MULTIPLY_ADD", scratch.outputs[0], 4.0, -1.1), 0.0), 1.0)))

        for color_, strength in tints:
            final = blend(final, color_, strength)

    occlusion = nodes.new("ShaderNodeAmbientOcclusion")
    occlusion.samples = 12
    occlusion.inputs["Distance"].default_value = 0.03
    # Dust and old oil collect where nobody wipes.
    corner = nodes.new("ShaderNodeAmbientOcclusion")
    corner.samples = 12
    corner.inputs["Distance"].default_value = 0.006
    # In the close pictures only narrow corners are dirty: below the teeth of a rail it looked like creased leather.
    hidden = math_node("SUBTRACT", 0.66 if etched else 1.0, corner.outputs["AO"])
    dirt = math_node("MULTIPLY", math_node("MAXIMUM", hidden, 0.0), math_node("MULTIPLY_ADD", large.outputs[0], 1.5, 0.05))
    if etched:
        # Dirt and old oil stay in what is cut in.
        dirt = math_node("ADD", dirt, math_node("MULTIPLY", math_node("MULTIPLY", sunk, 0.8), math_node("SUBTRACT", 1.0, etched[1])))
    dirt = math_node("MINIMUM", math_node("MAXIMUM", dirt, 0.0), 0.7)
    final = blend(final, tuple(0.35 * v + (0.009 * w if etched else 0.022 * w) for v, w in zip(color, (1.0, 0.92, 0.82) if etched else (1.0, 0.85, 0.65))), dirt)
    if etched:
        # Dry brown dust: in patches, strongest near corners, and a thin film on everything that is not wiped
        patches = node("ShaderNodeTexNoise", Scale=34.0, Detail=7.0, Roughness=0.72)
        links.new(position, patches.inputs["Vector"])
        patch = math_node("MINIMUM", math_node("MAXIMUM", math_node("MULTIPLY_ADD", patches.outputs[0], 4.0, -1.75), 0.0), 1.0)
        near = math_node("MINIMUM", math_node("MAXIMUM", math_node("MULTIPLY_ADD", corner.outputs["AO"], -2.2, 1.95), 0.0), 1.0)
        dust = math_node("MULTIPLY", patch, math_node("MULTIPLY_ADD", near, 0.5 * dusty, 0.06 * dusty))
        final = blend(final, (0.17, 0.115, 0.068), dust)
        dirt = math_node("ADD", dirt, math_node("MULTIPLY", dust, 0.8))
    smears = node("ShaderNodeTexNoise", Scale=55.0, Detail=4.0, Roughness=0.65, Distortion=0.8)
    links.new(position, smears.inputs["Vector"])
    if touch > 0:
        # Skin and gloves polish what they hold, and their fat makes it darker.
        held = 0.0
        for i in range(2):
            place = node("ShaderNodeVectorMath")
            place.name, place.operation = f"touch{i}", "DISTANCE"
            place.inputs[1].default_value = (0, 0, -9)
            links.new(position, place.inputs[0])
            near = math_node("MAXIMUM", math_node("MULTIPLY_ADD", place.outputs["Value"], -1 / 0.085, 1.0), 0.0)
            held = near if i == 0 else math_node("MAXIMUM", held, near)
        held = math_node("MULTIPLY", math_node("MINIMUM", math_node("MULTIPLY", held, math_node("MULTIPLY_ADD", large.outputs[0], 3.0, 0.2)), 1.0), touch)
        final = blend(final, tuple(v * 0.7 + 0.004 for v in color), math_node("MULTIPLY", held, 0.5))
        roughness = math_node("MULTIPLY_ADD", held, -0.4 * roughness, roughness)
        rough = math_node("ADD", math_node("MULTIPLY", large.outputs[0], 0.22), math_node("SUBTRACT", roughness, 0.11))
    else:
        rough = math_node("MULTIPLY_ADD", large.outputs[0], 0.22, roughness - 0.11)
    rough = math_node("ADD", rough, math_node("MULTIPLY_ADD", smears.outputs[0], 0.3, -0.15))
    rough = math_node("ADD", rough, math_node("MULTIPLY", dirt, 0.35))
    rough = math_node("SUBTRACT", rough, math_node("MULTIPLY", worn, 0.15))
    rough = math_node("MINIMUM", math_node("MAXIMUM", rough, 0.05), 1.0)
    metal = math_node("MAXIMUM", metallic, math_node("MULTIPLY", worn, 1.0 if metallic > 0.2 else 0.0))
    orm = nodes.new("ShaderNodeCombineColor")
    links.new(math_node("POWER", occlusion.outputs["AO"], 1.2), orm.inputs[0])
    links.new(rough, orm.inputs[1])
    links.new(metal, orm.inputs[2])

    emission = nodes.new("ShaderNodeEmission")
    diffuse = nodes.new("ShaderNodeBsdfDiffuse")
    bumps = nodes.new("ShaderNodeBump")
    bumps.inputs["Strength"].default_value = 1.0
    bumps.inputs["Distance"].default_value = bump * 1.7 if etched and not pattern else bump
    links.new(height, bumps.inputs["Height"])
    if rounding > 0:
        # Hard edges of the model get a small radius in the normal picture.
        edges = nodes.new("ShaderNodeBevel")
        edges.samples = 16 if ETCHED else 6
        edges.inputs["Radius"].default_value = rounding
        # Thin sheets have no room for a radius. There the plain normal stays.
        side = nodes.new("ShaderNodeVectorMath")
        side.operation = "DOT_PRODUCT"
        links.new(edges.outputs[0], side.inputs[0])
        links.new(normal, side.inputs[1])
        choice = nodes.new("ShaderNodeMix")
        choice.data_type = "VECTOR"
        links.new(math_node("GREATER_THAN", side.outputs["Value"], 0.45), choice.inputs[0])
        links.new(nodes.new("ShaderNodeNewGeometry").outputs["Normal"], choice.inputs[4])
        links.new(edges.outputs[0], choice.inputs[5])
        links.new(choice.outputs[1], bumps.inputs["Normal"])
    relief = bumps
    if etched:
        relief = nodes.new("ShaderNodeBump")
        relief.inputs["Strength"].default_value = 1.0
        # The whole range from black to white
        relief.inputs["Distance"].default_value = 0.0012
        links.new(etched[0], relief.inputs["Height"])
        links.new(bumps.outputs[0], relief.inputs["Normal"])
    links.new(relief.outputs[0], diffuse.inputs["Normal"])
    output = nodes.new("ShaderNodeOutputMaterial")
    image = nodes.new("ShaderNodeTexImage")
    nodes.active = image
    material["sockets"] = name
    material.node_tree["parts"] = [final.node.name, orm.name, emission.name, diffuse.name, output.name, image.name]
    return material


def touched(materials, places):
    """Tells the surfaces where hands hold the weapon."""
    for material in materials:
        for i, place in enumerate(places[:2]):
            node = material.node_tree.nodes.get(f"touch{i}")
            if node:
                node.inputs[1].default_value = place


def show(material):
    """Uses the calculated values directly, for quick pictures without baking."""
    nodes, links = material.node_tree.nodes, material.node_tree.links
    final, orm, _, diffuse, output, _ = (nodes[key] for key in material.node_tree["parts"])
    shader, split = nodes.new("ShaderNodeBsdfPrincipled"), nodes.new("ShaderNodeSeparateColor")
    links.new(final.outputs[2], shader.inputs["Base Color"])
    links.new(orm.outputs[0], split.inputs[0])
    links.new(split.outputs[1], shader.inputs["Roughness"])
    links.new(split.outputs[2], shader.inputs["Metallic"])
    links.new(diffuse.inputs["Normal"].links[0].from_socket, shader.inputs["Normal"])
    links.new(shader.outputs[0], output.inputs[0])


# ---------- Baking and export ----------

def split_faces(bm):
    """Splits faces with many corners. Cut-outs leave faces with holes, which the simple way of Blender fills up again."""
    for face in [f for f in bm.faces if len(f.verts) > 4]:
        verts, normal = list(face.verts), face.normal.copy()
        along = (verts[1].co - verts[0].co).normalized()
        across = normal.cross(along)
        flat = [Vector((v.co.dot(along), v.co.dot(across))) for v in verts]
        count = len(flat)
        points, _, triangles_, sources, _, _ = delaunay_2d_cdt(flat, [(i, (i + 1) % count) for i in range(count)], [], 0, 1e-7, True)
        # Corners that lie on each other were merged, new ones can only come from edges that cross.
        origin = [verts[found[0]] if found else None for found in sources]
        chosen = []
        for triangle in triangles_:
            middle = sum((points[i] for i in triangle), Vector((0, 0))) / 3
            winding = 0
            for i in range(count):
                a, b = flat[i], flat[(i + 1) % count]
                if (a.y <= middle.y) != (b.y <= middle.y):
                    side = (b - a).cross(middle - a)
                    winding += 1 if b.y > a.y and side > 0 else -1 if b.y <= a.y and side < 0 else 0
            if winding:
                chosen.append([origin[i] for i in triangle])
        area = sum((b.co - a.co).cross(c.co - a.co).length / 2 for a, b, c in (t for t in chosen if None not in t))
        if any(None in t for t in chosen) or abs(area - face.calc_area()) > 0.002 * area + 1e-9:
            continue
        material, smooth = face.material_index, face.smooth
        bm.faces.remove(face)
        for corners in chosen:
            if len(set(corners)) == 3 and bm.faces.get(corners) is None:
                new = bm.faces.new(corners)
                new.material_index, new.smooth = material, smooth
    rest = [f for f in bm.faces if len(f.verts) > 3]
    bmesh.ops.triangulate(bm, faces=rest)


def _seen_from_outside(mesh_data, rays=72):
    """Marks the faces from which at least one of many lines leaves the model without hitting anything."""
    tree = BVHTree.FromBMesh(mesh_data)
    ways = [Vector(v).normalized() for v in ((0, 1, 0), (0, -1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0.08, 1, 0.05), (-0.08, 1, -0.05), (0.2, -1, 0.15), (-0.2, -1, 0.15))]
    for i in range(rays):
        # Evenly spread over the whole sphere
        z, a = 1 - (2 * i + 1) / rays, i * 2.39996
        r = math.sqrt(1 - z * z)
        ways.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    seen = {}
    for face in mesh_data.faces:
        normal, middle = face.normal, face.calc_center_median()
        # Long faces need more places: often only a short piece of them looks out of another part.
        a, b, c = (v.co for v in face.verts)
        steps = min(24, 2 + int(max((b - a).length, (c - b).length, (a - c).length) / 0.007))
        points = [middle, *((a * (i + 0.12) + b * (j + 0.12) + c * (steps - i - j + 0.12)) / (steps + 0.36) for i in range(steps + 1) for j in range(steps + 1 - i))]
        seen[face] = any(tree.ray_cast(point + normal * 0.00004, way, 5.0)[0] is None for way in ways if way.dot(normal) > 0.02 for point in points)
    return seen


def keep(item):
    """For parts that are hidden until something moves: join does not remove their faces."""
    mark = item.data.attributes.new("kept", "INT", "FACE")
    mark.data.foreach_set("value", [1] * len(item.data.polygons))
    return item


def join(parts, weighted=False, clean=False):
    """One object of all parts. weighted keeps large flat faces flat next to small rounded edges.

    clean removes faces that nobody can see because they are inside other parts. That saves a third of the size.
    """
    flat = []
    for part in parts:
        flat.extend(part if isinstance(part, (list, tuple)) else [part])
    if PHOTOS:
        _lay_photos(flat)
    bpy.ops.object.select_all(action="DESELECT")
    for part in flat:
        part.select_set(True)
    bpy.context.view_layer.objects.active = flat[0]
    if len(flat) > 1:
        bpy.ops.object.join()
    result = bpy.context.view_layer.objects.active
    mesh = result.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    if clean:
        split_faces(bm)
        bm.normal_update()
        kept = bm.faces.layers.int.get("kept")
        bmesh.ops.delete(bm, geom=[face for face, seen in _seen_from_outside(bm).items() if not seen and not (kept and face[kept])], context="FACES")
    else:
        bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(40))
    if weighted:
        modifier = result.modifiers.new("normals", "WEIGHTED_NORMAL")
        modifier.keep_sharp, modifier.weight = True, 70
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    return result


def bake(item, name, size, unfold=True):
    """Turns the procedural surfaces into three pictures shared by all materials of the object. Without unfold it keeps the shapes of its texture coordinates."""
    bpy.ops.object.select_all(action="DESELECT")
    item.select_set(True)
    bpy.context.view_layer.objects.active = item
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    if unfold:
        bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.003, margin_method="FRACTION")
    else:
        bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(margin=(0.0016 if size > 2048 else 0.004) if unfold else 0.0012, margin_method="FRACTION", rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    scene = bpy.context.scene
    scene.render.bake.margin = 6
    pictures = {}
    materials = [slot.material for slot in item.material_slots]
    for kind in ("albedo", "orm", "normal"):
        picture = bpy.data.images.new(f"{name}_{kind}", size, size)
        if kind != "albedo":
            picture.colorspace_settings.name = "Non-Color"
        for material in materials:
            nodes, links = material.node_tree.nodes, material.node_tree.links
            final, orm, emission, diffuse, output, image = (nodes[key] for key in material.node_tree["parts"])
            image.image = picture
            nodes.active = image
            if kind == "normal":
                links.new(diffuse.outputs[0], output.inputs[0])
            else:
                links.new(final.outputs[2] if kind == "albedo" else orm.outputs[0], emission.inputs[0])
                links.new(emission.outputs[0], output.inputs[0])
        bpy.ops.object.bake(type="NORMAL" if kind == "normal" else "EMIT")
        picture.pack()
        pictures[kind] = picture
    if "photo" in item.data.uv_layers:
        item.data.uv_layers.remove(item.data.uv_layers["photo"])
    for material in materials:
        dress_material(material, pictures)
    _merge_materials(item)


def _merge_materials(item):
    """After the bake all surfaces with the same name are equal. One of each is enough, and skins find it by its plain name."""
    first, target = {}, []
    for index, slot in enumerate(item.material_slots):
        target.append(first.setdefault(slot.material["sockets"], index))
    numbers = [target[face.material_index] for face in item.data.polygons]
    kept = [(slot.material["sockets"], slot.material) for index, slot in enumerate(item.material_slots) if index in target]
    order = {index: place for place, index in enumerate(sorted(set(target)))}
    item.data.materials.clear()
    for material in list(bpy.data.materials):
        material.name = f"old_{material.name}"
    for name, material in kept:
        material.name = name
        item.data.materials.append(material)
    for face, number in zip(item.data.polygons, numbers):
        face.material_index = order[number]


def dress_material(material, pictures):
    """Plain material with the baked pictures."""
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    nodes.clear()
    shader = nodes.new("ShaderNodeBsdfPrincipled")
    output = nodes.new("ShaderNodeOutputMaterial")
    links.new(shader.outputs[0], output.inputs[0])
    albedo, orm, normal = (nodes.new("ShaderNodeTexImage") for _ in range(3))
    albedo.image, orm.image, normal.image = pictures["albedo"], pictures["orm"], pictures["normal"]
    split = nodes.new("ShaderNodeSeparateColor")
    turn = nodes.new("ShaderNodeNormalMap")
    links.new(albedo.outputs[0], shader.inputs["Base Color"])
    links.new(orm.outputs[0], split.inputs[0])
    links.new(split.outputs[1], shader.inputs["Roughness"])
    links.new(split.outputs[2], shader.inputs["Metallic"])
    links.new(normal.outputs[0], turn.inputs["Color"])
    links.new(turn.outputs[0], shader.inputs["Normal"])
    # The exporter looks for this group to find the occlusion picture.
    group = bpy.data.node_groups.get("glTF Material Output")
    if group is None:
        group = bpy.data.node_groups.new("glTF Material Output", "ShaderNodeTree")
        group.interface.new_socket("Occlusion", in_out="INPUT", socket_type="NodeSocketFloat")
    extra = nodes.new("ShaderNodeGroup")
    extra.node_tree = group
    links.new(split.outputs[0], extra.inputs["Occlusion"])


def anchor(name, position, parent):
    empty = bpy.data.objects.new(name, None)
    empty.location = position
    bpy.context.scene.collection.objects.link(empty)
    empty.parent = parent
    return empty


def export(path, **options):
    options.setdefault("export_tangents", options.get("export_texcoords", True))
    options.setdefault("export_image_quality", 88)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=path, export_format="GLB", export_image_format="JPEG",
        export_yup=True, export_apply=False, **options)


def triangles(item):
    return sum(len(face.vertices) - 2 for face in item.data.polygons)


def preview(path, target, distance, direction=(1.0, 0.35, 0.35), size=(1280, 720)):
    """Quick picture for checking a model."""
    scene = bpy.context.scene
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.cycles.samples = 32
    scene.cycles.use_denoising = True
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.62, 0.66, 0.72, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    for name, energy, rotation in (("key", 3.5, (50, 0, 70)), ("rim", 2.5, (60, 0, 230))):
        lamp = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
        lamp.data.energy = energy
        lamp.data.angle = 0.2
        lamp.rotation_euler = [math.radians(v) for v in rotation]
        scene.collection.objects.link(lamp)
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    camera.data.lens = 60
    way = Vector(direction).normalized()
    camera.location = Vector(target) + way * distance
    camera.rotation_euler = (-way).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
