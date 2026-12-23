"""Shared helpers for the Blender scripts: simple shapes, procedural surfaces, baking and export.

In Blender the weapons point to +Y and up is +Z. The glTF export turns that into -Z and +Y.
"""
import math
import os

import bpy  # isort: skip  (makes the other modules available)
import bmesh
from mathutils import Matrix, Vector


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
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return _object(name, mesh, material)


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

def surface(name, color, roughness, metallic, wear=0.0, wear_color=(0.5, 0.5, 0.5), grain=None, bump=0.0, bump_scale=600.0):
    """Material whose values are read by the bake: base color with dirt, brighter worn edges, fine structure.

    grain is (second color, scale, stretch) for wood.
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
    if grain:
        second, scale, stretch = grain
        mapping = nodes.new("ShaderNodeMapping")
        mapping.inputs["Scale"].default_value = (scale, scale * stretch, scale)
        links.new(position, mapping.inputs["Vector"])
        rings = node("ShaderNodeTexNoise", Scale=1.0, Detail=8.0, Roughness=0.62, Distortion=1.4)
        links.new(mapping.outputs[0], rings.inputs["Vector"])
        contrast = math_node("SMOOTH_MIN", math_node("MULTIPLY_ADD", rings.outputs[0], 3.2, -1.1), 1.0, 0.1)
        base = blend(base, second, math_node("MAXIMUM", contrast, 0.0))
        height = rings.outputs[0]
    base = blend(base, tuple(v * 0.62 for v in color), math_node("MULTIPLY", math_node("SUBTRACT", large.outputs[0], 0.35), 0.9))

    # Edges: compare the real normal with one that is rounded off.
    soft = nodes.new("ShaderNodeBevel")
    soft.samples = 8
    soft.inputs["Radius"].default_value = 0.0028
    normal = nodes.new("ShaderNodeNewGeometry").outputs["Normal"]
    dot = nodes.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    links.new(soft.outputs[0], dot.inputs[0])
    links.new(normal, dot.inputs[1])
    edge = math_node("SUBTRACT", 1.0, dot.outputs["Value"])
    scratch = node("ShaderNodeTexNoise", Scale=130.0, Detail=5.0, Roughness=0.7)
    links.new(position, scratch.inputs["Vector"])
    worn = math_node("MULTIPLY", edge, 9.0)
    worn = math_node("MULTIPLY", worn, math_node("MULTIPLY_ADD", scratch.outputs[0], 2.6, -0.75))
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
    final = blend(base, tuple(wear_color), worn)

    occlusion = nodes.new("ShaderNodeAmbientOcclusion")
    occlusion.samples = 12
    occlusion.inputs["Distance"].default_value = 0.03
    # Dust and old oil collect where nobody wipes.
    corner = nodes.new("ShaderNodeAmbientOcclusion")
    corner.samples = 12
    corner.inputs["Distance"].default_value = 0.006
    dirt = math_node("MULTIPLY", math_node("SUBTRACT", 1.0, corner.outputs["AO"]), math_node("MULTIPLY_ADD", large.outputs[0], 1.5, 0.05))
    dirt = math_node("MINIMUM", math_node("MAXIMUM", dirt, 0.0), 0.7)
    final = blend(final, tuple(0.35 * v + 0.022 * w for v, w in zip(color, (1.0, 0.85, 0.65))), dirt)
    smears = node("ShaderNodeTexNoise", Scale=55.0, Detail=4.0, Roughness=0.65, Distortion=0.8)
    links.new(position, smears.inputs["Vector"])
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
    bumps.inputs["Distance"].default_value = bump
    links.new(height, bumps.inputs["Height"])
    links.new(bumps.outputs[0], diffuse.inputs["Normal"])
    output = nodes.new("ShaderNodeOutputMaterial")
    image = nodes.new("ShaderNodeTexImage")
    nodes.active = image
    material["sockets"] = name
    material.node_tree["parts"] = [final.node.name, orm.name, emission.name, diffuse.name, output.name, image.name]
    return material


# ---------- Baking and export ----------

def join(parts):
    flat = []
    for part in parts:
        flat.extend(part if isinstance(part, (list, tuple)) else [part])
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
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(40))
    return result


def bake(item, name, size):
    """Turns the procedural surfaces into three pictures shared by all materials of the object."""
    bpy.ops.object.select_all(action="DESELECT")
    item.select_set(True)
    bpy.context.view_layer.objects.active = item
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.003, margin_method="FRACTION")
    bpy.ops.uv.pack_islands(margin=0.004, margin_method="FRACTION", rotate=True)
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
    for material in materials:
        dress_material(material, pictures)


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
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=path, export_format="GLB", export_image_format="JPEG", export_image_quality=88,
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
