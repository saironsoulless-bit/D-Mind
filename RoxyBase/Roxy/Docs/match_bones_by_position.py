"""
Точное сопоставление костей FBX и GLB ПО ПОЛОЖЕНИЮ, а не по именам.

Проблема: имена сдвинуты, и угадывание «на сегмент» даёт ошибку —
FBX "Left Arm" (верхняя часть руки) может соответствовать не той кости GLB,
из-за чего предплечье выворачивается внутрь.

Здесь: нормализуем оба скелета (рост 1.75, таз в 0, лицом в +Z),
затем для каждой кости FBX ищем ближайшую кость GLB по rest-позиции головы.
Дополнительно печатаем расстояния — они показывают качество пары.
"""
import bpy
import sys
import os
import json
import math
from mathutils import Vector, Matrix

ROOT = r"C:\SAIRON\Roxy"
FBX = os.path.join(ROOT, "Model", "T-Pose.fbx")
GLB = os.path.join(ROOT, "Animations", "source", "roxanne_wolf_with_all_of_her_animations.glb")
OUT = os.path.join(ROOT, "Docs", "bone_match_by_position.json")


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


def heads(arm):
    """Позиции голов костей в мире, нормализованные: таз в 0, рост 1."""
    mw = arm.matrix_world
    d = {}
    for b in arm.data.bones:
        d[b.name] = mw @ b.head_local
    return d


def normalize(d, hip_name):
    """Сдвиг: таз в 0. Масштаб: рост = 1 (по максимальному разбросу Z)."""
    if hip_name not in d:
        return d
    hip = d[hip_name].copy()

    zs = [p.z for p in d.values()]
    height = max(zs) - min(zs)
    if height < 1e-6:
        height = 1.0

    out = {}
    for k, p in d.items():
        out[k] = Vector(((p.x - hip.x) / height,
                         (p.y - hip.y) / height,
                         (p.z - hip.z) / height))
    return out


def main():
    print("[1] FBX...")
    fbx_arm = load(FBX, y_up=False)
    fbx_heads = heads(fbx_arm)
    fbx_norm = normalize(fbx_heads, "Hips")

    print("[2] GLB...")
    glb_arm = load(GLB, y_up=True)
    glb_heads = heads(glb_arm)
    # у GLB таз — Root_jnt_03_8
    glb_norm = normalize(glb_heads, "Root_jnt_03_8")

    print(f"FBX костей: {len(fbx_norm)}, GLB костей: {len(glb_norm)}")

    # --- для каждой FBX-кости ищем ближайшую GLB ---
    matches = []
    used = {}

    for fname, fp in sorted(fbx_norm.items()):
        best, bestd = None, 1e9
        for gname, gp in glb_norm.items():
            d = (fp - gp).length
            if d < bestd:
                bestd, best = d, gname
        matches.append((fname, best, bestd))

    # --- печать ---
    print("\n" + "=" * 82)
    print("СОПОСТАВЛЕНИЕ ПО ПОЛОЖЕНИЮ (расстояние в долях роста)")
    print("=" * 82)
    print(f"{'FBX кость':26s} {'GLB кость':34s} {'расст.':>10s}")

    key_prefixes = ("Hips", "Spine", "Chest", "Neck", "Head", "Jaw",
                    "Left", "Right", "Tail", "Green", "Back")
    shown = 0
    for fname, gname, d in matches:
        if not fname.startswith(key_prefixes):
            continue
        if fname.endswith("_end"):
            continue
        flag = "  <-- ДАЛЕКО" if d > 0.06 else ""
        print(f"{fname:26s} {gname:34s} {d:10.4f}{flag}")
        shown += 1
        if shown > 55:
            break

    # --- отдельно: только конечности, где была проблема ---
    print("\n" + "-" * 82)
    print("КОНЕЧНОСТИ (критично для «вывернутых» рук)")
    print("-" * 82)
    limb = ["Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
            "Right Shoulder", "Right Arm", "Right Elbow", "Right Hand",
            "Left leg", "Left Knee", "Left Foot", "Left Toe",
            "Right leg", "Right Knee", "Right Foot", "Right Toe"]
    for fname, gname, d in matches:
        if fname in limb:
            print(f"  {fname:16s} -> {gname:32s} d={d:.4f}")

    # --- сохраняем ---
    out = {
        "matches": [{"fbx": f, "glb": g, "dist": round(d, 5)} for f, g, d in matches],
    }
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, 'w', encoding='utf-8') as fh:
        json.dump(out, fh, ensure_ascii=False, indent=1)
    print(f"\nJSON: {OUT}")


main()
