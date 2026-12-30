"""Builds the vehicles that stand on the maps: models, panes that can break, and their collision.

Usage: python vehicles.py <folder mods/base> [name ...]
Writes assets/vehicles/<name>.glb, one small file for each pane and decor/<name>.json.
"""
import json

from vehicle_kit import *  # noqa: F403
from vehicle_compact import compact
from vehicle_forklift import forklift
from vehicle_lorry import lorry
from vehicle_moped import moped
from vehicle_pickup import pickup
from vehicle_tractor import tractor
from vehicle_truck import truck
from vehicle_van import van
from vehicle_wreck import wreck

# What is behind the material: decides about holes, sparks and sound. Each of them is one surface of the model.
# The paint stays apart, so that the game can give it another colour.
KINDS = {"paint": "paint", "rim": "metal", "alloy": "metal", "block": "metal", "rusty": "metal", "cream": "metal", "trim": "wood", "cast": "metal", "dark_paint": "metal", "planks_x": "wood", "planks_z": "wood", "under": "metal", "steel": "metal", "chrome": "metal", "mirror": "metal", "reflector": "metal", "planks": "wood",
         "rubber": "rubber", "tyre": "rubber"}


def wheels(front, rear, radius, outer, inner=0.18):
    """Rubber and steel, nothing gets through."""
    r = radius * 0.92
    return [("block", s * outer if s < 0 else outer - inner, s * outer + inner if s < 0 else outer, y - r, y + r, 0, radius * 2) for y in (front, rear) for s in (1, -1)]


