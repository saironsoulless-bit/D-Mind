"""
Сравнение двух тел Roxy в T-позе — корректная нормализация.

Ключевые моменты:
  * bbox считается по РЕАЛЬНЫМ деформированным вершинам (depsgraph),
    а не по bound_box объекта — иначе скайнед-меш даёт неверный размер
  * трансформация применяется только к КОРНЕВЫМ объектам (у мешей
    есть родитель-арматура, иначе масштаб применится дважды)
  * GLB переводится из Y-up в Z-up

Запуск:
  blender --background --factory-startup --python compare_tpose_v3.py -- out_dir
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


def import_body(path, y_up):
    clear()
    if path.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path, use_anim=False, ignore_leaf_bones=False)
    else:
        bpy.ops.import_scene.gltf(filepath=path)

    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    arm = arms[0]

    # сброс позы
    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)

    if y_up:
        # Y-up -> Z-up на корневых объектах
        for o in bpy.data.objects:
            if o.parent is None:
                o.matrix_world = Matrix.Rotation(math.radians(-90), 4, 'X') @ o.matrix_world

    bpy.context.view_layer.update()
    return arm, meshes


def deformed_bbox(meshes):
    """Реальный bbox по деформированным вершинам в мировых координатах."""
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for m in meshes:
        ev = m.evaluated_get(dg)
        try:
            me = ev.to_mesh()
        except Exception:
            continue
        if me is None:
            continue
        mw = ev.matrix_world
        # для скорости берём каждую N-ю вершину
        step = max(1, len(me.vertices) // 3000)
        for i in range(0, len(me.vertices), step):
            pts.append(mw @ me.vertices[i].co)
        ev.to_mesh_clear()
    if not pts:
        return None
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def normalize(meshes, target_h):
    """Масштабирует так, чтобы рост = target_h, ставит на пол, центрирует по X/Y."""
    bb = deformed_bbox(meshes)
    if bb is None:
        return None
    mn, mx = bb
    size = mx - mn
    if size.z < 1e-9:
        return None

    s = target_h / size.z
    cx = (mn.x + mx.x) * 0.5
    cy = (mn.y + mx.y) * 0.5

    M = Matrix.Translation(Vector((-cx, -cy, -mn.z))) @ Matrix.Scale(s, 4)

    # только корневые объекты!
    for o in bpy.data.objects:
        if o.parent is None:
            o.matrix_world = M @ o.matrix_world

    bpy.context.view_layer.update()
    return deformed_bbox(meshes)


def bone_positions(arm, is_fbx):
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


def setup_scene(out_dir, tag, center, height):
    scene = bpy.context.scene
    dist = height * 2.3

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


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out_dir = args[0] if args else os.path.join(ROOT, "Docs", "tpose_v3")
    os.makedirs(out_dir, exist_ok=True)

    TARGET_H = 1.75
    result = {}

    print("[1] FBX...")
    arm, meshes = import_body(FBX_BODY, y_up=False)
    print(f"    костей={len(arm.data.bones)} мешей={len(meshes)}")
    bb = normalize(meshes, TARGET_H)
    if bb:
        mn, mx = bb
        print(f"    нормализовано: H={mx.z-mn.z:.3f} W={mx.x-mn.x:.3f} D={mx.y-mn.y:.3f}")
        result["FBX"] = {"bbox": [[round(v,4) for v in mn], [round(v,4) for v in mx]],
                         "size": [round(v,4) for v in (mx-mn)],
                         "bones": bone_positions(arm, True),
                         "count": len(arm.data.bones)}
        setup_scene(out_dir, "FBX", (mn+mx)*0.5, mx.z-mn.z)

    print("[2] GLB...")
    arm, meshes = import_body(GLB_BODY, y_up=True)
    print(f"    костей={len(arm.data.bones)} мешей={len(meshes)}")
    bb = normalize(meshes, TARGET_H)
    if bb:
        mn, mx = bb
        print(f"    нормализовано: H={mx.z-mn.z:.3f} W={mx.x-mn.x:.3f} D={mx.y-mn.y:.3f}")
        result["GLB"] = {"bbox": [[round(v,4) for v in mn], [round(v,4) for v in mx]],
                         "size": [round(v,4) for v in (mx-mn)],
                         "bones": bone_positions(arm, False),
                         "count": len(arm.data.bones)}
        setup_scene(out_dir, "GLB", (mn+mx)*0.5, mx.z-mn.z)

    if "FBX" in result and "GLB" in result:
        fb, gb = result["FBX"], result["GLB"]
        print("\n" + "=" * 74)
        print("СРАВНЕНИЕ T-ПОЗ (оба приведены к росту 1.75 м)")
        print("=" * 74)
        for tag in ("FBX", "GLB"):
            s = result[tag]["size"]
            print(f"{tag}: рост={s[2]:.3f}  размах={s[0]:.3f}  глубина={s[1]:.3f}  "
                  f"костей={result[tag]['count']}")

        common = sorted(set(fb["bones"]) & set(gb["bones"]))
        diffs = []
        for name in common:
            pf = Vector(fb["bones"][name]); pg = Vector(gb["bones"][name])
            d = pf - pg
            diffs.append({"bone": name, "fbx": fb["bones"][name], "glb": gb["bones"][name],
                          "delta": [round(v,5) for v in d], "dist": round(d.length, 5)})
        result["deltas"] = diffs

        if diffs:
            avg = sum(x["dist"] for x in diffs)/len(diffs)
            result["avg_delta"] = round(avg, 5)
            print(f"\nСопоставлено костей: {len(diffs)}")
            print(f"Среднее расхождение: {avg*100:.1f} см")
            mx_ = max(diffs, key=lambda x: x["dist"])
            print(f"Максимум: {mx_['bone']} = {mx_['dist']*100:.1f} см")

            print("\n--- ОСЕВОЙ СКЕЛЕТ ---")
            for d in diffs:
                if d["bone"] in ["Hips","Spine","Chest","Neck","Head"]:
                    print(f"  {d['bone']:10s} FBX_z={d['fbx'][2]:.3f}  GLB_z={d['glb'][2]:.3f}  "
                          f"Δ={d['dist']*100:6.1f} см")

            print("\n--- РУКИ (T-поза: размах) ---")
            for d in diffs:
                if d["bone"] in ["Left Shoulder","Left Arm","Left Elbow","Left Hand",
                                 "Right Shoulder","Right Arm","Right Elbow","Right Hand"]:
                    print(f"  {d['bone']:16s} FBX_x={d['fbx'][0]:+.3f}  GLB_x={d['glb'][0]:+.3f}  "
                          f"Δ={d['dist']*100:6.1f} см")

            print("\n--- НОГИ ---")
            for d in diffs:
                if d["bone"] in ["Left leg","Left Knee","Left Foot","Left Toe",
                                 "Right leg","Right Knee","Right Foot","Right Toe"]:
                    print(f"  {d['bone']:12s} FBX_z={d['fbx'][2]:.3f}  GLB_z={d['glb'][2]:.3f}  "
                          f"Δ={d['dist']*100:6.1f} см")

    jp = os.path.join(out_dir, "tpose_v3.json")
    with open(jp, 'w', encoding='utf-8') as f:
        json.dump(result, f, ensure_ascii=False, indent=1)
    print(f"\nJSON: {jp}")


main()
