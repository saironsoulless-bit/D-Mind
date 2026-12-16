"""
Ретаргет анимаций Roxy: GLB (137 костей, 122 анимации) -> FBX (99 костей).

МАТЕМАТИКА (канонический rotation-only ретаргет)
================================================
Каждая кость обрабатывается независимо. Берём локальную дельту поворота
источника B_s (matrix_basis) и переводим её в систему координат цели
сопряжением через rest-матрицы:

    B_t = R_t^-1 @ ( R_s @ B_s @ R_s^-1 ) @ R_t

где R_s, R_t — rest-матрицы кости в пространстве арматуры (bone.matrix_local).

Смысл: R_s @ B_s @ R_s^-1 — это поворот в пространстве арматуры источника.
Затем R_t^-1 @ (...) @ R_t переводит его в локальную систему цели.
Формула не зависит от иерархии, пропорций и порядка обхода костей.

Запуск:
  blender --background --factory-startup --python retarget_roxy.py -- \
      --out <file.blend> [--limit N] [--only "Idle,Run"] [--fps 30]
"""
import bpy
import sys
import os
import math
from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from roxy_mapping import BONE_MAP

ROOT = r"C:\SAIRON\Roxy"
FBX_BODY = os.path.join(ROOT, "Model", "T-Pose.fbx")
GLB_BODY = os.path.join(ROOT, "Animations", "source", "roxanne_wolf_with_all_of_her_animations.glb")
DEFAULT_OUT = os.path.join(ROOT, "Animations", "retargeted", "Roxy_Retargeted.blend")


def parse_args():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    opts = {"out": DEFAULT_OUT, "limit": None, "only": None}
    i = 0
    while i < len(args):
        a = args[i]
        if a == "--out" and i + 1 < len(args):
            opts["out"] = args[i + 1]; i += 2
        elif a == "--limit" and i + 1 < len(args):
            opts["limit"] = int(args[i + 1]); i += 2
        elif a == "--only" and i + 1 < len(args):
            opts["only"] = [s.strip() for s in args[i + 1].split(",") if s.strip()]; i += 2
        else:
            i += 1
    return opts


def load_glb():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=GLB_BODY)
    return [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]


def load_fbx():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX_BODY, use_anim=True, ignore_leaf_bones=False)
    return [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]


def rest_rot(arm, bone_name):
    """Rest-поворот кости в пространстве арматуры (только вращение)."""
    b = arm.data.bones.get(bone_name)
    if b is None:
        return None
    return b.matrix_local.to_quaternion().copy()


def main():
    opts = parse_args()
    os.makedirs(os.path.dirname(opts["out"]), exist_ok=True)

    print("=" * 70)
    print("РЕТАРГЕТ ROXY: GLB -> FBX  (rotation-only, сопряжение)")
    print("=" * 70)

    # ---------- 1. Источник ----------
    print("\n[1] Загрузка GLB (источник)...")
    src = load_glb()
    src_bones = {b.name for b in src.data.bones}
    actions = list(bpy.data.actions)
    print(f"    костей: {len(src_bones)}, анимаций: {len(actions)}")

    pairs = {f: g for f, g in BONE_MAP.items() if g and g in src_bones}
    print(f"    пар для ретаргета: {len(pairs)}")

    src_rest = {g: rest_rot(src, g) for g in pairs.values()}

    # ---------- 2. Сбор локальных дельт ----------
    print("\n[2] Сбор локальных поворотов источника...")
    if not src.animation_data:
        src.animation_data_create()

    selected = actions
    if opts["only"]:
        pats = [p.lower() for p in opts["only"]]
        selected = [a for a in actions if any(p in a.name.lower() for p in pats)]
    if opts["limit"]:
        selected = selected[:opts["limit"]]
    print(f"    выбрано анимаций: {len(selected)}")

    captured = {}
    for idx, act in enumerate(selected, 1):
        src.animation_data.action = act
        fr = act.frame_range
        f0, f1 = int(math.floor(fr[0])), int(math.ceil(fr[1]))
        if f1 <= f0:
            f1 = f0 + 1

        frames = list(range(f0, f1 + 1))
        n = len(frames)
        if n > 600:
            step = max(1, n // 600)
            frames = sorted(set(frames[::step] + [frames[-1]]))

        pose_data = {}
        for f in frames:
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            m = {}
            for fbx_name, glb_name in pairs.items():
                pb = src.pose.bones.get(glb_name)
                if pb is not None:
                    m[glb_name] = pb.matrix_basis.to_quaternion().copy()
            pose_data[f - f0] = m

        captured[act.name] = pose_data
        if idx % 10 == 0 or idx == len(selected):
            print(f"    {idx}/{len(selected)}: {act.name[:52]} ({len(frames)} кадров)")

    # ---------- 3. Цель ----------
    print("\n[3] Загрузка FBX (цель)...")
    tgt = load_fbx()
    tgt_bones = {b.name for b in tgt.data.bones}
    print(f"    костей: {len(tgt_bones)}")

    pairs = {f: g for f, g in pairs.items() if f in tgt_bones}
    print(f"    пар после проверки цели: {len(pairs)}")

    tgt_rest = {f: rest_rot(tgt, f) for f in pairs}
    for pb in tgt.pose.bones:
        pb.rotation_mode = 'QUATERNION'

    if not tgt.animation_data:
        tgt.animation_data_create()

    # ---------- 4. Ретаргет ----------
    print("\n[4] Ретаргет (сопряжение через rest)...")
    made = 0
    for act_name, pose_data in captured.items():
        offsets = sorted(pose_data.keys())
        if not offsets:
            continue

        new_act = bpy.data.actions.new(name="RT_" + act_name[:56])
        new_act.use_fake_user = True
        tgt.animation_data.action = new_act

        # считаем basis по кадрам
        basis_by_frame = {}
        for off in offsets:
            m_src = pose_data[off]
            basis = {}
            for fbx_name, glb_name in pairs.items():
                Bs = m_src.get(glb_name)
                if Bs is None:
                    continue
                Rs = src_rest[glb_name]
                Rt = tgt_rest[fbx_name]
                if Rs is None or Rt is None:
                    continue
                # B_t = R_t^-1 @ (R_s @ B_s @ R_s^-1) @ R_t
                Bt = Rt.inverted() @ (Rs @ Bs @ Rs.inverted()) @ Rt
                basis[fbx_name] = Bt.normalized()
            basis_by_frame[off] = basis

        # запись fcurves
        for fbx_name in pairs.keys():
            pb = tgt.pose.bones.get(fbx_name)
            if pb is None:
                continue
            path = pb.path_from_id("rotation_quaternion")
            curves = []
            for i in range(4):
                fc = new_act.fcurves.find(path, index=i)
                if fc is None:
                    fc = new_act.fcurves.new(path, index=i, action_group=fbx_name)
                curves.append(fc)
            for off in offsets:
                q = basis_by_frame[off].get(fbx_name)
                if q is None:
                    continue
                for i, comp in enumerate((q.w, q.x, q.y, q.z)):
                    kp = curves[i].keyframe_points.insert(off + 1, comp)
                    kp.interpolation = 'BEZIER'

        new_act.frame_range = (1, offsets[-1] + 1)
        made += 1

    print(f"\n[OK] создано actions: {made}")

    # ---------- 5. Сохранение ----------
    tgt.animation_data.action = None
    bpy.ops.wm.save_as_mainfile(filepath=opts["out"])
    print(f"[OK] сохранено: {opts['out']}")
    print(f"     actions в файле: {len(bpy.data.actions)}")


main()