# Kind and range in x, y and z, with the front towards +Y. The top of an engine is below the sheet around it.
VEHICLES = {
    "compact": (compact, "vehicle.compact", "#3a6a86", [
        ("sheet", -0.82, 0.82, 0.92, 1.98, 0.20, 0.83), ("sheet", -0.82, 0.82, -1.96, 0.92, 0.20, 0.93),
        ("glass", -0.67, 0.67, -1.74, 0.36, 0.93, 1.38), ("glass", -0.70, 0.70, 0.36, 0.74, 0.93, 1.13),
        ("block", -0.36, 0.36, 1.00, 1.72, 0.26, 0.74), *wheels(1.21, -1.265, 0.2875, 0.815)]),
    "van": (van, "vehicle.van", "#a8a69c", [
        ("sheet", -0.92, 0.92, 1.50, 2.38, 0.29, 1.03), ("sheet", -0.92, 0.92, -2.40, 1.50, 0.29, 1.15),
        ("sheet", -0.85, 0.85, -2.33, 0.10, 1.15, 1.95), ("glass", -0.82, 0.82, 0.10, 0.95, 1.15, 1.93), ("glass", -0.84, 0.84, 0.95, 1.36, 1.15, 1.52),
        ("block", -0.42, 0.42, 1.55, 2.15, 0.30, 0.92), *wheels(1.55, -1.37, 0.327, 0.895, 0.2)]),
    "pickup": (pickup, "vehicle.pickup", "#46695c", [
        ("sheet", -0.79, 0.79, 0.90, 2.29, 0.33, 1.02), ("sheet", -0.79, 0.79, -0.42, 0.90, 0.33, 1.05),
        ("glass", -0.70, 0.70, -0.40, 0.46, 1.05, 1.55), ("glass", -0.72, 0.72, 0.46, 0.80, 1.05, 1.28),
        ("sheet", -0.79, 0.79, -2.24, -0.44, 0.40, 0.625), ("sheet", 0.745, 0.805, -2.24, -0.44, 0.625, 1.0), ("sheet", -0.805, -0.745, -2.24, -0.44, 0.625, 1.0),
        ("sheet", -0.745, 0.745, -2.25, -2.19, 0.625, 1.0), ("sheet", -0.745, 0.745, -0.48, -0.44, 0.625, 1.0),
        ("block", -0.32, 0.32, 1.10, 1.88, 0.31, 0.88), *wheels(1.53, -1.24, 0.322, 0.79, 0.17)]),
    "truck": (truck, "vehicle.truck", "#b5652c", [
        ("sheet", -1.03, 1.03, 1.42, 3.04, 0.66, 1.41), ("sheet", -1.03, 1.03, 2.68, 3.14, 0.45, 0.66),
        ("glass", -0.99, 0.99, 1.42, 2.93, 1.41, 2.39),
        ("sheet", -1.11, 1.11, -3.07, 1.27, 0.92, 1.03), ("sheet", 1.06, 1.12, -3.07, 1.27, 1.03, 1.44), ("sheet", -1.12, -1.06, -3.07, 1.27, 1.03, 1.44),
        ("sheet", -1.06, 1.06, -3.07, -3.01, 1.03, 1.44), ("sheet", -1.06, 1.06, 1.21, 1.27, 1.03, 1.64), ("sheet", 0.48, 0.93, -0.23, 0.73, 0.44, 0.82), ("sheet", -0.91, -0.49, 0.46, 0.98, 0.48, 0.82),
        ("block", -0.92, 0.02, -2.80, 0.94, 1.03, 1.24), ("block", -0.44, 0.44, -3.05, 1.42, 0.58, 0.78),
        ("block", -0.36, 0.36, 1.62, 2.90, 0.45, 1.22), *wheels(2.05, -1.45, 0.40, 1.01, 0.215)[:2], *wheels(2.05, -1.45, 0.40, 1.06, 0.44)[2:]]),
    # A load of bales and crates below the canvas stops bullets, as the old model did.
    # Bumper and wings are too high for a jump, so nobody gets onto the canvas.
    "lorry": (lorry, "vehicle.lorry", "#4f7f88", [
        ("sheet", -1.01, 1.01, 0.77, 2.02, 0.76, 1.52), ("glass", -0.97, 0.97, 0.80, 1.96, 1.52, 2.46), ("sheet", -0.60, 0.60, 2.02, 3.10, 0.80, 1.46),
        ("sheet", 0.52, 1.04, 1.88, 3.14, 0.92, 1.15), ("sheet", -1.04, -0.52, 1.88, 3.14, 0.92, 1.15), ("sheet", -1.04, 1.04, 2.98, 3.26, 0.47, 1.15),
        ("sheet", -1.10, 1.10, -3.24, 0.63, 1.02, 2.48), ("block", -1.02, 1.02, -3.16, 0.56, 1.13, 2.40), ("block", -0.44, 0.44, -3.10, 1.90, 0.62, 0.86),
        ("block", 0.66, 1.06, -0.60, 0.42, 0.43, 0.89), ("block", -1.06, -0.66, -0.60, 0.42, 0.43, 0.89), ("sheet", 0.78, 1.02, -2.94, -2.42, 0.70, 0.90), ("sheet", -1.02, -0.78, -2.94, -2.42, 0.70, 0.90),
        ("block", -0.35, 0.35, 1.90, 3.00, 0.55, 1.30), *wheels(2.40, -1.55, 0.47, 0.9925, 0.225)[:2], *wheels(2.40, -1.55, 0.47, 1.0425, 0.46)[2:]]),
    "forklift": (forklift, "vehicle.forklift", "#c8922a", [
        ("block", -0.565, 0.565, -1.79, -0.94, 0.27, 1.03), ("sheet", -0.53, 0.53, -0.94, -0.22, 0.27, 1.0), ("block", -0.36, 0.36, -0.94, -0.28, 0.27, 0.95),
        ("sheet", -0.23, 0.23, -0.87, -0.34, 1.0, 1.50), ("sheet", -0.47, 0.47, 0.35, 0.51, 0.40, 1.08), ("sheet", -0.49, 0.49, -1.11, 0.20, 2.06, 2.12),
        ("block", 0.27, 0.41, 0.51, 0.69, 0.10, 2.15), ("block", -0.41, -0.27, 0.51, 0.69, 0.10, 2.15), ("sheet", -0.52, 0.52, 0.65, 0.735, 0.12, 0.66),
        ("sheet", -0.58, 0.58, 0.745, 1.545, 0.045, 0.18), ("sheet", -0.53, 0.53, 0.765, 1.525, 0.18, 1.06),
        *wheels(0.25, 0.25, 0.335, 0.575, 0.20)[:2], *wheels(-1.35, -1.35, 0.27, 0.54, 0.17)[:2]]),
    # Lower than the compact car, and nothing but a thin roof is left above the doors.
    "wreck": (wreck, "vehicle.wreck", "#6a4128", [
        ("sheet", -0.82, 0.82, 0.92, 1.98, 0.09, 0.74), ("sheet", -0.82, 0.82, -1.96, 0.92, 0.09, 0.82), ("sheet", -0.60, 0.60, -1.60, 0.10, 1.17, 1.24),
        ("block", -0.36, 0.36, 1.00, 1.72, 0.15, 0.63), *wheels(1.21, -1.265, 0.19, 0.80, 0.16)]),
    "moped": (moped, "vehicle.moped", "#8f3226", [
        ("sheet", -0.05, 0.05, 0.31, 0.85, 0.0, 0.58), ("sheet", -0.05, 0.05, -0.86, -0.29, 0.0, 0.62), ("block", -0.11, 0.11, -0.20, 0.22, 0.19, 0.45),
        ("sheet", -0.09, 0.09, -0.86, -0.12, 0.45, 0.82), ("sheet", -0.08, 0.08, 0.27, 0.48, 0.58, 0.96)]),
    "tractor": (tractor, "vehicle.tractor", "#4a6b4a", [
        ("block", -0.20, 0.20, -1.05, 1.42, 0.42, 0.90), ("sheet", -0.27, 0.27, -0.06, 1.41, 0.90, 1.28), ("block", -0.25, 0.25, 1.24, 1.38, 0.74, 1.20),
        ("sheet", -0.24, 0.24, -0.93, -0.52, 0.90, 1.30), ("sheet", 0.44, 0.79, -1.52, -0.13, 1.24, 1.36), ("sheet", -0.79, -0.44, -1.52, -0.13, 1.24, 1.36),
        *wheels(1.0, 1.0, 0.36, 0.70, 0.17)[:2], *wheels(-0.82, -0.82, 0.62, 0.78, 0.30)[:2], ("block", -0.50, 0.50, 0.93, 1.07, 0.43, 0.56)]),
}
# Number plates, in the directions of the game: they hide the ones of the model. See NumberPlates.cs and number_plates.py.
PLATES = {
    "compact": [{"kind": "long", "position": [0.0, 0.48, -2.038]},
                {"kind": "long", "position": [0.0, 0.68, 1.922], "rear": True, "tilt": 3}],
    "van": [{"kind": "long", "position": [0.0, 0.462, -2.4245]},
            {"kind": "long", "position": [-0.35, 0.9, 2.368], "rear": True}],
    "lorry": [{"kind": "long", "position": [0.0, 0.57, -3.282]},
              {"kind": "long", "position": [0.0, 0.9, 3.239], "rear": True}],
    "truck": [{"kind": "long", "position": [0.0, 0.555, -3.168]},
              {"kind": "long", "position": [0.0, 0.8, 3.105], "rear": True}],
    "pickup": [{"kind": "long", "position": [0.0, 0.47, -2.333]},
               {"kind": "long", "position": [-0.36, 0.425, 2.29], "rear": True}],
    "moped": [{"kind": "bike", "position": [0.0, 0.43, 0.905], "rear": True, "tilt": 10}],
    "tractor": [{"kind": "small", "position": [0.0, 0.665, -1.44]},
                {"kind": "small", "position": [-0.59, 1.1, 1.4], "rear": True, "tilt": 30}],
    "forklift": [{"kind": "small", "position": [-0.3, 0.5, 1.785], "rear": True}],
    "wreck": [{"kind": "long", "position": [0.0, 0.36, -1.932], "roll": -4, "burnt": True},
              {"kind": "long", "position": [0.0, 0.6, 1.908], "rear": True, "tilt": 6, "roll": 5, "burnt": True}],
}
SMALL = {"moped"}  # half as sharp pictures are enough


