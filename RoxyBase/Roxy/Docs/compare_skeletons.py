"""
Точное сравнение скелетов Roxy: FBX (T-Pose) vs GLB (игровая модель).
Строит реальный маппинг костей и оценивает пригодность для ретаргета.

Запуск:
  blender --background --factory-startup --python compare_skeletons.py -- out.json
"""
import bpy
import sys
import os
import json
import re

OUT = sys.argv[-1] if sys.argv[-1].endswith('.json') else r"C:\SAIRON\Roxy\Docs\skeleton_diff.json"
ROOT = r"C:\SAIRON\Roxy"
FBX_BODY = os.path.join(ROOT, "Model", "T-Pose.fbx")
GLB_BODY = os.path.join(ROOT, "Animations", "source", "roxanne_wolf_with_all_of_her_animations.glb")


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_file(path):
    clear()
    ext = os.path.splitext(path)[1].lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path, use_anim=True, ignore_leaf_bones=False)
    else:
        bpy.ops.import_scene.gltf(filepath=path)
    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    return arms[0] if arms else None


def bones_of(arm):
    out = []
    for b in arm.data.bones:
        out.append({
            "name": b.name,
            "parent": b.parent.name if b.parent else None,
            "head": [round(v, 4) for v in b.head_local],
            "tail": [round(v, 4) for v in b.tail_local],
            "len": round(b.length, 4),
        })
    return out


# ---------- нормализация имён ----------

# GLB: "L_Elbow_jnt_036_55" -> "l_elbow"
GLB_SUFFIX = re.compile(r'_jnt(_end)?(_\d+)*$|_end(_\d+)*$', re.I)

# FBX: "left elbow" -> "l_elbow", "right arm" -> "r_shoulder" (см. таблицу ниже)
FBX_SIDE = [(r'^left\s+', 'l_'), (r'^right\s+', 'r_')]

# Явные соответствия человекочитаемых имён FBX -> именам GLB (после нормализации)
ALIAS = {
    # тело
    'hips': 'root_jnt', 'root': 'root_jnt',
    'spine': 'spine', 'chest': 'spine1', 'neck': 'neck', 'head': 'head',
    'jaw': 'jaw',
    # руки
    'l_shoulder': 'l_shoulder', 'l_arm': 'l_shoulder',
    'l_elbow': 'l_elbow', 'l_forearm': 'l_elbow',
    'l_hand': 'l_wrist', 'l_wrist': 'l_wrist',
    # ноги
    'l_leg': 'l_hip', 'l_hip': 'l_hip',
    'l_knee': 'l_knee',
    'l_foot': 'l_ankle', 'l_ankle': 'l_ankle',
    'l_toe': 'l_toebase',
    # пальцы
    'l_index 1': 'l_indexa', 'l_index 2': 'l_indexb', 'l_index 3': 'l_indexb',
    'l_middle 1': 'l_middlea', 'l_middle 2': 'l_middleb', 'l_middle 3': 'l_middleb',
    'l_pinky 1': 'l_pinkya', 'l_pinky 2': 'l_pinkyb', 'l_pinky 3': 'l_pinkyb',
    'l_ring 1': 'l_ringa', 'l_ring 2': 'l_ringb', 'l_ring 3': 'l_ringb',
    'l_thumb 1': 'l_thumba', 'l_thumb 2': 'l_thumbb', 'l_thumb 3': 'l_thumbb',
    # лицо
    'l_eyeball': 'l_eye', 'r_eyeball': 'r_eye',
    'l_upper eyelid': 'l_uppereyelid', 'l_lower eyelid': 'l_lowereyelid',
    'r_upper eyelid': 'r_uppereyelid', 'r_lower eyelid': 'r_lowereyelid',
    'l_ear': 'l_ear', 'r_ear': 'r_ear',
}


def norm_glb(name):
    n = name
    n = re.sub(r'^GLTF_created_\d+_', '', n)
    n = re.sub(r'^_rootJoint_\d+_', '', n)
    n = re.sub(r'^C_World_jnt_\d+_\d+$', 'root_jnt', n)
    n = GLB_SUFFIX.sub('', n)
    n = re.sub(r'_\d+$', '', n)
    return n.strip('_').lower()


def norm_fbx(name):
    n = name.strip().lower()
    if n in ALIAS:
        return ALIAS[n]
    for pat, rep in FBX_SIDE:
        n = re.sub(pat, rep, n)
    n = n.replace(' ', '_')
    return ALIAS.get(n, n)


