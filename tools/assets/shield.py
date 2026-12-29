"""Builds the ballistic shield: python3 tools/assets/shield.py [folder for a preview]

Size as usual for such shields, about 60 x 120 cm with a window of thick glass. Everything is modeled and painted here, without any brand.
The front points along +Y, so along -Z in the game, and the middle of the plate is the origin. Sizes have to fit mods/base/weapons/shield.json.
"""

import math
import os
import random
import sys

import bpy  # has to come before bmesh
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TARGET = os.path.join(ROOT, "mods", "base", "assets", "weapons")
WORK = os.environ.get("SHIELD_WORK", "/tmp/shield")

WIDTH, HEIGHT, THICK = 0.6, 1.2, 0.018
WINDOW_W, WINDOW_H, WINDOW_Z = 0.36, 0.18, 0.6 - 0.2
CORNER = 0.045
CURVE = 0.03  # how far the sides are behind the middle
PIXELS = 1024  # for one meter


def bow(x):
    """Middle of the plate at this place. The sides are bent back to the owner."""
    return CURVE * (0.4 - (x / (WIDTH / 2)) ** 2)


# ---------- Pictures ----------

def noise(rng, h, w, scale):
    small = rng.random((max(2, int(h / scale)), max(2, int(w / scale))))
    return np.asarray(Image.fromarray((small * 255).astype("uint8")).resize((w, h), Image.BICUBIC)) / 255.0


def save(name, array):
    os.makedirs(WORK, exist_ok=True)
    path = os.path.join(WORK, name)
    Image.fromarray(np.clip(array * 255, 0, 255).astype("uint8")).save(path, quality=90)
    return path


def paint_plate(front):
    """Dark coating with dirt at the bottom, scratches and worn edges. Returns color and roughness/metal."""
    w, h = int(WIDTH * PIXELS), int(HEIGHT * PIXELS)
    rng = np.random.default_rng(5 if front else 6)
    grain = noise(rng, h, w, 1.5)
    cloud = 0.5 * noise(rng, h, w, 60) + 0.3 * noise(rng, h, w, 18) + 0.2 * noise(rng, h, w, 200)
    y = np.linspace(0, 1, h)[:, None]
    x = np.abs(np.linspace(-1, 1, w))[None, :]
    tone = 0.062 + 0.018 * (cloud - 0.5) + 0.014 * (grain - 0.5)
    color = np.stack([tone * 0.98, tone, tone * 1.05], axis=2)
    dust = np.clip((y - 0.72) / 0.28, 0, 1) ** 1.5 * (0.35 + 0.65 * cloud) * (0.8 if front else 0.4)
    color = color * (1 - dust[..., None] * 0.55) + np.array([0.2, 0.175, 0.14]) * dust[..., None] * 0.55
    # Coating that is gone at the edges and in scratches.
    wear = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(wear)
    rand = random.Random(11 if front else 12)
    for _ in range(170 if front else 70):
        px, py = rand.uniform(0, w), rand.uniform(0, h)
        angle = rand.gauss(math.pi / 2, 0.6) if rand.random() < 0.5 else rand.uniform(0, math.pi)
        length = rand.expovariate(1 / 45)
        draw.line([(px, py), (px + math.cos(angle) * length, py + math.sin(angle) * length)], fill=rand.randint(40, 170), width=1 if rand.random() < 0.85 else 2)
    for _ in range(260):
        edge = rand.random()
        px, py = (rand.choice([0, w]) + rand.gauss(0, 7), rand.uniform(0, h)) if edge < 0.6 else (rand.uniform(0, w), rand.choice([0, h, h]) + rand.gauss(0, 8))
        r = rand.uniform(1, 6)
        draw.ellipse([px - r, py - r * rand.uniform(0.6, 2), px + r, py + r], fill=rand.randint(90, 220))
    worn = np.asarray(wear.filter(ImageFilter.GaussianBlur(0.6))) / 255.0
    color = color * (1 - worn[..., None] * 0.7) + np.array([0.3, 0.3, 0.31]) * worn[..., None] * 0.7
    # Shade where parts sit on the plate.
    shade = Image.new("L", (w, h), 0)
    draw = ImageDraw.Draw(shade)
    cx, cy = w / 2, (HEIGHT / 2 - WINDOW_Z) * PIXELS
    ww, wh = (WINDOW_W / 2 + 0.045) * PIXELS, (WINDOW_H / 2 + 0.045) * PIXELS
    draw.rectangle([cx - ww, cy - wh, cx + ww, cy + wh], fill=150)
    if front:
        for rib in (-0.17, 0, 0.17):
            draw.rectangle([cx + (rib - 0.02) * PIXELS, 0.44 * PIXELS, cx + (rib + 0.02) * PIXELS, 1.15 * PIXELS], fill=110)
    dark = np.asarray(shade.filter(ImageFilter.GaussianBlur(9))) / 255.0
    color *= 1 - 0.55 * dark[..., None]
    rough = np.clip(0.62 + 0.18 * (cloud - 0.5) + 0.25 * dust - 0.25 * worn + 0.1 * (grain - 0.5), 0.2, 1)
    srgb = np.clip(color, 0, 1) ** (1 / 2.2)
    orm = np.stack([np.ones_like(rough), rough, worn * 0.7], axis=2)
    side = "front" if front else "back"
    return save(f"shield_{side}_albedo.jpg", srgb), save(f"shield_{side}_orm.jpg", orm)


