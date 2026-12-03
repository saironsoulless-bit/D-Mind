"""
Сравнение двух тел Roxy в T-позе (rest pose):
  - FBX  : Roxy/Model/T-Pose.fbx
  - GLB  : игровая модель (rest pose = T-поза)

Рендерит каждое тело в 3 проекциях (спереди, сбоку, 3/4) + измеряет
положения сопоставленных костей в мировых координатах и считает разницу.

Запуск:
  blender --background --factory-startup --python compare_tpose.py -- out_dir
"""
import bpy
import sys
import os
import json
import math
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from roxy_mapping import BONE_MAP

ROOT = r"C:\SAIRON\Roxy"
FBX_BODY = os.path.join(ROOT, "Model", "T-Pose.fbx")
GLB_BODY = os.path.join(ROOT, "Animations", "source", "roxanne_wolf_with_all_of_her_animations.glb")


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_body(path):
    clear()
    ext = os.path.splitext(path)[1].lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path, use_anim=False, ignore_leaf_bones=False)
    else:
        bpy.ops.import_scene.gltf(filepath=path)

    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']

    # --- принудительно rest pose ---
    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
        pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()

    return arm, meshes


def body_bbox(meshes):
    pts = []
    for m in meshes:
        for c in m.bound_box:
            pts.append(m.matrix_world @ Vector(c))
    if not pts:
        return None
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return {"min": [round(v, 4) for v in mn],
            "max": [round(v, 4) for v in mx],
            "size": [round(v, 4) for v in (mx - mn)],
            "center": [round(v, 4) for v in (mn + mx) * 0.5]}


def bone_world(arm, name):
    """Голова кости в мировых координатах (rest pose)."""
    b = arm.data.bones.get(name)
    if b is None:
        return None
    return arm.matrix_world @ b.head_local


def setup_render(out_dir, tag, meshes, arm):
    scene = bpy.context.scene

    bb = body_bbox(meshes)
    center = Vector(bb["center"]) if bb else Vector((0, 0, 1))
    size = max(bb["size"]) if bb else 2.0
    dist = size * 2.6 + 1.0

    cam_data = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam_data.lens = 50
    scene.camera = cam

    for name, loc, e in (("Key", (5, -5, 6), 1200), ("Fill", (-5, -3, 4), 500),
                         ("Rim", (0, 6, 4), 400)):
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = e
        ld.size = 6
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = (center - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        scene.collection.objects.link(lo)

    bpy.ops.mesh.primitive_plane_add(size=size * 8, location=(center.x, center.y, bb["min"][2] if bb else 0))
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
    scene.render.film_transparent = False

    # 3 ракурса: спереди (-Y), сбоку (+X), 3/4
    views = {
        "front": center + Vector((0, -dist, 0)),
        "side":  center + Vector((dist, 0, 0)),
        "three_quarter": center + Vector((dist * 0.65, -dist * 0.75, dist * 0.12)),
    }
    out = {}
    for vname, loc in views.items():
        cam.location = loc
        cam.rotation_euler = (center - loc).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(out_dir, f"{tag}_{vname}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out[vname] = p
        print(f"  rendered: {p}")
    return out


def measure(tag, arm, meshes, out_dir):
    bb = body_bbox(meshes)
    bones = {}
    for fbx_name, glb_name in BONE_MAP.items():
        # для FBX берём fbx_name, для GLB — glb_name
        target = fbx_name if tag == "FBX" else glb_name
        if not target:
            continue
        p = bone_world(arm, target)
        if p is None:
            continue
        bones[fbx_name] = [round(v, 4) for v in p]
    return {"tag": tag, "bbox": bb, "bones": bones}


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out_dir = args[0] if args else os.path.join(ROOT, "Docs", "tpose_compare")
    os.makedirs(out_dir, exist_ok=True)

    result = {}

    print("[1] FBX T-поза...")
    arm, meshes = import_body(FBX_BODY)
    print(f"    арматура={arm.name} костей={len(arm.data.bones)} мешей={len(meshes)}")
    result["FBX"] = measure("FBX", arm, meshes, out_dir)
    setup_render(out_dir, "FBX", meshes, arm)

    print("[2] GLB rest-поза...")
    arm, meshes = import_body(GLB_BODY)
    print(f"    арматура={arm.name} костей={len(arm.data.bones)} мешей={len(meshes)}")
    result["GLB"] = measure("GLB", arm, meshes, out_dir)
    setup_render(out_dir, "GLB", meshes, arm)

    # ---------- анализ ----------
    fb, gb = result["FBX"], result["GLB"]
    print("\n" + "=" * 74)
    print("СРАВНЕНИЕ В T-ПОЗЕ")
    print("=" * 74)
    for tag in ("FBX", "GLB"):
        b = result[tag]["bbox"]
        print(f"{tag}: габарит X={b['size'][0]:.3f} Y={b['size'][1]:.3f} Z={b['size'][2]:.3f}  "
              f"центр={b['center']}")

    if fb["bbox"] and gb["bbox"]:
        s = []
        for i in range(3):
            g = gb["bbox"]["size"][i]
            s.append(round(fb["bbox"]["size"][i] / g, 3) if abs(g) > 1e-6 else None)
        result["scale_fbx_over_glb"] = s
        print(f"Масштаб FBX/GLB по осям X,Y,Z: {s}")

    # разница позиций костей
    common = sorted(set(fb["bones"]) & set(gb["bones"]))
    diffs = []
    for name in common:
        pf = Vector(fb["bones"][name])
        pg = Vector(gb["bones"][name])
        d = pf - pg
        diffs.append({
            "bone": name,
            "fbx": [round(v, 4) for v in pf],
            "glb": [round(v, 4) for v in pg],
            "delta": [round(v, 4) for v in d],
            "dist": round(d.length, 4),
        })
    result["bone_deltas"] = diffs

    print(f"\nСопоставленных костей с координатами: {len(diffs)}")
    if diffs:
        avg = sum(d["dist"] for d in diffs) / len(diffs)
        mx = max(diffs, key=lambda d: d["dist"])
        mn = min(diffs, key=lambda d: d["dist"])
        print(f"Среднее расхождение позиций костей: {avg:.4f}")
        print(f"Максимальное: {mx['bone']} = {mx['dist']:.4f}")
        print(f"Минимальное:  {mn['bone']} = {mn['dist']:.4f}")
        result["delta_avg"] = round(avg, 4)

        print("\n--- ключевые кости ---")
        keys = ["Hips", "Spine", "Chest", "Neck", "Head",
                "Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
                "Right Shoulder", "Right Arm", "Right Elbow", "Right Hand",
                "Left leg", "Left Knee", "Left Foot", "Left Toe",
                "Right leg", "Right Knee", "Right Foot", "Right Toe"]
        for d in diffs:
            if d["bone"] in keys:
                print(f"  {d['bone']:16s} FBX={str(d['fbx']):28s} GLB={str(d['glb']):28s} "
                      f"|Δ|={d['dist']:.3f}")

    jp = os.path.join(out_dir, "tpose_comparison.json")
    with open(jp, 'w', encoding='utf-8') as f:
        json.dump(result, f, ensure_ascii=False, indent=1)
    print(f"\nJSON: {jp}")
    print(f"Рендеры: {out_dir}")


main()
