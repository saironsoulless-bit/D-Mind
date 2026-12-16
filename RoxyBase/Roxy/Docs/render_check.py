"""
Визуальная проверка ретаргета: рендерит кадры из .blend с ретаргетированными actions.
Позволяет глазами сравнить позу FBX-скелета с оригиналом GLB.

Запуск:
  blender --background <file.blend> --python render_check.py -- out_dir [--frames 1,10,20]
"""
import bpy
import sys
import os
import math
import re
from mathutils import Vector


def safe_name(name):
    """Убирает символы, недопустимые в именах файлов Windows."""
    n = re.sub(r'[<>:"/\\|?*\x00-\x1f]', '_', name)
    n = re.sub(r'_+', '_', n).strip('_ ')
    return n[:80] or "action"


def parse():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = args[0] if args else r"C:\SAIRON\Roxy\Docs\render_check"
    frames = [1, 15, 30]
    for i, a in enumerate(args):
        if a == "--frames" and i + 1 < len(args):
            frames = [int(x) for x in args[i + 1].split(",")]
    return out, frames


def setup_scene():
    scene = bpy.context.scene

    # --- камера ---
    cam_data = bpy.data.cameras.new("CheckCam")
    cam = bpy.data.objects.new("CheckCam", cam_data)
    scene.collection.objects.link(cam)

    # ищем арматуру и меш, чтобы кадрировать
    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']

    target = Vector((0, 0, 1.0))
    dist = 4.0
    if meshes:
        pts = []
        for m in meshes:
            for c in m.bound_box:
                pts.append(m.matrix_world @ Vector(c))
        if pts:
            mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
            mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
            target = (mn + mx) * 0.5
            size = (mx - mn)
            dist = max(size.x, size.z) * 2.2 + 1.0

    cam.location = target + Vector((dist * 0.75, -dist, dist * 0.35))
    direction = target - cam.location
    cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    cam_data.lens = 50
    scene.camera = cam

    # --- свет ---
    for name, loc, energy in (("Key", (4, -4, 5), 900), ("Fill", (-4, -2, 3), 400)):
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = energy
        ld.size = 5
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        scene.collection.objects.link(lo)

    # --- пол ---
    bpy.ops.mesh.primitive_plane_add(size=20, location=(0, 0, 0))
    plane = bpy.context.object
    mat = bpy.data.materials.new("Floor")
    mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.18, 0.20, 0.24, 1)
    plane.data.materials.append(mat)

    # --- мир ---
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.06, 0.08, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    scene.world = world

    # --- рендер ---
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 800
    scene.render.resolution_y = 800
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.film_transparent = False


def main():
    out_dir, frames = parse()
    os.makedirs(out_dir, exist_ok=True)
    setup_scene()

    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    if not arms:
        print("НЕТ АРМАТУРЫ")
        return
    arm = arms[0]

    if not arm.animation_data:
        arm.animation_data_create()

    acts = [a for a in bpy.data.actions]
    print(f"Арматура: {arm.name}, actions: {len(acts)}")

    for act in acts[:6]:
        arm.animation_data.action = act
        for f in frames:
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            path = os.path.join(out_dir, f"{safe_name(act.name)}_f{f:03d}.png")
            bpy.context.scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
            print("  rendered:", path)


main()
