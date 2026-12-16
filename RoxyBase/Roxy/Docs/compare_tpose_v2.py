"""
Сравнение двух тел Roxy в T-позе — с нормализацией трансформаций.

Проблема: GLB импортируется в Y-up и ~100x масштабе (высота 162 ед. против 1.62),
со смещением. Поэтому перед сравнением:
  1. поворачиваем -90° по X (Y-up -> Z-up, как принято в Blender/Unity)
  2. масштабируем так, чтобы рост совпал с FBX
  3. ставим на пол (min Z = 0)
  4. центрируем по X

Затем рендерим оба в одинаковых условиях и меряем расхождение костей.

Запуск:
  blender --background --factory-startup --python compare_tpose_v2.py -- out_dir
"""
import bpy
import sys
import os
import json
import math
from mathutils import Vector, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from roxy_mapping import BONE_MAP

ROOT = r"C:\SAIRON\Roxy"
FBX_BODY = os.path.join(ROOT, "Model", "T-Pose.fbx")
GLB_BODY = os.path.join(ROOT, "Animations", "source", "roxanne_wolf_with_all_of_her_animations.glb")


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_fbx():
    clear()
    bpy.ops.import_scene.fbx(filepath=FBX_BODY, use_anim=False, ignore_leaf_bones=False)
    return ([o for o in bpy.data.objects if o.type == 'ARMATURE'][0],
            [o for o in bpy.data.objects if o.type == 'MESH'])


def import_glb():
    clear()
    bpy.ops.import_scene.gltf(filepath=GLB_BODY)
    return ([o for o in bpy.data.objects if o.type == 'ARMATURE'][0],
            [o for o in bpy.data.objects if o.type == 'MESH'])


def reset_pose(arm):
    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()


def world_bbox(objs):
    pts = []
    for o in objs:
        for c in o.bound_box:
            pts.append(o.matrix_world @ Vector(c))
    if not pts:
        return None
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def normalize_to_height(objs, target_height, y_up=False):
    """Приводит модель к Z-up, заданному росту, ставит на пол, центрирует по X."""
    # 1. Y-up -> Z-up
    if y_up:
        for o in objs:
            o.matrix_world = Matrix.Rotation(math.radians(-90), 4, 'X') @ o.matrix_world
        bpy.context.view_layer.update()

    bb = world_bbox(objs)
    if bb is None:
        return None
    mn, mx = bb
    size = mx - mn
    height = size.z
    if height < 1e-9:
        return None

    s = target_height / height
    cx = (mn.x + mx.x) * 0.5
    cy = (mn.y + mx.y) * 0.5

    for o in objs:
        M = Matrix.Translation(Vector((-cx, -cy, -mn.z))) @ Matrix.Scale(s, 4)
        o.matrix_world = M @ o.matrix_world
    bpy.context.view_layer.update()
    return world_bbox(objs)


