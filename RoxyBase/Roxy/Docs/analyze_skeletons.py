"""
Анализ скелетов Roxy: FBX (T-Pose + анимации) против GLB (игровая модель).
Запуск:
  blender --background --factory-startup --python analyze_skeletons.py -- <out.json>

Пишет JSON с костями, иерархией, rest-позой и списком анимаций для каждого файла,
плюс автоматический маппинг костей FBX -> GLB.
"""
import bpy
import sys
import os
import json
import re

OUT = sys.argv[-1] if sys.argv[-1].endswith('.json') else r"C:\SAIRON\Roxy\Docs\skeleton_report.json"

ROOT = r"C:\SAIRON\Roxy"
FBX_BODY = os.path.join(ROOT, "Model", "T-Pose.fbx")
GLB_BODY = os.path.join(ROOT, "Animations", "source", "roxanne_wolf_with_all_of_her_animations.glb")
FBX_ANIM_DIR = os.path.join(ROOT, "Animations")


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def armature_report(label, filepath):
    """Импортирует файл и возвращает описание арматуры + анимаций."""
    clear_scene()

    ext = os.path.splitext(filepath)[1].lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=filepath, use_anim=True, ignore_leaf_bones=False)
    elif ext == ".glb":
        bpy.ops.import_scene.gltf(filepath=filepath)
    else:
        raise ValueError(f"unsupported: {ext}")

    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']

    report = {
        "label": label,
        "file": filepath,
        "armatures": [],
        "meshes": [],
        "actions": [],
    }

    for m in meshes:
        report["meshes"].append({
            "name": m.name,
            "verts": len(m.data.vertices),
            "polys": len(m.data.polygons),
            "vgroups": len(m.vertex_groups),
            "modifiers": [mo.type for mo in m.modifiers],
            "shape_keys": len(m.data.shape_keys.key_blocks) if m.data.shape_keys else 0,
        })

    for arm in arms:
        bones = []
        for b in arm.data.bones:
            bones.append({
                "name": b.name,
                "parent": b.parent.name if b.parent else None,
                "head": [round(v, 5) for v in b.head_local],
                "tail": [round(v, 5) for v in b.tail_local],
                "length": round(b.length, 5),
                "connected": b.use_connect,
            })

        # иерархия в виде дерева
        tree = {}
        for b in bones:
            tree.setdefault(b["parent"], []).append(b["name"])

        report["armatures"].append({
            "name": arm.name,
            "bone_count": len(bones),
            "bones": bones,
            "root_bones": tree.get(None, []),
            "scale": [round(v, 5) for v in arm.scale],
            "matrix_world_translation": [round(v, 5) for v in arm.matrix_world.translation],
        })

    for act in bpy.data.actions:
        fr = act.frame_range
        report["actions"].append({
            "name": act.name,
            "frames": [round(fr[0], 2), round(fr[1], 2)],
            "fcurves": len(act.fcurves),
            "bones_animated": len(set(fc.data_path for fc in act.fcurves)),
        })

    return report


def norm_bone(name):
    """Нормализует имя кости для сравнения: убирает префиксы рига и числовые суффиксы."""
    n = name
    # GLB: "Spine_jnt_04_9" -> "Spine"
    n = re.sub(r'_jnt_\d+_\d+$', '', n)
    n = re.sub(r'_jnt_\d+$', '', n)
    n = re.sub(r'_jnt$', '', n)
    n = re.sub(r'_end_\d+$', '_end', n)
    n = re.sub(r'_end$', '', n)
    # убрать служебные префиксы
    n = re.sub(r'^(GLTF_created_\d+_|_rootJoint_\d+_|RIG_[A-Za-z_]+_|mixamorig[:_]?)', '', n)
    n = re.sub(r'^C_', '', n)
    n = n.strip('_').lower()
    return n


def main():
    result = {"fbx_body": None, "glb_body": None, "fbx_animations": [], "mapping": None}

    # --- 1. FBX тело (T-Pose) ---
    print("[1/3] Анализ FBX тела...")
    result["fbx_body"] = armature_report("FBX T-Pose body", FBX_BODY)

    # --- 2. GLB тело со всеми анимациями ---
    print("[2/3] Анализ GLB...")
    result["glb_body"] = armature_report("GLB game body", GLB_BODY)

    # --- 3. FBX анимации ---
    print("[3/3] Анализ FBX анимаций...")
    fbx_files = sorted(f for f in os.listdir(FBX_ANIM_DIR)
                       if f.lower().endswith('.fbx'))
    for f in fbx_files:
        p = os.path.join(FBX_ANIM_DIR, f)
        print("   -", f)
        try:
            result["fbx_animations"].append(armature_report(f, p))
        except Exception as e:
            result["fbx_animations"].append({"label": f, "error": str(e)})

    # --- 4. Маппинг костей ---
    def bone_set(rep):
        names = []
        for a in rep.get("armatures", []):
            names.extend(b["name"] for b in a["bones"])
        return names

    fbx_names = bone_set(result["fbx_body"])
    glb_names = bone_set(result["glb_body"])

    fbx_norm = {norm_bone(n): n for n in fbx_names}
    glb_norm = {norm_bone(n): n for n in glb_names}

    common = sorted(set(fbx_norm) & set(glb_norm))
    only_fbx = sorted(set(fbx_norm) - set(glb_norm))
    only_glb = sorted(set(glb_norm) - set(fbx_norm))

    result["mapping"] = {
        "fbx_bone_count": len(fbx_names),
        "glb_bone_count": len(glb_names),
        "matched": len(common),
        "fbx_only": only_fbx,
        "glb_only": only_glb,
        "pairs": [{"fbx": fbx_norm[k], "glb": glb_norm[k], "norm": k} for k in common],
    }

    with open(OUT, 'w', encoding='utf-8') as f:
        json.dump(result, f, ensure_ascii=False, indent=1)

    # краткий отчёт в консоль
    print("\n" + "=" * 66)
    print("ИТОГ")
    print("=" * 66)
    for key in ("fbx_body", "glb_body"):
        r = result[key]
        arms = r.get("armatures", [])
        print(f"{r['label']:22s}: armatures={len(arms)} "
              f"bones={arms[0]['bone_count'] if arms else 0} "
              f"meshes={len(r['meshes'])} actions={len(r['actions'])}")
    print(f"FBX анимаций: {len(result['fbx_animations'])}")
    m = result["mapping"]
    print(f"Костей FBX={m['fbx_bone_count']}  GLB={m['glb_bone_count']}  "
          f"совпало={m['matched']}  только FBX={len(m['fbx_only'])}  только GLB={len(m['glb_only'])}")
    print(f"\nТолько в FBX: {', '.join(m['fbx_only'][:40])}")
    print(f"\nТолько в GLB: {', '.join(m['glb_only'][:40])}")
    print(f"\nJSON: {OUT}")


main()
