"""
Точный маппинг скелетов Roxy + измерение разницы.

Задача: понять, можно ли ретаргетить 122 анимации с GLB (игровой скелет, 137 костей)
на FBX (нормальный скелет, 99 костей).

Запуск:
  blender --background --factory-startup --python map_and_measure.py -- out.json
"""
import bpy
import sys
import os
import json
import math
from mathutils import Vector

OUT = sys.argv[-1] if sys.argv[-1].endswith('.json') else r"C:\SAIRON\Roxy\Docs\mapping_report.json"
ROOT = r"C:\SAIRON\Roxy"
FBX_BODY = os.path.join(ROOT, "Model", "T-Pose.fbx")
GLB_BODY = os.path.join(ROOT, "Animations", "source", "roxanne_wolf_with_all_of_her_animations.glb")

# ---------------------------------------------------------------
# РУЧНОЙ МАППИНГ: FBX (цель) <- GLB (источник)
# Ключ: имя кости FBX. Значение: имя кости GLB (или None если нет пары).
# ---------------------------------------------------------------
BONE_MAP = {
    # --- осевой скелет ---
    "Hips":  "Root_jnt_03_8",
    "Spine": "Spine_jnt_04_9",
    "Chest": "Spine1_jnt_05_10",
    "Neck":  "Neck_jnt_06_11",
    "Head":  "Head_jnt_07_12",
    "Jaw":   "Jaw_jnt_08_13",

    # --- лицо ---
    "Left EyeBall":       "L_Eye_jnt_011_17",
    "Right EyeBall":      "R_Eye_jnt_015_24",
    "Left Upper EyeLID":  "L_UpperEyelid_jnt_012_19",
    "Left Lower EyeLID":  "L_LowerEyelid_jnt_013_21",
    "Right Upper EyeLID": "R_UpperEyelid_jnt_016_26",
    "Right Lower EyeLID": "R_LowerEyelid_jnt_017_28",

    # --- уши ---
    "Left Ear":       "L_Ear_jnt_018_30",
    "Left Ear Ring":  "L_Earing_jnt_019_31",
    "Right Ear":      "R_Ear_jnt_021_35",
    "Right Ear Ring": "R_Earing_jnt_022_36",

    # --- волосы (FBX: Green/Back, GLB: Front/Hair) ---
    "Green Hair 1": "FrontHairA_jnt_024_40",
    "Green Hair 2": "FrontHairB_jnt_025_41",
    "Green Hair 3": "FrontHairC_jnt_026_42",
    "Green Hair 4": "FrontHairD_jnt_027_43",
    "Back Hair 1":  "HairB_jnt_028_45",
    "Back Hair 2":  "HairC_jnt_029_46",
    "Back Hair 3":  "HairD_jnt_030_47",
    "Back Hair 4":  "HairE_jnt_031_48",

    # --- левая рука ---
    "Left Shoulder": "L_Shoulder_jnt_035_54",
    "Left Arm":      "L_Elbow_jnt_036_55",      # FBX Arm = плечо(верхняя часть)
    "Left Elbow":    "L_Wrist_jnt_037_56",      # FBX Elbow = предплечье
    "Left Hand":     "L_Prop_jnt_038_57",       # хвост цепочки кисти

    # --- правая рука ---
    "Right Shoulder": "R_Shoulder_jnt_051_79",
    "Right Arm":      "R_Elbow_jnt_052_80",
    "Right Elbow":    "R_Wrist_jnt_053_81",
    "Right Hand":     "R_Prop_jnt_054_82",

    # --- пальцы: FBX 3 сегмента, GLB 2 сегмента ---
    "Left Pinky 1":  "L_PinkyA_jnt_039_59",
    "Left Pinky 2":  "L_PinkyB_jnt_040_60",
    "Left Pinky 3":  None,
    "Left Middle 1": "L_MiddleA_jnt_041_62",
    "Left Middle 2": "L_MiddleB_jnt_042_63",
    "Left Middle 3": None,
    "Left Index 1":  "L_IndexA_jnt_043_65",
    "Left Index 2":  "L_IndexB_jnt_044_66",
    "Left Index 3":  None,
    "Left Thumb 1":  "L_ThumbA_jnt_045_68",
    "Left Thumb 2":  "L_ThumbB_jnt_046_69",
    "Left Thumb 3":  None,
    "Left Ring 1":   "L_MiddleA_jnt_041_62",   # GLB не имеет ring -> fallback
    "Left Ring 2":   "L_MiddleB_jnt_042_63",
    "Left Ring 3":   None,

    "Right Pinky 1":  "R_PinkyA_jnt_055_84",
    "Right Pinky 2":  "R_PinkyB_jnt_056_85",
    "Right Pinky 3":  None,
    "Right Middle 1": "R_MiddleA_jnt_057_87",
    "Right Middle 2": "R_MiddleB_jnt_058_88",
    "Right Middle 3": None,
    "Right Index 1":  "R_IndexA_jnt_059_90",
    "Right Index 2":  "R_IndexB_jnt_060_91",
    "Right Index 3":  None,
    "Right Thumb 1":  "R_ThumbA_jnt_061_93",
    "Right Thumb 2":  "R_ThumbB_jnt_062_94",
    "Right Thumb 3":  None,
    "Right Ring 1":   "R_MiddleA_jnt_057_87",
    "Right Ring 2":   "R_MiddleB_jnt_058_88",
    "Right Ring 3":   None,

    # --- ноги: FBX "leg"=бедро, "Knee"=голень, "Foot"=стопа ---
    "Left leg":   "L_UpperLeg_jnt_066_102",
    "Left Knee":  "L_Knee_jnt_067_103",
    "Left Foot":  "L_Ankle_jnt_068_104",
    "Left Toe":   "L_Toe_jnt_069_105",

    "Right leg":  "R_UpperLeg_jnt_072_111",
    "Right Knee": "R_Knee_jnt_073_112",
    "Right Foot": "R_Ankle_jnt_074_113",
    "Right Toe":  "R_Toe_jnt_075_114",

    # --- хвост: FBX Tail 1-5, GLB TailBase,B-F ---
    "Tail 1": "TailBase_jnt_079_122",
    "Tail 2": "TailB_jnt_080_123",
    "Tail 3": "TailC_jnt_081_124",
    "Tail 4": "TailD_jnt_082_125",
    "Tail 5": "TailE_jnt_083_126",
}


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def load(path):
    clear()
    ext = os.path.splitext(path)[1].lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path, use_anim=True, ignore_leaf_bones=False)
    else:
        bpy.ops.import_scene.gltf(filepath=path)
    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    return arms[0] if arms else None