def paint_cracks(level):
    """Cracks run from the places that were hit, with rings around them. The last picture is nearly blind."""
    w, h = 768, 384
    rand = random.Random(40)
    picture = Image.new("L", (w * 2, h * 2), 0)
    haze = Image.new("L", (w * 2, h * 2), 0)
    draw, cloud = ImageDraw.Draw(picture), ImageDraw.Draw(haze)
    spots = [(0.34, 0.45), (0.7, 0.62), (0.55, 0.22), (0.16, 0.75), (0.86, 0.25), (0.48, 0.8), (0.08, 0.2), (0.76, 0.9)][:[0, 1, 3, 8][level]]
    for px, py in spots:
        cx, cy = px * w * 2, py * h * 2
        rays = []
        for i in range(rand.randint(11, 16)):
            angle = (i + rand.uniform(-0.3, 0.3)) * math.tau / 13
            reach, x, y, points = rand.uniform(110, 420), cx, cy, [(cx, cy)]
            while reach > 0:
                step = rand.uniform(18, 46)
                angle += rand.gauss(0, 0.16)
                x, y = x + math.cos(angle) * step, y + math.sin(angle) * step
                points.append((x, y))
                reach -= step
                if rand.random() < 0.12:
                    fork = angle + rand.choice([-1, 1]) * rand.uniform(0.4, 0.9)
                    draw.line([(x, y), (x + math.cos(fork) * step * 2, y + math.sin(fork) * step * 2)], fill=150, width=2)
            rays.append(points)
            draw.line(points, fill=235, width=3)
        for ring in (1, 2, 4):
            for a, b in zip(rays, rays[1:] + rays[:1]):
                if ring < len(a) and ring < len(b) and rand.random() < 0.8:
                    draw.line([a[ring], b[ring]], fill=180, width=2)
        for r, light in ((90, 70), (46, 130), (20, 230)):
            cloud.ellipse([cx - r, cy - r, cx + r, cy + r], fill=light)
        draw.ellipse([cx - 9, cy - 9, cx + 9, cy + 9], fill=255)
    alpha = np.maximum(np.asarray(picture.resize((w, h), Image.LANCZOS)) / 255.0 * 0.85, np.asarray(haze.filter(ImageFilter.GaussianBlur(16)).resize((w, h))) / 255.0 * 0.8)
    alpha = np.clip(alpha + [0, 0, 0.03, 0.16][level], 0, 0.95)
    rgba = np.dstack([np.full_like(alpha, 0.86), np.full_like(alpha, 0.91), np.full_like(alpha, 0.92), alpha])
    return save(f"shield_cracks_{level}.png", rgba)


# ---------- Materials ----------

