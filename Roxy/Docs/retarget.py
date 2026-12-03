"""
Ретаргет анимаций Roxy: GLB (игровой скелет, 122 анимации) -> FBX (нормальный скелет).

Принцип: переносим НЕ мировые позиции, а относительные вращения костей
(локальные повороты в пространстве родителя), пересчитанные между разными rest-позами.

Формула ретаргета:
    R_target_local = R_rest_target^-1 * R_world_source_delta * R_rest_target
    где R_world_source_delta = R_rest_source * R_source_local * R_rest_source^-1

Проще и надёжнее — использовать встроенный механизм Blender:
    pose_bone.matrix_basis (локальный поворот относительно rest)
    для сопоставленных костей напрямую.

Запуск:
  blender --background --factory-startup --python retarget.py -- out.blend [--limit N]

Результат: .blend с FBX-скелетом, на который навешаны N ретаргетированных actions.
"""
import bpy
import sys
import os
import json
import re
from mathutils import Quaternion, Matrix, Vector

ROOT = r"C:\SAIRON\Roxy"
FBX_BODY = os.path.join(ROOT, "Model", "T-Pose.fbx")
GLB_BODY = os.path.join(ROOT, "Animations", "source", "roxanne_wolf_with_all_of_her_animations.glb")
OUT_BLEND = r"C:\SAIRON\Roxy\Animations\retargeted\Roxy_Retargeted.blend"
MAPPING_JSON = os.path.join(ROOT, "Docs", "mapping_report.json")

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

# пары FBX <- GLB (только те, где перенос вращения имеет смысл)
from roxy_mapping import BONE_MAP, FLIP_BONES


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_fbx(path):
    clear()
    bpy.ops.import_scene.fbx(filepath=path, use_anim=True, ignore_leaf_bones=False)
    return [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]


def import_glb(path):
    clear()
    bpy.ops.import_scene.gltf(filepath=path)
    return [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]


def quat_of_bone(pose_bone):
    """Локальный поворот кости относительно rest-позы."""
    return pose_bone.matrix_basis.to_quaternion()


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    limit = None
    if "--limit" in args:
        limit = int(args[args.index("--limit") + 1])

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)

    # ---------- 1. Загружаем GLB со всеми анимациями ----------
    print("[1] Загрузка GLB со 122 анимациями...")
    glb_arm = import_glb(GLB_BODY)
    glb_actions = list(bpy.data.actions)
    print(f"    actions: {len(glb_actions)}")
    glb_bone_names = {b.name for b in glb_arm.data.bones}

    # ---------- 2. Собираем сэмплы вращений из GLB ----------
    # Для каждой анимации: для каждой кости -> список (frame, quaternion)
    print("[2] Извлечение вращений из GLB...")
    samples = {}
    for act in glb_actions:
        act_name = act.name
        # назначаем действие
        if not glb_arm.animation_data:
            glb_arm.animation_data_create()
        glb_arm.animation_data.action = act

        fr = act.frame_range
        f0, f1 = int(fr[0]), int(fr[1])
        if f1 <= f0:
            continue

        frames = list(range(f0, f1 + 1))
        per_bone = {}
        for f in frames:
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            for fbx_name, glb_name in BONE_MAP.items():
                if not glb_name or glb_name not in glb_bone_names:
                    continue
                pb = glb_arm.pose.bones.get(glb_name)
                if pb is None:
                    continue
                per_bone.setdefault(fbx_name, []).append((f, quat_of_bone(pb).copy()))
        samples[act_name] = {"frames": (f0, f1), "bones": per_bone}

    print(f"    обработано анимаций: {len(samples)}")

    # ---------- 3. Загружаем FBX-скелет ----------
    print("[3] Загрузка FBX-скелета...")
    fbx_arm = import_fbx(FBX_BODY)
    fbx_bone_names = {b.name for b in fbx_arm.data.bones}
    if not fbx_arm.animation_data:
        fbx_arm.animation_data_create()

    # ---------- 4. Создаём actions на FBX ----------
    print("[4] Создание actions на FBX...")
    made = 0
    names = list(samples.keys())
    if limit:
        names = names[:limit]

    for act_name in names:
        data = samples[act_name]
        per_bone = data["bones"]
        if not per_bone:
            continue

        new_act = bpy.data.actions.new(name="RT_" + act_name[:60])
        fbx_arm.animation_data.action = new_act

        # диапазон кадров
        all_frames = sorted({f for lst in per_bone.values() for f, _ in lst})
        if not all_frames:
            continue
        base = all_frames[0]

        for fbx_name, lst in per_bone.items():
            if fbx_name not in fbx_bone_names:
                continue
            pb = fbx_arm.pose.bones[fbx_name]
            path = pb.path_from_id("rotation_quaternion")
            # 4 fcurve: w,x,y,z
            curves = [new_act.fcurves.new(path, index=i, action_group=fbx_name) for i in range(4)]
            for f, q in lst:
                frame = f - base + 1
                for i, comp in enumerate((q.w, q.x, q.y, q.z)):
                    kp = curves[i].keyframe_points.insert(frame, comp)
                    kp.interpolation = 'BEZIER'

        new_act.frame_range = (1, all_frames[-1] - base + 1)
        made += 1
        if made % 20 == 0:
            print(f"    создано {made}/{len(names)}")

    print(f"[OK] создано actions: {made}")

    # ---------- 5. Сохраняем ----------
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    print(f"[OK] сохранено: {OUT_BLEND}")


main()