def bone_dict(arm):
    d = {}
    for b in arm.data.bones:
        d[b.name] = {
            "len": b.length,
            "head_local": Vector(b.head_local),
            "tail_local": Vector(b.tail_local),
            "parent": b.parent.name if b.parent else None,
        }
    return d


def main():
    print("[1] Загрузка FBX...")
    fa = load(FBX_BODY)
    fbx = bone_dict(fa)
    fbx_mesh = [o for o in bpy.data.objects if o.type == 'MESH']
    fbx_dim = None
    if fbx_mesh:
        bb = [fbx_mesh[0].matrix_world @ Vector(c) for c in fbx_mesh[0].bound_box]
        mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
        mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
        fbx_dim = {"min": list(mn), "max": list(mx), "size": list(mx - mn)}

    print("[2] Загрузка GLB...")
    ga = load(GLB_BODY)
    glb = bone_dict(ga)
    glb_mesh = [o for o in bpy.data.objects if o.type == 'MESH']
    glb_dim = None
    if glb_mesh:
        bb = [glb_mesh[0].matrix_world @ Vector(c) for c in glb_mesh[0].bound_box]
        mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
        mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
        glb_dim = {"min": list(mn), "max": list(mx), "size": list(mx - mn)}

    # ---- проверка маппинга ----
    missing_fbx, missing_glb = [], []
    pairs = []
    for fname, gname in BONE_MAP.items():
        if fname not in fbx:
            missing_fbx.append(fname)
            continue
        if gname is None:
            pairs.append({"fbx": fname, "glb": None, "status": "no_glb_counterpart"})
            continue
        if gname not in glb:
            missing_glb.append((fname, gname))
            continue
        fb, gb = fbx[fname], glb[gname]
        ratio = fb["len"] / gb["len"] if gb["len"] > 1e-9 else 0.0
        pairs.append({
            "fbx": fname, "glb": gname, "status": "ok",
            "fbx_len": round(fb["len"], 5),
            "glb_len": round(gb["len"], 5),
            "len_ratio": round(ratio, 4),
            "fbx_parent": fb["parent"],
            "glb_parent": gb["parent"],
        })

    ok = [p for p in pairs if p["status"] == "ok"]
    ratios = [p["len_ratio"] for p in ok if p["len_ratio"] > 0]
    ratios.sort()
    med = ratios[len(ratios)//2] if ratios else 0
    mean = sum(ratios)/len(ratios) if ratios else 0

    # кости FBX без пары
    mapped_fbx = set(p["fbx"] for p in pairs)
    unmapped_fbx = sorted(set(fbx) - mapped_fbx)
    mapped_glb = set(p["glb"] for p in pairs if p["glb"])
    unmapped_glb = sorted(set(glb) - mapped_glb)

    # GLB: сколько костей реально анимируется
    helper = [g for g in unmapped_glb if any(k in g.lower() for k in
              ("jiggle", "ik_tracking", "pv__tracking", "_prop_", "jumpscare", "world_prop",
               "gltf_created", "_rootjoint"))]

    report = {
        "fbx": {"file": FBX_BODY, "bones": len(fbx), "dimensions": fbx_dim},
        "glb": {"file": GLB_BODY, "bones": len(glb), "dimensions": glb_dim},
        "pairs": pairs,
        "stats": {
            "mapped_ok": len(ok),
            "no_counterpart": len([p for p in pairs if p["status"] == "no_glb_counterpart"]),
            "missing_fbx": missing_fbx,
            "missing_glb": missing_glb,
            "unmapped_fbx": unmapped_fbx,
            "unmapped_glb_helpers": helper,
            "unmapped_glb_real": [g for g in unmapped_glb if g not in helper],
            "len_ratio_median": round(med, 4),
            "len_ratio_mean": round(mean, 4),
            "len_ratio_min": round(min(ratios), 4) if ratios else 0,
            "len_ratio_max": round(max(ratios), 4) if ratios else 0,
        },
    }

    with open(OUT, 'w', encoding='utf-8') as f:
        json.dump(report, f, ensure_ascii=False, indent=1)

    # ---- вывод ----
    print("\n" + "=" * 78)
    print("МАППИНГ СКЕЛЕТОВ И РАЗМЕРЫ")
    print("=" * 78)
    print(f"FBX: {len(fbx)} костей   GLB: {len(glb)} костей")
    if fbx_dim:
        print(f"FBX габарит: {[round(v,3) for v in fbx_dim['size']]}")
    if glb_dim:
        print(f"GLB габарит: {[round(v,3) for v in glb_dim['size']]}")
    if fbx_dim and glb_dim:
        s = [round(fbx_dim['size'][i]/glb_dim['size'][i], 3) for i in range(3) if glb_dim['size'][i] > 1e-6]
        print(f"Масштаб FBX/GLB по осям: {s}")

    print(f"\nСопоставлено костей: {len(ok)}")
    print(f"Без пары в GLB (концевые сегменты пальцев и пр.): "
          f"{report['stats']['no_counterpart']}")
    print(f"Костей FBX вообще не в маппинге: {len(unmapped_fbx)} -> {unmapped_fbx}")
    print(f"Костей GLB не в маппинге: {len(unmapped_glb)} "
          f"(служебных: {len(helper)})")

    print(f"\nОТНОШЕНИЕ ДЛИН КОСТЕЙ FBX/GLB:")
    print(f"  медиана = {med:.3f}   среднее = {mean:.3f}   "
          f"min = {min(ratios):.3f}   max = {max(ratios):.3f}")

    print("\n--- ДЕТАЛИ ПО КОСТЯМ (осевые и конечности) ---")
    key_bones = ["Hips", "Spine", "Chest", "Neck", "Head",
                 "Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
                 "Left leg", "Left Knee", "Left Foot", "Left Toe",
                 "Tail 1", "Tail 5"]
    for p in pairs:
        if p["fbx"] in key_bones and p["status"] == "ok":
            print(f"  {p['fbx']:16s} FBX={p['fbx_len']:8.4f}  "
                  f"GLB={p['glb_len']:8.4f}  ratio={p['len_ratio']:7.3f}")

    print(f"\nJSON: {OUT}")


main()