def material(name, color=(0.1, 0.1, 0.1), rough=0.6, metal=0.0, albedo=None, orm=None, alpha=1.0, blend=False):
    result = bpy.data.materials.new(name)
    result.use_nodes = True
    nodes, links = result.node_tree.nodes, result.node_tree.links
    shader = nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Roughness"].default_value = rough
    shader.inputs["Metallic"].default_value = metal
    shader.inputs["Alpha"].default_value = alpha
    if albedo:
        picture = nodes.new("ShaderNodeTexImage")
        picture.image = bpy.data.images.load(albedo)
        links.new(picture.outputs["Color"], shader.inputs["Base Color"])
        if blend:
            links.new(picture.outputs["Alpha"], shader.inputs["Alpha"])
    if orm:
        picture = nodes.new("ShaderNodeTexImage")
        picture.image = bpy.data.images.load(orm)
        picture.image.colorspace_settings.name = "Non-Color"
        split = nodes.new("ShaderNodeSeparateColor")
        links.new(picture.outputs["Color"], split.inputs["Color"])
        links.new(split.outputs["Green"], shader.inputs["Roughness"])
        links.new(split.outputs["Blue"], shader.inputs["Metallic"])
    if blend or alpha < 1:
        result.surface_render_method = "BLENDED"
    return result


# ---------- Geometry ----------

def finish(mesh, name, materials, smooth=40):
    data = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces)
    mesh.to_mesh(data)
    mesh.free()
    thing = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(thing)
    for entry in materials:
        data.materials.append(entry)
    for face in data.polygons:
        face.use_smooth = True
    bpy.context.view_layer.objects.active = thing
    thing.select_set(True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(smooth))
    thing.select_set(False)
    return thing


def round_corner(x, z):
    hx, hz = WIDTH / 2 - CORNER, HEIGHT / 2 - CORNER
    if abs(x) <= hx or abs(z) <= hz:
        return x, z
    dx, dz = abs(x) - hx, abs(z) - hz
    # From a square to a quarter of a circle.
    u, v = dx / CORNER, dz / CORNER
    return math.copysign(hx + CORNER * u * math.sqrt(1 - v * v / 2), x), math.copysign(hz + CORNER * v * math.sqrt(1 - u * u / 2), z)


def lines(half, inner, count):
    """Places of the grid with exact lines at the edges of the hole and the corners."""
    fixed = sorted({-half, half, -half + CORNER * 0.5, half - CORNER * 0.5, -half + CORNER, half - CORNER, *inner})
    result = []
    for a, b in zip(fixed, fixed[1:]):
        parts = max(1, round((b - a) / (2 * half) * count))
        result += [a + (b - a) * i / parts for i in range(parts)]
    return result + [half]


def plate(front_material, back_material, edge_material):
    xs = lines(WIDTH / 2, [-WINDOW_W / 2, WINDOW_W / 2], 22)
    zs = lines(HEIGHT / 2, [WINDOW_Z - WINDOW_H / 2, WINDOW_Z + WINDOW_H / 2], 14)
    mesh = bmesh.new()
    uv = mesh.loops.layers.uv.new()
    sheets = []
    for side in (1, -1):
        sheets.append([[mesh.verts.new((*(p := round_corner(x, z))[:1], bow(p[0]) + side * THICK / 2, p[1])) for x in xs] for z in zs])
    def hole(i, j):
        return abs((xs[i] + xs[i + 1]) / 2) < WINDOW_W / 2 and abs((zs[j] + zs[j + 1]) / 2 - WINDOW_Z) < WINDOW_H / 2
    for number, sheet in enumerate(sheets):
        for j in range(len(zs) - 1):
            for i in range(len(xs) - 1):
                if not hole(i, j):
                    face = mesh.faces.new([sheet[j][i], sheet[j][i + 1], sheet[j + 1][i + 1], sheet[j + 1][i]])
                    face.material_index = number
    open_edges = [edge for edge in mesh.edges if len(edge.link_faces) == 1]
    other = {a: b for s, t in zip(*sheets) for a, b in zip(s, t)}
    for edge in open_edges:
        a, b = edge.verts
        if a in other and b in other:
            mesh.faces.new([a, b, other[b], other[a]]).material_index = 2
    for vert in [vert for vert in mesh.verts if not vert.link_faces]:
        mesh.verts.remove(vert)
    for face in mesh.faces:
        for loop in face.loops:
            loop[uv].uv = (loop.vert.co.x / WIDTH + 0.5, loop.vert.co.z / HEIGHT + 0.5)
    return finish(mesh, "plate", [front_material, back_material, edge_material])


