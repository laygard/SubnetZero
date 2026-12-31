"""Pictures of whole windows, shutters and doors for the houses around a map, that nobody can get close to. See WindowSurface.cs.

Usage: python -I window_sheet.py render <folder> [names]  (with bpy)
       python window_sheet.py sheet <folder> <output folder> [preview.png]  (needs the program ktx)
A window with its frame, panes, curtains and the shadow below the lintel takes 2 triangles as a picture instead of 18.
The corner at the top left is plain glass, so models without texture coordinates get the look they always had.
"""
import math
import os
import sys

SIZE = 1024
# The pictures are so many times finer than the numbers below. Shutters and doors are seen from close too.
FINE = 2
# Name: left, top, width and height on the sheet, and width and height in meters. "plain" is only a color.
PLACES = {
    "plain": (0, 0, 128, 256, 0, 0),
    "shutter": (128, 0, 128, 256, 0.5, 1.35),
    "closed": (256, 0, 192, 256, 0.9, 1.25),
    "door": (448, 0, 128, 256, 1.24, 2.35),
    "door_glass": (576, 0, 128, 256, 1.24, 2.35),
    "flat_open": (704, 0, 320, 256, 1.8, 1.7),
    "clear": (0, 256, 256, 384, 1.1, 1.65),
    "curtains": (256, 256, 256, 384, 1.1, 1.65),
    "blind": (512, 256, 256, 384, 1.1, 1.65),
    "lace": (768, 256, 256, 384, 1.1, 1.65),
    "drawn": (0, 640, 256, 384, 1.1, 1.65),
    "ajar": (256, 640, 256, 384, 1.1, 1.65),
    "flat": (512, 640, 256, 384, 1.8, 1.7),
    "flat_curtains": (768, 640, 256, 384, 1.8, 1.7),
}


def place(name, flip=False):
    """Texture coordinates of a picture: left, top, right, bottom. Half a pixel away from its neighbours."""
    x, y, wide, high = PLACES[name][:4]
    u0, v0, u1, v1 = (x + 1.5) / SIZE, (y + 1.5) / SIZE, (x + wide - 1.5) / SIZE, (y + high - 1.5) / SIZE
    return (u1, v0, u0, v1) if flip else (u0, v0, u1, v1)


# ---------- Rendering ----------

STONE, FRAME, SHADE, LINEN, NEUTRAL, IRON = (0.62, 0.58, 0.5), (0.72, 0.7, 0.65), (0.5, 0.46, 0.38), (0.6, 0.57, 0.5), (0.8, 0.8, 0.8), (0.05, 0.05, 0.05)
RUST, BRASS = (0.14, 0.11, 0.09), (0.34, 0.28, 0.18)