def setup_scene(out_dir, tag, center, height):
    scene = bpy.context.scene
    dist = height * 2.4

    cam_data = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam_data.lens = 50
    scene.camera = cam

    for name, loc, e in (("Key", (3, -3, 4), 700), ("Fill", (-3, -2, 2.5), 300),
                         ("Rim", (0, 4, 3), 250)):
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = e
        ld.size = 4
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = (center - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        scene.collection.objects.link(lo)

    bpy.ops.mesh.primitive_plane_add(size=height * 8, location=(center.x, center.y, 0))
    mat = bpy.data.materials.new("Floor")
    mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.16, 0.18, 0.22, 1)
    bpy.context.object.data.materials.append(mat)

    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.06, 0.07, 0.09, 1)
    scene.world = world

    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 700
    scene.render.resolution_y = 900
    scene.render.image_settings.file_format = 'PNG'

    views = {
        "front": center + Vector((0, -dist, 0)),
        "side": center + Vector((dist, 0, 0)),
        "tq": center + Vector((dist * 0.6, -dist * 0.75, dist * 0.10)),
    }
    for vname, loc in views.items():
        cam.location = loc
        cam.rotation_euler = (center - loc).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(out_dir, f"{tag}_{vname}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        print(f"  rendered: {p}")


def bone_positions(arm, is_fbx):
    """Позиции костей в нормализованных мировых координатах."""
    out = {}
    for fbx_name, glb_name in BONE_MAP.items():
        name = fbx_name if is_fbx else glb_name
        if not name:
            continue
        b = arm.data.bones.get(name)
        if b is None:
            continue
        p = arm.matrix_world @ b.head_local
        out[fbx_name] = [round(v, 5) for v in p]
    return out


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out_dir = args[0] if args else os.path.join(ROOT, "Docs", "tpose_v2")
    os.makedirs(out_dir, exist_ok=True)

    TARGET_H = 1.75  # рост, к которому приводим оба тела

    result = {}

    # ---------- FBX ----------
    print("[1] FBX...")
    arm, meshes = import_fbx()
    reset_pose(arm)
    bb = normalize_to_height([arm] + meshes, TARGET_H, y_up=False)
    mn, mx = bb
    print(f"    после нормализации: height={mx.z-mn.z:.3f} width={mx.x-mn.x:.3f} depth={mx.y-mn.y:.3f}")
    result["FBX"] = {
        "bbox": {"min": [round(v,4) for v in mn], "max": [round(v,4) for v in mx],
                 "size": [round(v,4) for v in (mx-mn)]},
        "bones": bone_positions(arm, True),
        "bones_count": len(arm.data.bones),
    }
    setup_scene(out_dir, "FBX", (mn+mx)*0.5, mx.z-mn.z)

    # ---------- GLB ----------
    print("[2] GLB...")
    arm, meshes = import_glb()
    reset_pose(arm)
    bb = normalize_to_height([arm] + meshes, TARGET_H, y_up=True)
    mn, mx = bb
    print(f"    после нормализации: height={mx.z-mn.z:.3f} width={mx.x-mn.x:.3f} depth={mx.y-mn.y:.3f}")
    result["GLB"] = {
        "bbox": {"min": [round(v,4) for v in mn], "max": [round(v,4) for v in mx],
                 "size": [round(v,4) for v in (mx-mn)]},
        "bones": bone_positions(arm, False),
        "bones_count": len(arm.data.bones),
    }
    setup_scene(out_dir, "GLB", (mn+mx)*0.5, mx.z-mn.z)

    # ---------- Анализ ----------
    fb, gb = result["FBX"], result["GLB"]
    print("\n" + "=" * 74)
    print("СРАВНЕНИЕ T-ПОЗ (нормализовано к росту 1.75)")
    print("=" * 74)
    for tag in ("FBX", "GLB"):
        b = result[tag]["bbox"]["size"]
        print(f"{tag}: рост={b[2]:.3f}  размах рук={b[0]:.3f}  глубина={b[1]:.3f}  "
              f"костей={result[tag]['bones_count']}")

    common = sorted(set(fb["bones"]) & set(gb["bones"]))
    diffs = []
    for name in common:
        pf = Vector(fb["bones"][name])
        pg = Vector(gb["bones"][name])
        d = pf - pg
        diffs.append({"bone": name, "fbx": fb["bones"][name], "glb": gb["bones"][name],
                      "delta": [round(v,5) for v in d], "dist": round(d.length, 5)})
    result["deltas"] = diffs

    if diffs:
        avg = sum(x["dist"] for x in diffs)/len(diffs)
        result["avg_delta"] = round(avg, 5)
        print(f"\nСопоставлено костей: {len(diffs)}")
        print(f"Среднее расхождение: {avg*100:.2f} см (при росте 1.75 м)")
        mx_ = max(diffs, key=lambda x: x["dist"])
        print(f"Максимум: {mx_['bone']} = {mx_['dist']*100:.2f} см")

        print("\n--- ОСЕВОЙ СКЕЛЕТ И КОНЕЧНОСТИ ---")
        keys = ["Hips","Spine","Chest","Neck","Head",
                "Left Shoulder","Left Arm","Left Elbow","Left Hand",
                "Left leg","Left Knee","Left Foot","Left Toe"]
        for d in diffs:
            if d["bone"] in keys:
                print(f"  {d['bone']:15s} FBX={str(d['fbx']):26s} GLB={str(d['glb']):26s} "
                      f"Δ={d['dist']*100:6.2f} см")

    jp = os.path.join(out_dir, "tpose_v2.json")
    with open(jp, 'w', encoding='utf-8') as f:
        json.dump(result, f, ensure_ascii=False, indent=1)
    print(f"\nJSON: {jp}")


main()