def tube(name, points, radius, entry, closed=False, sides=8, flat=1.0):
    """A pipe along points. flat makes it thinner along Y."""
    mesh = bmesh.new()
    rings = []
    count = len(points)
    for i, point in enumerate(points):
        before = points[(i - 1) % count] if closed or i > 0 else point
        after = points[(i + 1) % count] if closed or i < count - 1 else point
        way = (Vector(after) - Vector(before)).normalized()
        side = way.cross(Vector((0, 1, 0)))
        side = side.normalized() if side.length > 0.01 else Vector((1, 0, 0))
        up = side.cross(way).normalized()
        rings.append([mesh.verts.new(Vector(point) + side * math.cos(a) * radius + up * math.sin(a) * radius * flat) for a in (k * math.tau / sides for k in range(sides))])
    for i in range(count if closed else count - 1):
        a, b = rings[i], rings[(i + 1) % count]
        for k in range(sides):
            mesh.faces.new([a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]])
    if not closed:
        mesh.faces.new(rings[0])
        mesh.faces.new(rings[-1])
    return finish(mesh, name, [entry])


def box(name, center, size, entry, bevel=0.003, bent=False, cuts=0):
    mesh = bmesh.new()
    bmesh.ops.create_cube(mesh, size=1)
    bmesh.ops.scale(mesh, vec=size, verts=mesh.verts)
    if bevel:
        bmesh.ops.bevel(mesh, geom=mesh.edges[:], offset=bevel, segments=2, affect="EDGES", profile=0.7)
    if cuts:
        for i in range(1, cuts):
            x = (i / cuts - 0.5) * size[0]
            bmesh.ops.bisect_plane(mesh, geom=mesh.verts[:] + mesh.edges[:] + mesh.faces[:], plane_co=(x, 0, 0), plane_no=(1, 0, 0))
    for vert in mesh.verts:
        vert.co += Vector(center)
        if bent:
            vert.co.y += bow(vert.co.x)
    return finish(mesh, name, [entry])


def bolts(name, places, radius, height, entry, back=False):
    mesh = bmesh.new()
    for x, z in places:
        part = bmesh.ops.create_uvsphere(mesh, u_segments=10, v_segments=6, radius=radius)
        sign = -1 if back else 1
        for vert in part["verts"]:
            vert.co = Vector((vert.co.x + x, vert.co.y * height / radius + bow(x) + sign * places_offset(x, z), vert.co.z + z))
    return finish(mesh, name, [entry])


def places_offset(x, z):
    in_frame = abs(x) < WINDOW_W / 2 + 0.05 and abs(z - WINDOW_Z) < WINDOW_H / 2 + 0.05
    return THICK / 2 + (0.012 if in_frame else 0.0)


def frame(sign, entry):
    """Four bars around the glass, bent like the plate."""
    parts = []
    y = sign * (THICK / 2 + 0.004)
    wide = 0.034
    for s in (-1, 1):
        parts.append(box("frame", (0, y, WINDOW_Z + s * (WINDOW_H / 2 + wide / 2 - 0.004)), (WINDOW_W + wide * 2 - 0.008, 0.016, wide), entry, 0.004, True, 10))
        parts.append(box("frame", (s * (WINDOW_W / 2 + wide / 2 - 0.004), y, WINDOW_Z), (wide, 0.016, WINDOW_H + 0.01), entry, 0.004, True))
    return parts


def pane(name, y, entry, inset=0.0):
    mesh = bmesh.new()
    uv = mesh.loops.layers.uv.new()
    steps = 10
    w, h = WINDOW_W + inset, WINDOW_H + inset
    rows = [[mesh.verts.new(((i / steps - 0.5) * w, bow((i / steps - 0.5) * w) + y, WINDOW_Z + (j - 0.5) * h)) for i in range(steps + 1)] for j in (0, 1)]
    for i in range(steps):
        face = mesh.faces.new([rows[0][i], rows[1][i], rows[1][i + 1], rows[0][i + 1]])
        for loop in face.loops:
            loop[uv].uv = (loop.vert.co.x / w + 0.5, (loop.vert.co.z - WINDOW_Z) / h + 0.5)
    return finish(mesh, name, [entry])