def merged(items):
    bpy.ops.object.select_all(action="DESELECT")
    for item in items:
        item.select_set(True)
    bpy.context.view_layer.objects.active = items[0]
    if len(items) > 1:
        bpy.ops.object.join()
    return items[0]


def alone(item):
    bpy.ops.object.select_all(action="DESELECT")
    item.select_set(True)
    bpy.context.view_layer.objects.active = item


def paint_of(build):
    """The colour of the paint as the game writes it, or None if it cannot be changed."""
    paint = getattr(sys.modules[build.__module__], "PAINT", None) if build is not wreck else None
    return paint and "#" + "".join(f"{round(255 * (12.92 * v if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055)):02x}" for v in paint["color"])


def turned_(p):
    """From the directions of Blender to those of the game."""
    return [round(float(v), 3) for v in (p[0], p[2], -p[1])]


def produce(name, folder):
    build, key, color, boxes = VEHICLES[name]
    reset()
    parts = build().build(name)
    glasses = [i for i in parts if i.name.startswith("glass_") and "lamp" not in i.name]
    lamps = [i for i in parts if i.name.startswith("glass_lamp")]
    for item in glasses + lamps:
        item.hide_render = True
    body = merged([i for i in parts if i not in glasses + lamps])
    # Lenses of round lamps may be part of the body.
    clear = {i for i, slot in enumerate(body.material_slots) if slot.material.get("glass")}
    if clear:
        raise ValueError("glass in the body")
    for slot in body.material_slots:
        slot.material["sockets"] = KINDS.get(slot.material["sockets"], "plastic")
    print(name, triangles(body), "triangles", flush=True)
    bake(body, name, 1024 if name in SMALL else 2048, unfold=False)
    for material in body.data.materials:
        material.use_backface_culling = True
    if lamps:
        lamps[0].material_slots[0].material.name = "lens"
        body = merged([body, *lamps])
    body.name = name
    target = os.path.join(folder, "assets", "vehicles")
    alone(body)
    export(os.path.join(target, f"{name}.glb"), use_selection=True)

    points = np.array([v.co for v in body.data.vertices])
    solids = [{"kind": kind, "center": turned_(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)), "size": [round(x1 - x0, 3), round(z1 - z0, 3), round(y1 - y0, 3)]}
              for kind, x0, x1, y0, y1, z0, z1 in boxes]
    panes = []
    for item in glasses:
        # Around its own middle, so that it can be drawn like everything else that breaks.
        corners = np.array([v.co for v in item.data.vertices])
        low, high = corners.min(0), corners.max(0)
        origin = np.array(((low[0] + high[0]) / 2, (low[1] + high[1]) / 2, low[2]))
        item.data.transform(Matrix.Translation(-origin))
        normal = np.array(sum((f.normal * f.area for f in item.data.polygons), Vector())).astype(float)
        normal /= np.linalg.norm(normal)
        if normal @ (origin - (0, 0, 0.6)) < 0:
            normal = -normal
        part = item.name.removeprefix("glass_")
        item.data.materials[0].name = "glass"
        alone(item)
        export(os.path.join(target, f"{name}_{part}.glb"), use_selection=True)
        size = np.maximum(high - low, 0.03)
        panes.append({"id": part, "model": f"assets/vehicles/{name}_{part}.glb", "position": turned_(origin), "size": [round(float(size[k]), 3) for k in (0, 2, 1)], "out": turned_(normal)})
    size = points.max(0) - points.min(0)
    info = {"id": f"base:{name}", "nameKey": key, "model": f"assets/vehicles/{name}.glb", "size": [round(float(max(b[2] for b in boxes)) * 2, 2), round(max(b[6] for b in boxes), 2), round(float(size[1]), 2)],
            "material": "metal", "color": color, "paint": paint_of(build), "solids": solids, "panes": panes, "plates": PLATES[name]}
    with open(os.path.join(folder, "decor", f"{name}.json"), "w", newline="\n") as file:
        lines_ = json.dumps({k: v for k, v in info.items() if k not in ("solids", "panes", "plates") and v is not None}, indent=2)[:-2]
        rows_ = [f'  "{k}": [\n' + ",\n".join("    " + json.dumps(v) for v in info[k]) + "\n  ]" for k in ("solids", "panes", "plates") if info[k]]
        file.write(lines_ + ",\n" + ",\n".join(rows_) + "\n}\n")


if __name__ == "__main__":
    for wanted in sys.argv[2:] or VEHICLES:
        produce(wanted, os.path.abspath(sys.argv[1]))
