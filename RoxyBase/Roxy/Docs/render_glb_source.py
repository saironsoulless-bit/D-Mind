"""
Рендер оригинала GLB для визуального сравнения с ретаргетом.
Рендерит ту же анимацию, что и в FBX, чтобы сравнить позы бок о бок.

Запуск:
  blender --background --factory-startup --python render_glb_source.py -- out_dir anim_substr frame
"""
import bpy
import sys
import os
import re
from mathutils import Vector

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"


def safe(name):
    n = re.sub(r'[<>:"/\\|?*\x00-\x1f]', '_', name)
    return re.sub(r'_+', '_', n).strip('_ ')[:80] or "a"


def setup():
    scene = bpy.context.scene
    cam_data = bpy.data.cameras.new("C")
    cam = bpy.data.objects.new("C", cam_data)
    scene.collection.objects.link(cam)
    target = Vector((0, 0, 1.0))
    dist = 4.0
    cam.location = target + Vector((dist * 0.75, -dist, dist * 0.35))
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam_data.lens = 50
    scene.camera = cam

    for name, loc, e in (("K", (4, -4, 5), 900), ("F", (-4, -2, 3), 400)):
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = e
        ld.size = 5
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        scene.collection.objects.link(lo)

    bpy.ops.mesh.primitive_plane_add(size=20, location=(0, 0, 0))
    mat = bpy.data.materials.new("Floor")
    mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.18, 0.20, 0.24, 1)
    bpy.context.object.data.materials.append(mat)

    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.06, 0.08, 1)
    scene.world = world

    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 800
    scene.render.resolution_y = 800
    scene.render.image_settings.file_format = 'PNG'


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out_dir = args[0] if args else r"C:\SAIRON\Roxy\Docs\render_glb"
    substr = args[1] if len(args) > 1 else "PounceAntic_Loop"
    frames = [int(x) for x in args[2].split(",")] if len(args) > 2 else [1]

    os.makedirs(out_dir, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=GLB)

    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    if not arm.animation_data:
        arm.animation_data_create()

    acts = [a for a in bpy.data.actions if substr.lower() in a.name.lower()]
    print(f"найдено actions: {len(acts)}")
    if not acts:
        return
    act = acts[0]
    arm.animation_data.action = act
    print(f"рендерим: {act.name}")

    setup()

    for f in frames:
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        p = os.path.join(out_dir, f"GLB_{safe(act.name)}_f{f:03d}.png")
        bpy.context.scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        print("  rendered:", p)


main()
