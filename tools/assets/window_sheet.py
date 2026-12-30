"""Pictures of whole windows, shutters and doors for the houses around a map, that nobody can get close to. See WindowSurface.cs.

Usage: python -I window_sheet.py render <folder>  (with bpy)
       python window_sheet.py sheet <folder> <output folder> [preview.png]  (needs the program ktx)
A window with its frame, panes, curtains and the shadow below the lintel takes 2 triangles as a picture instead of 18.
The corner at the top left is plain glass, so models without texture coordinates get the look they always had.
"""
import math
import os
import sys

SIZE = 1024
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


class Scene:
    """What stands in front of the camera. x goes to the right, z up, and y away from it. The wall is at y = 0."""

    def __init__(self):
        self.parts = []

    def box(self, x0, z0, x1, z1, y0, y1, color, turn=0.0, hinge=None):
        corners = [(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
        if turn:
            pivot = x0 if hinge is None else hinge
            corners = [(pivot + (x - pivot) * math.cos(turn) - y * math.sin(turn), (x - pivot) * math.sin(turn) + y * math.cos(turn), z) for x, y, z in corners]
        self.parts.append((corners, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], color, "solid", 0.004))

    def slat(self, x0, x1, z, deep, high, color):
        """Board of a shutter, whose upper edge lies further back."""
        self.parts.append(([(x0, 0.002, z), (x1, 0.002, z), (x1, deep, z + high), (x0, deep, z + high), (x0, 0.008, z - 0.004), (x1, 0.008, z - 0.004), (x1, deep + 0.006, z + high - 0.004), (x0, deep + 0.006, z + high - 0.004)],
                           [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (3, 2, 6, 7)], color, "solid", 0))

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


def shutter(x0=-0.25, x1=0.25, high=1.35, scene=None):
    scene = scene or Scene()
    for box in ((x0, 0, x0 + 0.055, high), (x1 - 0.055, 0, x1, high), (x0 + 0.055, 0, x1 - 0.055, 0.1), (x0 + 0.055, high - 0.07, x1 - 0.055, high), (x0 + 0.055, high * 0.48, x1 - 0.055, high * 0.48 + 0.07)):
        scene.box(*box, -0.02, 0.02, NEUTRAL)
    for low, top in ((0.1, high * 0.48), (high * 0.48 + 0.07, high - 0.07)):
        count = round((top - low) / 0.048)
        for i in range(count):
            scene.slat(x0 + 0.05, x1 - 0.05, low + (top - low) * i / count, 0.02, 0.046, NEUTRAL)
    for h in (0.2, high - 0.2):
        scene.box(x0, h - 0.02, x0 + 0.16, h + 0.02, -0.028, -0.018, IRON)
    return scene


def closed():
    scene = shutter(-0.45, -0.004, 1.25)
    shutter(0.004, 0.45, 1.25, scene)
    scene.box(-0.45, -0.01, 0.45, 1.26, 0.03, 0.05, IRON)
    return scene


def door(glass):
    scene = Scene()
    for box in ((-0.63, 0, -0.5, 2.2), (0.5, 0, 0.63, 2.2), (-0.63, 2.2, 0.63, 2.36)):
        scene.box(*box, -0.02, 0.3, NEUTRAL)
    scene.box(-0.5, 0, 0.5, 2.2, 0.13, 0.15, NEUTRAL)
    for x0, x1 in ((-0.5, -0.36), (0.36, 0.5), (-0.07, 0.07)):
        scene.box(x0, 0, x1, 2.2, 0.1, 0.14, NEUTRAL)
    for x0, x1 in ((-0.36, -0.07), (0.07, 0.36)):
        for z0, z1 in ((0, 0.24), (0.86, 1.02), (2.06, 2.2)):
            scene.box(x0, z0, x1, z1, 0.102, 0.14, NEUTRAL)
        scene.box(x0 + 0.05, 0.3, x1 - 0.05, 0.8, 0.11, 0.14, NEUTRAL)
        if glass:
            scene.glass(x0, 1.02, x1, 2.06, 0.125)
            scene.box((x0 + x1) / 2 - 0.012, 1.02, (x0 + x1) / 2 + 0.012, 2.06, 0.112, 0.14, NEUTRAL)
        else:
            scene.box(x0 + 0.05, 1.08, x1 - 0.05, 2.0, 0.11, 0.14, NEUTRAL)
    scene.box(0.03, 1.0, 0.07, 1.16, 0.085, 0.1, IRON)
    scene.box(-0.06, 1.08, 0.05, 1.1, 0.05, 0.07, IRON)
    return scene


def render(folder):
    import bpy
    os.makedirs(folder, exist_ok=True)
    for name, (_, _, wide, high, width, height) in PLACES.items():
        if not width:
            continue
        built = shutter() if name == "shutter" else closed() if name == "closed" else door(name == "door_glass") if name.startswith("door") else modern(name) if name.startswith("flat") else window(name)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device, scene.cycles.samples, scene.cycles.use_denoising = "CPU", 64, False
        scene.render.resolution_x, scene.render.resolution_y = wide * 2, high * 2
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
            size.inputs["Scale"].default_value = (30, 30, 4)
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

    color, normal, orm = np.zeros((SIZE, SIZE, 3)), np.zeros((SIZE, SIZE, 3)), np.zeros((SIZE, SIZE, 3))
    normal[..., 2] = 1
    # Plain glass: white, because the map gives it its color
    color[...], orm[...] = 1, (1, 0.14, 0.55)
    dust, fine = textures.noise(3101, 1.5, 4)[:SIZE, :SIZE], textures.noise(3102, 0.9, 24)[:SIZE, :SIZE]
    for name, (x, y, wide, high, width, _) in PLACES.items():
        if not width:
            continue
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
        render(sys.argv[2])
    else:
        sheet(*sys.argv[2:5])