def outline(shift=0.0):
    points = []
    hx, hz = WIDTH / 2 - CORNER, HEIGHT / 2 - CORNER
    for cx, cz, start in ((hx, hz, 0), (-hx, hz, 90), (-hx, -hz, 180), (hx, -hz, 270)):
        for i in range(7):
            angle = math.radians(start + i * 15)
            points.append((cx + math.cos(angle) * (CORNER + shift), cz + math.sin(angle) * (CORNER + shift)))
    full = []
    for a, b in zip(points, points[1:] + points[:1]):
        parts = 10 if abs(a[0] - b[0]) > 0.2 else 1
        full += [(a[0] + (b[0] - a[0]) * i / parts, a[1] + (b[1] - a[1]) * i / parts) for i in range(parts)]
    return [(x, bow(x), z) for x, z in full]


def join(name, things):
    bpy.ops.object.select_all(action="DESELECT")
    for thing in things:
        thing.select_set(True)
    bpy.context.view_layer.objects.active = things[0]
    bpy.ops.object.join()
    things[0].name = name
    things[0].data.name = name
    return things[0]


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    front = material("front", albedo=(a := paint_plate(True))[0], orm=a[1])
    back = material("back", albedo=(b := paint_plate(False))[0], orm=b[1])
    edge = material("rubber", (0.018, 0.018, 0.019), 0.85)
    metal = material("frame", (0.05, 0.052, 0.056), 0.45, 0.7)
    steel = material("bolts", (0.32, 0.32, 0.33), 0.38, 0.95)
    band = material("stripe", (0.72, 0.73, 0.7), 0.35, 0.1)
    strap = material("strap", (0.03, 0.03, 0.031), 0.95)
    foam = material("foam", (0.045, 0.046, 0.048), 0.98)
    glass = material("glass", (0.55, 0.68, 0.66), 0.06, 0.0, alpha=0.13)

    y = THICK / 2
    parts = [plate(front, back, edge), tube("rim", outline(), 0.014, edge, closed=True, flat=1.15), *frame(1, metal), *frame(-1, metal)]
    # Ribs with rivets below the window.
    for x in (-0.17, 0, 0.17):
        parts.append(box("rib", (x, y + 0.003, -0.19), (0.026, 0.012, 0.66), metal, 0.004, True))
    band_part = box("stripe", (0, y + 0.0012, 0.215), (WIDTH - 0.05, 0.003, 0.05), band, 0.0, True, 14)
    for vert in band_part.data.vertices:
        vert.co.z += vert.co.x * 0.05
    parts.append(band_part)
    frame_places = [(x, WINDOW_Z + s * (WINDOW_H / 2 + 0.014)) for s in (-1, 1) for x in (-0.18, -0.108, -0.036, 0.036, 0.108, 0.18)]
    frame_places += [(s * (WINDOW_W / 2 + 0.014), WINDOW_Z) for s in (-1, 1)]
    rivets = [(x, z) for x in (-0.255, -0.085, 0.085, 0.255) for z in (0.165, -0.545)]
    parts.append(bolts("bolts", frame_places + rivets, 0.0065, 0.005, steel))
    parts.append(bolts("bolts", frame_places + [(0.03 + s * 0.0, z) for s in (0,) for z in (0.185, 0.015)], 0.0065, 0.005, steel, back=True))

    # The hand holds the upright grip, the forearm lies on the pad below.
    gx = 0.03
    base = bow(gx) - y
    parts.append(tube("grip", [(gx, base - 0.062, 0.03 + i * 0.014) for i in range(11)], 0.0165, edge, sides=12))
    for z in (0.02, 0.18):
        parts.append(tube("holder", [(gx, base + 0.002, z), (gx, base - 0.045, z), (gx, base - 0.062, z + (0.012 if z < 0.1 else -0.012))], 0.009, metal, sides=8))
        parts.append(box("foot", (gx, base - 0.002, z), (0.05, 0.007, 0.036), metal, 0.002))
    parts.append(box("pad", (gx, base - 0.012, -0.14), (0.12, 0.026, 0.17), foam, 0.009))
    for z in (-0.09, -0.19):
        arc = [(gx + math.cos(a) * 0.066, base - 0.02 - math.sin(a) * 0.085, z) for a in (math.pi * i / 12 for i in range(13))]
        mesh_part = tube("strap", arc, 0.019, strap, sides=6)
        # A flat band and no pipe: pressed together towards the arm.
        for vert in mesh_part.data.vertices:
            i = min(range(len(arc)), key=lambda k: (Vector((arc[k][0], arc[k][1], z)) - Vector((vert.co.x, vert.co.y, z))).length)
            vert.co.x = arc[i][0] + (vert.co.x - arc[i][0]) * 0.12
            vert.co.y = arc[i][1] + (vert.co.y - arc[i][1]) * 0.12
        parts.append(mesh_part)
    body = join("shield", parts)
    pane("glass", 0.004, glass)
    for level in (1, 2, 3):
        pane(f"cracks_{level}", 0.008, material(f"cracks_{level}", rough=0.5, albedo=paint_cracks(level), blend=True))
    for name, place in (("grip_left", (gx, base - 0.062, 0.1)), ("elbow_left", (gx, base - 0.05, -0.17)), ("grip_right", (WIDTH / 2, 0, 0.0))):
        point = bpy.data.objects.new(name, None)
        point.location = place
        bpy.context.collection.objects.link(point)
    return body


