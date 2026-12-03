"""
Сравнение тел Roxy в T-позе — нормализация по СКЕЛЕТУ (не по мешу).

Скайнед-меш даёт неверный bbox при масштабировании, поэтому:
  * масштаб считаем по костям: высота скелета = max(z) - min(z) по головам/хвостам
  * камеру ставим по скелету, а не по мешу
  * расхождения костей меряем в единицах роста (доля от 1.0), это надёжнее метров

Запуск:
  blender --background --factory-startup --python compare_tpose_v4.py -- out_dir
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


def load(path, y_up):
    clear()
    if path.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path, use_anim=False, ignore_leaf_bones=False)
    else:
        bpy.ops.import_scene.gltf(filepath=path)

    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]

    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)

    if y_up:
        for o in bpy.data.objects:
            if o.parent is None:
                o.matrix_world = Matrix.Rotation(math.radians(-90), 4, 'X') @ o.matrix_world
    bpy.context.view_layer.update()
    return arm


def skeleton_points(arm):
    """Все головы и хвосты костей в мировых координатах."""
    pts = []
    mw = arm.matrix_world
    for b in arm.data.bones:
        pts.append(mw @ b.head_local)
        pts.append(mw @ b.tail_local)
    return pts


def skel_bbox(arm):
    pts = skeleton_points(arm)
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def normalize_by_skeleton(arm, target_h):
    """Масштабирует корневые объекты так, чтобы высота СКЕЛЕТА = target_h."""
    mn, mx = skel_bbox(arm)
    h = mx.z - mn.z
    if h < 1e-9:
        return None, None
    s = target_h / h
    cx = (mn.x + mx.x) * 0.5
    cy = (mn.y + mx.y) * 0.5
    M = Matrix.Translation(Vector((-cx, -cy, -mn.z))) @ Matrix.Scale(s, 4)
    for o in bpy.data.objects:
        if o.parent is None:
            o.matrix_world = M @ o.matrix_world
    bpy.context.view_layer.update()
    return skel_bbox(arm)


def bone_pos(arm, name):
    b = arm.data.bones.get(name)
    if b is None:
        return None
    return arm.matrix_world @ b.head_local


def render_views(out_dir, tag, arm, height):
    scene = bpy.context.scene
    mn, mx = skel_bbox(arm)
    center = Vector(((mn.x+mx.x)*0.5, (mn.y+mx.y)*0.5, (mn.z+mx.z)*0.5))
    dist = height * 2.4

    cam_data = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam_data.lens = 50
    scene.camera = cam

    for name, loc, e in (("Key", (3, -3, 4), 900), ("Fill", (-3, -2, 2.5), 400),
                         ("Rim", (0, 4, 3), 300)):
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = e
        ld.size = 4
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = (center - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        scene.collection.objects.link(lo)

    bpy.ops.mesh.primitive_plane_add(size=height * 10, location=(center.x, center.y, mn.z))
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
        "tq": center + Vector((dist * 0.6, -dist * 0.78, dist * 0.08)),
    }
    for vname, loc in views.items():
        cam.location = loc
        cam.rotation_euler = (center - loc).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(out_dir, f"{tag}_{vname}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        print(f"  rendered: {p}")


def collect(arm, is_fbx, height):
    """Позиции костей относительно Hips, в долях роста."""
    hips_name = "Hips" if is_fbx else BONE_MAP["Hips"]
    origin = bone_pos(arm, hips_name)
    if origin is None:
        return {}, None

    out = {}
    for fbx_name, glb_name in BONE_MAP.items():
        n = fbx_name if is_fbx else glb_name
        if not n:
            continue
        p = bone_pos(arm, n)
        if p is None:
            continue
        rel = p - origin
        out[fbx_name] = [round(v / height, 5) for v in rel]
    return out, [round(v, 5) for v in origin]


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out_dir = args[0] if args else os.path.join(ROOT, "Docs", "tpose_v4")
    os.makedirs(out_dir, exist_ok=True)

    TARGET_H = 1.75
    result = {}

    for tag, path, y_up in (("FBX", FBX_BODY, False), ("GLB", GLB_BODY, True)):
        print(f"[{tag}] загрузка...")
        arm = load(path, y_up)
        mn, mx = skel_bbox(arm)
        print(f"    скелет до нормализации: H={mx.z-mn.z:.3f} W={mx.x-mn.x:.3f} D={mx.y-mn.y:.3f}")

        bb = normalize_by_skeleton(arm, TARGET_H)
        if bb:
            mn, mx = bb
            h = mx.z - mn.z
            print(f"    скелет после: H={h:.3f} W={mx.x-mn.x:.3f} D={mx.y-mn.y:.3f}")

            bones, hips_origin = collect(arm, tag == "FBX", h)
            result[tag] = {
                "size": [round(mx.x-mn.x,4), round(mx.y-mn.y,4), round(h,4)],
                "bone_count": len(arm.data.bones),
                "bones_rel": bones,
                "hips_world": hips_origin,
            }
            render_views(out_dir, tag, arm, h)

    if "FBX" in result and "GLB" in result:
        fb, gb = result["FBX"], result["GLB"]
        print("\n" + "=" * 78)
        print("T-ПОЗА: СРАВНЕНИЕ СКЕЛЕТОВ (в долях роста, от таза)")
        print("=" * 78)
        for tag in ("FBX", "GLB"):
            s = result[tag]["size"]
            print(f"{tag}: высота={s[2]:.3f}  ширина={s[0]:.3f}  глубина={s[1]:.3f}  "
                  f"костей={result[tag]['bone_count']}")

        common = sorted(set(fb["bones_rel"]) & set(gb["bones_rel"]))
        diffs = []
        for n in common:
            pf = Vector(fb["bones_rel"][n]); pg = Vector(gb["bones_rel"][n])
            d = pf - pg
            diffs.append({"bone": n, "fbx": fb["bones_rel"][n], "glb": gb["bones_rel"][n],
                          "delta": [round(v,5) for v in d], "dist": round(d.length,5)})
        result["deltas"] = diffs

        avg = sum(x["dist"] for x in diffs)/len(diffs)
        result["avg_delta_rel"] = round(avg, 5)
        print(f"\nСопоставлено: {len(diffs)} костей")
        print(f"Среднее расхождение: {avg*100:.1f}% роста")
        mx_ = max(diffs, key=lambda x: x["dist"])
        print(f"Максимум: {mx_['bone']} = {mx_['dist']*100:.1f}% роста")

        groups = {
            "ОСЕВОЙ": ["Hips","Spine","Chest","Neck","Head"],
            "РУКИ": ["Left Shoulder","Left Arm","Left Elbow","Left Hand",
                     "Right Shoulder","Right Arm","Right Elbow","Right Hand"],
            "НОГИ": ["Left leg","Left Knee","Left Foot","Left Toe",
                     "Right leg","Right Knee","Right Foot","Right Toe"],
            "ХВОСТ": ["Tail 1","Tail 2","Tail 3","Tail 4","Tail 5"],
        }
        for gname, members in groups.items():
            print(f"\n--- {gname} ---")
            for d in diffs:
                if d["bone"] in members:
                    print(f"  {d['bone']:16s} FBX={str(d['fbx']):26s} GLB={str(d['glb']):26s} "
                          f"Δ={d['dist']*100:5.1f}%")

    jp = os.path.join(out_dir, "tpose_v4.json")
    with open(jp, 'w', encoding='utf-8') as f:
        json.dump(result, f, ensure_ascii=False, indent=1)
    print(f"\nJSON: {jp}")


main()