def main():
    print("[1] FBX...")
    fbx_arm = import_file(FBX_BODY)
    fbx_bones = bones_of(fbx_arm)
    fbx_mesh_info = [{
        "name": o.name, "verts": len(o.data.vertices), "polys": len(o.data.polygons),
        "vgroups": len(o.vertex_groups),
        "shape_keys": len(o.data.shape_keys.key_blocks) if o.data.shape_keys else 0,
    } for o in bpy.data.objects if o.type == 'MESH']

    print("[2] GLB...")
    glb_arm = import_file(GLB_BODY)
    glb_bones = bones_of(glb_arm)
    glb_mesh_info = [{
        "name": o.name, "verts": len(o.data.vertices), "polys": len(o.data.polygons),
        "vgroups": len(o.vertex_groups),
        "shape_keys": len(o.data.shape_keys.key_blocks) if o.data.shape_keys else 0,
    } for o in bpy.data.objects if o.type == 'MESH']
    glb_actions = [{"name": a.name, "fcurves": len(a.fcurves)} for a in bpy.data.actions]

    # ---- маппинг ----
    fbx_map = {}
    for b in fbx_bones:
        fbx_map.setdefault(norm_fbx(b["name"]), []).append(b["name"])

    glb_map = {}
    for b in glb_bones:
        glb_map.setdefault(norm_glb(b["name"]), []).append(b["name"])

    matched, fbx_only, glb_only = [], [], []
    for k, v in sorted(fbx_map.items()):
        if k in glb_map:
            matched.append({"norm": k, "fbx": v[0], "glb": glb_map[k][0]})
        else:
            fbx_only.append({"norm": k, "fbx": v})
    for k, v in sorted(glb_map.items()):
        if k not in fbx_map:
            glb_only.append({"norm": k, "glb": v})

    # служебные кости GLB (IK / jiggle / tracking) — не нужны для ретаргета
    helper_pat = re.compile(r'(ik|jiggle|tracking|pv_|_pv|jumpscare|prop)', re.I)
    glb_helpers = [g for g in glb_only if helper_pat.search(g["norm"])]
    glb_real_only = [g for g in glb_only if not helper_pat.search(g["norm"])]

    report = {
        "fbx": {"file": FBX_BODY, "bones": len(fbx_bones), "meshes": fbx_mesh_info,
                "bone_list": fbx_bones},
        "glb": {"file": GLB_BODY, "bones": len(glb_bones), "meshes": glb_mesh_info,
                "actions": len(glb_actions), "bone_list": glb_bones},
        "mapping": {
            "matched_count": len(matched),
            "matched": matched,
            "fbx_only_count": len(fbx_only),
            "fbx_only": fbx_only,
            "glb_only_count": len(glb_only),
            "glb_only_real": glb_real_only,
            "glb_only_helpers": glb_helpers,
        },
    }

    with open(OUT, 'w', encoding='utf-8') as f:
        json.dump(report, f, ensure_ascii=False, indent=1)

    print("\n" + "=" * 70)
    print("СРАВНЕНИЕ СКЕЛЕТОВ ROXY")
    print("=" * 70)
    print(f"FBX (T-Pose)   : {len(fbx_bones):3d} костей, меши: {len(fbx_mesh_info)}")
    for m in fbx_mesh_info:
        print(f"                 - {m['name']}: verts={m['verts']} polys={m['polys']} "
              f"vgroups={m['vgroups']} shapekeys={m['shape_keys']}")
    print(f"GLB (игровая)  : {len(glb_bones):3d} костей, меши: {len(glb_mesh_info)}, "
          f"анимаций: {len(glb_actions)}")
    for m in glb_mesh_info:
        print(f"                 - {m['name']}: verts={m['verts']} polys={m['polys']} "
              f"vgroups={m['vgroups']} shapekeys={m['shape_keys']}")

    print(f"\nСОВПАЛО костей: {len(matched)}")
    for m in matched[:60]:
        print(f"   {m['fbx']:22s} <-> {m['glb']}")
    if len(matched) > 60:
        print(f"   ... и ещё {len(matched)-60}")

    print(f"\nТОЛЬКО В FBX ({len(fbx_only)}):")
    print("   " + ", ".join(x["fbx"][0] for x in fbx_only))

    print(f"\nТОЛЬКО В GLB — РЕАЛЬНЫЕ КОСТИ ({len(glb_real_only)}):")
    print("   " + ", ".join(x["glb"][0] for x in glb_real_only))

    print(f"\nТОЛЬКО В GLB — СЛУЖЕБНЫЕ, IK/JIGGLE ({len(glb_helpers)}):")
    print("   " + ", ".join(x["glb"][0] for x in glb_helpers))

    print(f"\nJSON: {OUT}")


main()