def export():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.gltf(filepath=os.path.join(TARGET, "shield.glb"), export_format="GLB", export_yup=True, export_apply=True, export_image_format="AUTO", export_jpeg_quality=88)


def icon():
    scale = 4
    w, h = 78, 134
    picture = Image.new("L", (w * scale, h * scale), 0)
    draw = ImageDraw.Draw(picture)
    unit = (h - 4) * scale / HEIGHT
    cx, cy = w * scale / 2, h * scale / 2
    def rect(x, z, sx, sz, radius, fill):
        draw.rounded_rectangle([cx + (x - sx / 2) * unit, cy - (z + sz / 2) * unit, cx + (x + sx / 2) * unit, cy - (z - sz / 2) * unit], radius * unit, fill=fill)
    rect(0, 0, WIDTH, HEIGHT, 0.06, 255)
    rect(0, WINDOW_Z, WINDOW_W + 0.06, WINDOW_H + 0.06, 0.03, 0)
    rect(0, WINDOW_Z, WINDOW_W, WINDOW_H, 0.01, 150)
    rect(0, 0.215, WIDTH - 0.08, 0.035, 0, 0)
    for x in (-0.17, 0, 0.17):
        rect(x, -0.19, 0.03, 0.62, 0.01, 0)
    alpha = picture.resize((w, h), Image.LANCZOS)
    white = Image.new("L", (w, h), 255)
    Image.merge("RGBA", (white, white, white, alpha)).save(os.path.join(TARGET, "shield.png"))


def preview(folder):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.cycles.use_denoising = False
    scene.render.resolution_x, scene.render.resolution_y = 560, 900
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.6, 0.68, 0.8, 1)
    scene.world = world
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3
    scene.collection.objects.link(sun)
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    camera.data.lens = 50
    scene.collection.objects.link(camera)
    scene.camera = camera
    for level in (1, 3):
        bpy.data.objects[f"cracks_{level}"].hide_render = True
    for name, place in (("front", (0.7, 2.4, 0.35)), ("back", (0.6, -2.4, 0.3))):
        camera.location = place
        camera.rotation_euler = (Vector((0, 0, 0)) - Vector(place)).to_track_quat("-Z", "Y").to_euler()
        sun.rotation_euler = (Vector((0, 0, 0)) - Vector((place[0] - 2.4, place[1] * 0.8, 2.2))).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(folder, f"shield_{name}.png")
        bpy.ops.render.render(write_still=True)


build()
export()
icon()
if len(sys.argv) > 1:
    preview(sys.argv[1])