class Scene:
    """What stands in front of the camera. x goes to the right, z up, and y away from it. The wall is at y = 0."""

    def __init__(self):
        self.parts = []

    def box(self, x0, z0, x1, z1, y0, y1, color, turn=0.0, hinge=None, grain="along", bevel=0.004):
        corners = [(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
        if turn:
            pivot = x0 if hinge is None else hinge
            corners = [(pivot + (x - pivot) * math.cos(turn) - y * math.sin(turn), (x - pivot) * math.sin(turn) + y * math.cos(turn), z) for x, y, z in corners]
        self.parts.append((corners, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], color, "across" if grain == "across" else "solid", min(bevel, (x1 - x0) * 0.3, (z1 - z0) * 0.3, abs(y1 - y0) * 0.45)))

    def knob(self, x, z, radius, y, high, color):
        """Round head that stands out by high from the plane y."""
        count = 12
        points = [(x + r * radius * math.cos(i * 2 * math.pi / count), y - d * high, z + r * radius * math.sin(i * 2 * math.pi / count)) for r, d in ((1, -0.2), (1, 0.5), (0.6, 1)) for i in range(count)]
        faces = [(k * count + i, k * count + (i + 1) % count, (k + 1) * count + (i + 1) % count, (k + 1) * count + i) for k in range(2) for i in range(count)]
        self.parts.append((points, faces + [tuple(range(2 * count, 3 * count))], color, "solid", 0))

    def slat(self, x0, x1, z, deep, high, color):
        """Board of a shutter, whose upper edge lies further back."""
        self.parts.append(([(x0, 0.002, z), (x1, 0.002, z), (x1, deep, z + high), (x0, deep, z + high), (x0, 0.008, z - 0.004), (x1, 0.008, z - 0.004), (x1, deep + 0.006, z + high - 0.004), (x0, deep + 0.006, z + high - 0.004)],
                           [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (3, 2, 6, 7)], color, "across", 0))

    def cloth(self, x0, x1, z0, z1, y, folds, color, seed=0.0, gather=0.0):
        """Curtain with folds. gather: how much narrower it is at the bottom."""
        import random
        rng = random.Random(seed)
        waves = [(rng.uniform(0.7, 1.3) * folds, rng.uniform(0, 6.3), rng.uniform(0.4, 1.0)) for _ in range(3)]
        columns, rows, points, faces = 60, 10, [], []
        for k in range(rows + 1):
            for i in range(columns + 1):
                s, t = i / columns, k / rows
                deep = sum(w * math.sin(s * f * 2 * math.pi + p + 0.5 * t) for f, p, w in waves) * 0.016
                points.append((x0 + (x1 - x0) * s * (1 - gather * (1 - t)), y + deep, z0 + (z1 - z0) * t))
        for k in range(rows):
            for i in range(columns):
                a = k * (columns + 1) + i
                faces.append((a, a + 1, a + columns + 2, a + columns + 1))
        self.parts.append((points, faces, color, "behind", 0))

    def glass(self, x0, z0, x1, z1, y, turn=0.0, hinge=0.0):
        self.parts.append(((x0, z0, x1, z1, y, turn, hinge), None, None, "glass", 0))


def sash(scene, x0, z0, x1, z1, y, bars=(0.62,), color=FRAME, turn=0.0, hinge=None, wide=0.055):
    """One wing of a window."""
    for box in ((x0, z0, x0 + wide, z1), (x1 - wide, z0, x1, z1), (x0 + wide, z0, x1 - wide, z0 + wide * 1.2), (x0 + wide, z1 - wide, x1 - wide, z1)):
        scene.box(*box, y - 0.03, y + 0.02, color, turn, hinge)
    for share in bars:
        h = z0 + (z1 - z0) * share
        scene.box(x0 + wide, h - 0.013, x1 - wide, h + 0.013, y - 0.02, y + 0.015, color, turn, hinge)
    scene.glass(x0 + wide, z0 + wide, x1 - wide, z1 - wide, y, turn, hinge)


def window(kind):
    """Old window with two wings in a frame of stone. The opening is 0.9 m wide and 1.35 m high."""
    scene = Scene()
    a, b, low, top, deep = -0.45, 0.45, 0.1, 1.45, 0.13
    for box in ((-0.56, low, a, top), (b, low, 0.56, top), (-0.56, top, 0.56, 1.66)):
        scene.box(*box, -0.02, 0.3, STONE)
    scene.box(-0.56, -0.01, 0.56, low, -0.06, 0.3, STONE)
    scene.box(a, low, b, low + 0.03, deep - 0.05, 0.2, FRAME)
    if kind == "ajar":
        sash(scene, a, low + 0.03, 0, top, deep, turn=0.62, hinge=a)
        sash(scene, 0, low + 0.03, b, top, deep)
        scene.cloth(a + 0.02, 0.0, low, top, 0.42, 5, LINEN, 3)
    else:
        sash(scene, a, low + 0.03, 0, top, deep)
        sash(scene, 0, low + 0.03, b, top, deep)
        scene.box(-0.022, low + 0.05, 0.022, top - 0.01, deep - 0.045, deep, FRAME)
    if kind == "curtains":
        scene.cloth(a, -0.14, low, top, 0.2, 5, LINEN, 1, 0.35)
        scene.cloth(b, 0.16, low, top, 0.2, 5, LINEN, 2, 0.4)
    if kind == "blind":
        scene.box(a, low + 0.62, b, top, 0.19, 0.2, SHADE)
        scene.box(a, low + 0.6, b, low + 0.63, 0.18, 0.21, FRAME)
    if kind == "lace":
        scene.cloth(a, b, low, low + 0.78, 0.19, 9, (0.7, 0.69, 0.65), 5)
        scene.box(a, low + 0.77, b, low + 0.79, 0.18, 0.2, IRON)
    if kind == "drawn":
        scene.cloth(a, b, low, top, 0.2, 9, (0.46, 0.37, 0.28), 6)
    return scene


def modern(kind):
    """Window of a block of flats: one wide and one narrow wing."""
    scene = Scene()
    a, b, low, top, deep = -0.82, 0.82, 0.1, 1.6, 0.12
    for box in ((-0.91, low, a, top), (b, low, 0.91, top), (-0.91, top, 0.91, 1.71)):
        scene.box(*box, 0, 0.3, STONE)
    scene.box(-0.91, -0.01, 0.91, low, -0.05, 0.3, (0.4, 0.4, 0.4))
    sash(scene, a, low, 0.2, top, deep, (), (0.8, 0.8, 0.78))
    if kind == "flat_open":
        sash(scene, 0.2, low, b, top, deep, (), (0.8, 0.8, 0.78), -0.5, b)
    else:
        sash(scene, 0.2, low, b, top, deep, (), (0.8, 0.8, 0.78))
    if kind != "flat":
        scene.cloth(a, -0.3, low, top, 0.22, 6, LINEN, 7)
        scene.cloth(b, 0.45, low, top, 0.24, 5, LINEN, 8)
    else:
        scene.cloth(a, b, low, top, 0.24, 12, (0.62, 0.61, 0.58), 9)
    return scene


def screws(scene, x0, x1, z, y, count=3):
    """Round heads of nails in a band of iron."""
    for i in range(count):
        x = x0 + (x1 - x0) * (i + 0.5) / count
        scene.knob(x, z, 0.006, y, 0.005, RUST)


def shutter(x0=-0.25, x1=0.25, high=1.35, scene=None, hinge=-1):
    """Wing with slats that can be tilted. hinge: the side of its iron bands."""
    scene = scene or Scene()
    stile, middle = 0.05, high * 0.46
    for a, b in ((x0, x0 + stile), (x1 - stile, x1)):
        scene.box(a, 0, b, high, -0.02, 0.02, NEUTRAL)
    fields = ((0.085, middle), (middle + 0.06, high - 0.065))
    for low, top in ((0, 0.085), (middle, middle + 0.06), (high - 0.065, high)):
        scene.box(x0 + stile, low, x1 - stile, top, -0.018, 0.018, NEUTRAL, grain="across")
    for low, top in fields:
        # A small moulding around each field
        for box in ((x0 + stile, low, x0 + stile + 0.01, top), (x1 - stile - 0.01, low, x1 - stile, top)):
            scene.box(*box, -0.01, 0.018, NEUTRAL)
        count = round((top - low) / 0.036)
        step = (top - low) / count
        for i in range(count):
            # No two slats hang alike.
            lean = 0.021 + 0.004 * math.sin(i * 7.3 + low * 31)
            scene.slat(x0 + stile + 0.006, x1 - stile - 0.006, low + step * i, lean, step * 1.12, tuple(c * (0.93 + 0.09 * math.sin(i * 12.9 + low * 57)) for c in NEUTRAL))
        # The rod that moves them
        scene.box((x0 + x1) / 2 - 0.007, low + 0.03, (x0 + x1) / 2 + 0.007, top - 0.03, -0.014, -0.003, NEUTRAL)
    start, end = (x0, x0 + 0.2) if hinge < 0 else (x1 - 0.2, x1)
    for h in (0.043, high - 0.033):
        scene.box(start, h - 0.015, end, h + 0.015, -0.0265, -0.018, IRON)
        scene.box(*((x0, h - 0.03, x0 + 0.02, h + 0.03) if hinge < 0 else (x1 - 0.02, h - 0.03, x1, h + 0.03)), -0.034, -0.018, IRON)
        screws(scene, start + 0.025, end, h, -0.0265)
    return scene


def closed():
    scene = shutter(-0.45, -0.003, 1.25)
    shutter(0.003, 0.45, 1.25, scene, 1)
    # Strip over the joint, and the bar that keeps both wings shut
    scene.box(-0.016, 0, 0.016, 1.25, -0.03, -0.018, NEUTRAL)
    scene.box(-0.09, 0.575, 0.09, 0.6, -0.044, -0.034, IRON)
    for x in (-0.07, 0.07):
        scene.box(x - 0.014, 0.56, x + 0.014, 0.615, -0.036, -0.016, IRON)
    scene.box(-0.45, -0.01, 0.45, 1.26, 0.03, 0.05, IRON)
    return scene


def panel(scene, x0, z0, x1, z1):
    """Field of a door: a moulding in two steps, and a raised board in the middle."""
    for k, (edge, front) in enumerate(((0.0, 0.092), (0.014, 0.106))):
        a, b, c, d, w = x0 + edge, z0 + edge, x1 - edge, z1 - edge, 0.014
        for box, way in (((a, b, a + w, d), "along"), ((c - w, b, c, d), "along"), ((a + w, b, c - w, b + w), "across"), ((a + w, d - w, c - w, d), "across")):
            scene.box(*box, front, 0.14, NEUTRAL, grain=way)
    scene.box(x0, z0, x1, z1, 0.122, 0.14, NEUTRAL)
    scene.box(x0 + 0.05, z0 + 0.05, x1 - 0.05, z1 - 0.05, 0.108, 0.14, NEUTRAL, bevel=0.012)


def door(glass):
    """Old front door with panels, hinges, a handle on its plate, a slot for letters and a worn board at the bottom."""
    scene = Scene()
    for box in ((-0.63, 0, -0.5, 2.2), (0.5, 0, 0.63, 2.2)):
        scene.box(*box, -0.02, 0.3, NEUTRAL)
    scene.box(-0.63, 2.2, 0.63, 2.36, -0.02, 0.3, NEUTRAL, grain="across")
    # Groove around the frame
    for box in ((-0.535, 0, -0.52, 2.215), (0.52, 0, 0.535, 2.215), (-0.535, 2.215, 0.535, 2.23)):
        scene.box(*box, -0.03, 0.0, NEUTRAL)
    scene.box(-0.5, 0, 0.5, 0.03, 0.02, 0.2, STONE)
    # Behind the panes lies the dark hall.
    scene.box(-0.496, 0.034, 0.496, 1.0 if glass else 2.196, 0.135, 0.15, NEUTRAL)
    for x0, x1 in ((-0.496, -0.37), (0.37, 0.496), (-0.06, 0.06)):
        scene.box(x0, 0.034, x1, 2.196, 0.1, 0.14, NEUTRAL)
    for x0, x1 in ((-0.37, -0.06), (0.06, 0.37)):
        for z0, z1 in ((0.034, 0.26), (0.86, 1.02), (2.07, 2.196)):
            scene.box(x0, z0, x1, z1, 0.102, 0.14, NEUTRAL, grain="across")
        panel(scene, x0, 0.26, x1, 0.86)
        if glass:
            scene.glass(x0, 1.02, x1, 2.07, 0.125)
            for z in (1.37, 1.72):
                scene.box(x0, z - 0.011, x1, z + 0.011, 0.108, 0.14, NEUTRAL, grain="across")
            for box in ((x0, 1.02, x0 + 0.014, 2.07), (x1 - 0.014, 1.02, x1, 2.07), (x0, 1.02, x1, 1.034), (x0, 2.056, x1, 2.07)):
                scene.box(*box, 0.108, 0.14, NEUTRAL)
        else:
            panel(scene, x0, 1.02, x1, 1.52)
            scene.box(x0, 1.52, x1, 1.6, 0.102, 0.14, NEUTRAL, grain="across")
            panel(scene, x0, 1.6, x1, 2.07)
    scene.box(-0.47, 0.05, 0.47, 0.2, 0.09, 0.102, BRASS, grain="across")
    screws(scene, -0.46, 0.46, 0.185, 0.09, 7)
    for h in (0.4, 1.15, 1.95):
        scene.box(-0.508, h - 0.05, -0.488, h + 0.05, 0.07, 0.1, IRON)
    # Plate, lever and keyhole
    scene.box(0.412, 0.95, 0.456, 1.17, 0.088, 0.1, BRASS)
    scene.knob(0.434, 1.11, 0.014, 0.088, 0.04, BRASS)
    scene.box(0.315, 1.1, 0.446, 1.12, 0.035, 0.05, BRASS)
    scene.box(0.43, 0.99, 0.438, 1.02, 0.0865, 0.0885, (0.005, 0.005, 0.005))
    if not glass:
        scene.box(-0.13, 0.9, 0.13, 0.965, 0.09, 0.1, BRASS)
        scene.box(-0.105, 0.915, 0.105, 0.95, 0.084, 0.092, BRASS)
    return scene


def render(folder, only=()):
    import bpy
    os.makedirs(folder, exist_ok=True)
    for name, (_, _, wide, high, width, height) in PLACES.items():
        if not width or only and name not in only:
            continue
        built = shutter() if name == "shutter" else closed() if name == "closed" else door(name == "door_glass") if name.startswith("door") else modern(name) if name.startswith("flat") else window(name)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device, scene.cycles.samples, scene.cycles.use_denoising = "CPU", 64, False
        scene.render.resolution_x, scene.render.resolution_y = wide * FINE * 2, high * FINE * 2
        # The pictures may be squeezed on the sheet.
        scene.render.pixel_aspect_x, scene.render.pixel_aspect_y = 1.0, 1.0
        stretch = (width / wide) / (height / high)
        if stretch > 1:
            scene.render.pixel_aspect_x = stretch
        else:
            scene.render.pixel_aspect_y = 1 / stretch
        scene.view_settings.view_transform = "Raw"
        scene.render.image_settings.file_format, scene.render.image_settings.color_depth = "PNG", "16"
        camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
        camera.data.type = "ORTHO"
        middle = height / 2
        camera.location, camera.rotation_euler = (0, -5, middle), (math.pi / 2, 0, 0)
        camera.data.sensor_fit, camera.data.ortho_scale = "VERTICAL", height
        scene.collection.objects.link(camera)
        scene.camera = camera
        # Light of an open sky, and half as much that comes back from the street
        world = bpy.data.worlds.new("sky")
        scene.world = world
        nodes, links = world.node_tree.nodes, world.node_tree.links
        for node in list(nodes):
            nodes.remove(node)
        place_, split, ramp, back, out = (nodes.new(f"ShaderNode{kind}") for kind in ("TexCoord", "SeparateXYZ", "MapRange", "Background", "OutputWorld"))
        ramp.inputs["From Min"].default_value, ramp.inputs["From Max"].default_value = -0.3, 0.5
        ramp.inputs["To Min"].default_value, ramp.inputs["To Max"].default_value = 0.45, 1.25
        links.new(place_.outputs["Generated"], split.inputs[0])
        links.new(split.outputs["Z"], ramp.inputs["Value"])
        links.new(ramp.outputs[0], back.inputs["Strength"])
        links.new(back.outputs[0], out.inputs[0])
        shaders = []

        def material(color, kind):
            stuff = bpy.data.materials.new(kind)
            stuff.use_nodes = True
            nodes, links = stuff.node_tree.nodes, stuff.node_tree.links
            for node in list(nodes):
                nodes.remove(node)
            out, light = nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeBsdfDiffuse")
            grain, size, where, tone = nodes.new("ShaderNodeTexNoise"), nodes.new("ShaderNodeMapping"), nodes.new("ShaderNodeTexCoord"), nodes.new("ShaderNodeMapRange")
            size.inputs["Scale"].default_value = (4, 30, 30) if kind == "across" else (30, 30, 4)
            grain.inputs["Detail"].default_value = 6
            tone.inputs["To Min"].default_value, tone.inputs["To Max"].default_value = 0.72, 1.2
            tint = nodes.new("ShaderNodeVectorMath")
            tint.operation = "SCALE"
            tint.inputs[0].default_value = color
            links.new(where.outputs["Object"], size.inputs[0])
            links.new(size.outputs[0], grain.inputs["Vector"])
            links.new(grain.outputs[0], tone.inputs["Value"])
            links.new(tone.outputs[0], tint.inputs["Scale"])
            links.new(tint.outputs[0], light.inputs["Color"])
            links.new(light.outputs[0], out.inputs["Surface"])
            facing, half, slope = nodes.new("ShaderNodeNewGeometry"), nodes.new("ShaderNodeVectorMath"), nodes.new("ShaderNodeEmission")
            half.operation = "MULTIPLY_ADD"
            half.inputs[1].default_value, half.inputs[2].default_value = (0.5, -0.5, 0.5), (0.5, 0.5, 0.5)
            links.new(facing.outputs["Normal"], half.inputs[0])
            links.new(half.outputs[0], slope.inputs["Color"])
            shaders.append((stuff, light, slope, out))
            return stuff

        known, wings = {}, []
        for points, faces, color, kind, bevel in built.parts:
            if kind == "glass":
                wings.append(points)
                continue
            data = bpy.data.meshes.new("part")
            data.from_pydata(points, [], faces)
            data.materials.append(known.setdefault((color, kind), None) or known.__setitem__((color, kind), material(color, kind)) or known[(color, kind)])
            thing = bpy.data.objects.new("part", data)
            scene.collection.objects.link(thing)
            if kind == "behind":
                data.shade_smooth()
            if bevel:
                edge = thing.modifiers.new("bevel", "BEVEL")
                edge.width, edge.segments = bevel, 2
        # The room behind it is dark.
        data = bpy.data.meshes.new("room")
        data.from_pydata([(-2, 1.2, -1), (2, 1.2, -1), (2, 1.2, 4), (-2, 1.2, 4)], [], [(0, 1, 2, 3)])
        data.materials.append(material((0.04, 0.042, 0.045), "behind"))
        scene.collection.objects.link(bpy.data.objects.new("room", data))
        # The wall keeps the light away from the room.
        data = bpy.data.meshes.new("wall")
        edge_x, edge_z = width / 2 - 0.02, height - 0.02
        data.from_pydata([(-9, 0.3, -9), (9, 0.3, -9), (9, 0.3, 9), (-9, 0.3, 9), (-edge_x, 0.3, 0.02), (edge_x, 0.3, 0.02), (edge_x, 0.3, edge_z), (-edge_x, 0.3, edge_z)], [], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])
        data.materials.append(material(STONE, "solid"))
        scene.collection.objects.link(bpy.data.objects.new("wall", data))
        scene.render.filepath = os.path.join(folder, f"{name}-color.png")
        bpy.ops.render.render(write_still=True)
        scene.cycles.samples = 24
        for stuff, _, slope, out in shaders:
            stuff.node_tree.links.new(slope.outputs[0], out.inputs["Surface"])
        world.node_tree.links.remove(back.outputs[0].links[0])
        scene.render.filepath = os.path.join(folder, f"{name}-normal.png")
        bpy.ops.render.render(write_still=True)
        # What lies behind glass: everything that is no frame, seen through the wings
        for stuff, _, slope, out in shaders:
            nodes, links = stuff.node_tree.nodes, stuff.node_tree.links
            lamp = nodes.new("ShaderNodeEmission")
            lamp.inputs["Color"].default_value = (0, 1, 0, 1) if stuff.name.startswith("behind") else (0, 0, 0, 1)
            links.new(lamp.outputs[0], out.inputs["Surface"])
        for x0, z0, x1, z1, y, turn, hinge in wings:
            stuff = bpy.data.materials.new("wing")
            stuff.use_nodes = True
            nodes, links = stuff.node_tree.nodes, stuff.node_tree.links
            for node in list(nodes):
                nodes.remove(node)
            lamp, out = nodes.new("ShaderNodeEmission"), nodes.new("ShaderNodeOutputMaterial")
            lamp.inputs["Color"].default_value = (1, 0, 0, 1)
            links.new(lamp.outputs[0], out.inputs["Surface"])
            pivot = x0 if hinge is None else hinge
            points = [(pivot + (x - pivot) * math.cos(turn) - y * math.sin(turn), (x - pivot) * math.sin(turn) + y * math.cos(turn), z) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
            data = bpy.data.meshes.new("wing")
            data.from_pydata(points, [], [(0, 1, 2, 3)])
            data.materials.append(stuff)
            scene.collection.objects.link(bpy.data.objects.new("wing", data))
        scene.render.filepath = os.path.join(folder, f"{name}-glass.png")
        bpy.ops.render.render(write_still=True)
        print("rendered", name, flush=True)


# ---------- Sheet ----------

def sheet(folder, target, preview=None):
    import tempfile

    import numpy as np
    from PIL import Image

    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import textures
    from photo_textures import encode, to_srgb

    def load(name, kind, size):
        import cv2
        image = cv2.imread(os.path.join(folder, f"{name}-{kind}.png"), cv2.IMREAD_UNCHANGED)[..., 2::-1].astype(float) / 65535
        return cv2.resize(image, size, interpolation=cv2.INTER_AREA)

    side = SIZE * FINE
    color, normal, orm = np.zeros((side, side, 3)), np.zeros((side, side, 3)), np.zeros((side, side, 3))
    normal[..., 2] = 1
    # Plain glass: white, because the map gives it its color
    color[...], orm[...] = 1, (1, 0.14, 0.55)
    dust, fine = (np.kron(textures.noise(seed, *more)[:SIZE, :SIZE], np.ones((FINE, FINE))) for seed, more in ((3101, (1.5, 4)), (3102, (0.9, 24))))
    for name, (x, y, wide, high, width, _) in PLACES.items():
        if not width:
            continue
        x, y, wide, high = (value * FINE for value in (x, y, wide, high))
        place_ = slice(y, y + high), slice(x, x + wide)
        light, slope, seen = (load(name, kind, (wide, high)) for kind in ("color", "normal", "glass"))
        glass = np.clip(seen[..., 0], 0, 1)
        # 0.85 is what a flat wall gets from this sky.
        light = light / 0.85
        # The shade of the reveal is meant to be seen from far away.
        light = np.clip(light * np.clip(light.max(2, keepdims=True) / 0.5, 0.25, 1) ** 0.5 if name.startswith(("shutter", "closed", "door")) else light, 0, 1)
        # Dust on the panes, more of it in the corners
        film = np.clip(0.02 + 0.02 * dust[place_] + 0.012 * fine[place_], 0, 1)[..., None] * (0.9, 0.86, 0.76)
        light = light * (1 - glass[..., None]) + (light * 0.72 + film) * glass[..., None]
        color[place_] = to_srgb(np.clip(light, 0, 1))
        facing = np.dstack([slope[..., 0] * 2 - 1, slope[..., 2] * 2 - 1, slope[..., 1] * 2 - 1])
        # The panes are never perfectly flat.
        wave = np.dstack([0.012 * dust[place_], 0.012 * fine[place_], np.ones(glass.shape)])
        facing = facing * (1 - glass[..., None]) + wave * glass[..., None]
        facing[..., 2] = np.maximum(facing[..., 2], 0.25)
        normal[place_] = facing / np.linalg.norm(facing, axis=2, keepdims=True)
        dark = 1 - np.clip(light.mean(2) / 0.25, 0, 1)
        orm[place_] = np.dstack([np.ones(glass.shape), 0.72 * (1 - glass) + np.clip(0.1 + 0.05 * fine[place_], 0.05, 0.3) * glass, glass * (0.12 + 0.4 * dark)])
    os.makedirs(target, exist_ok=True)
    with tempfile.TemporaryDirectory() as scratch:
        encode(color, os.path.join(target, "windows_albedo.ktx2"), True, scratch)
        encode(normal * 0.5 + 0.5, os.path.join(target, "windows_normal.ktx2"), False, scratch)
        encode(orm, os.path.join(target, "windows_orm.ktx2"), False, scratch)
    if preview:
        Image.fromarray((np.hstack([color, normal * 0.5 + 0.5, orm]).clip(0, 1) * 255).astype(np.uint8)).save(preview)


if __name__ == "__main__":
    if sys.argv[1] == "render":
        render(sys.argv[2], sys.argv[3:])
    else:
        sheet(*sys.argv[2:5])
