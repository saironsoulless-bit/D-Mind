# -*- coding: utf-8 -*-
"""
ROM Mobility Test — анимация «тест на подвижность» для гуманоидного рига.

Blender 3.6+ / 4.x.  Scripting -> New -> вставить -> Run Script.
Модель с ригом выделена (или укажи RIG_NAME).

Что делает:
  * каждый сустав по очереди проходит весь диапазон по каждой оси:
    нейтраль -> край -> нейтраль -> другой край -> нейтраль;
  * какие локальные оси отвечают за сгибание / отведение / скрутку, скрипт
    определяет САМ по rest-матрице кости: поворачивает её мысленно вокруг
    каждой оси и смотрит, куда уезжает хвост. Поэтому не важно, Mixamo это,
    Rigify или кастомный скелет с любыми roll — оси подстроятся;
  * знаки подбирает по анатомическим подсказкам: колено гнётся назад,
    локоть вперёд, стопа тянет носок вверх, плечо поднимается, бедро
    отводится наружу;
  * правая сторона идёт со сдвигом фазы относительно левой (волна, а не
    синхронное движение двумя руками);
  * интерполяция AUTO_CLAMPED — кривые не вылетают за заданный диапазон;
  * в конце поза гарантированно возвращается в rest.

Перед первым запуском поставь REPORT_ONLY = True и посмотри таблицу в консоли:
там видно, какую ось и с каким знаком скрипт выбрал для каждого сустава.
Если персонаж смотрит не в -Y (или развернут на 180) — поменяй FORWARD.
"""

import bpy
import math
from mathutils import Vector

# ============================== НАСТРОЙКИ ==============================

RIG_NAME    = None          # None = взять активный объект; или "Armature"
FPS         = 30
HALF        = 8             # кадров на одну полуволну (нейтраль -> край)
PHASE       = 4             # сдвиг фазы левой/правой стороны, кадров
GAP         = 2             # пауза между суставами, кадров
START_FRAME = 1
PROBE_DEG   = 10.0          # угол пробы для калибровки осей
ACTION_NAME = "ROM_Mobility_Test"
REPORT_ONLY = False         # True = только напечатать таблицу, не трогать сцену
EXPORT_FBX  = False         # True = после сборки сохранить FBX рядом с .blend
ONLY_BONES  = []            # [] = все суставы; ["LeftForeArm"] = проверить один

# Куда персонаж смотрит и где у него верх — в ЛОКАЛЬНЫХ осях арматуры.
# Стандартный импорт Mixamo смотрит в -Y. Если анимация «вывернута» — поменяй.
FORWARD = Vector((0.0, -1.0, 0.0))
UP      = Vector((0.0, 0.0, 1.0))

# ======================== АНАТОМИЧЕСКИЕ ДИАПАЗОНЫ ========================
# bones     — имена костей без префикса (mixamorig: ищется сам);
# roles     — диапазоны в градусах, «плюс» = сгибание/отведение по смыслу;
# bend_dir  — куда должен ехать хвост кости при сгибании:
#             front / back / up / down;
# spread_dir— куда уходит хвост при отведении:
#             "up"   — плечо (в T-позе рука уже в стороны, отведение = вверх);
#             "side" — бедро (наружу от средней линии).

JOINTS = [
    # --- позвоночник и шея ---
    dict(bones=["Spine"],  roles={"bend": (-20, 25), "spread": (-15, 15), "twist": (-20, 20)}, bend_dir="front"),
    dict(bones=["Spine1"], roles={"bend": (-20, 25), "spread": (-15, 15), "twist": (-20, 20)}, bend_dir="front"),
    dict(bones=["Spine2"], roles={"bend": (-20, 25), "spread": (-15, 15), "twist": (-20, 20)}, bend_dir="front"),
    dict(bones=["Neck"],   roles={"bend": (-25, 35), "spread": (-25, 25), "twist": (-30, 30)}, bend_dir="front"),
    dict(bones=["Head"],   roles={"bend": (-25, 35), "spread": (-25, 25), "twist": (-30, 30)}, bend_dir="front"),

    # --- плечи / локти / кисти ---
    # Mixamo стоит в T-позе, поэтому плечо уже отведено на 90°:
    # +90 = рука вверх, -45 = рука вниз к корпусу. Для A-позы поставь (-45, 135).
    dict(bones=["LeftArm", "RightArm"],
         roles={"bend": (0, 135), "spread": (-45, 90), "twist": (-70, 70)},
         bend_dir="front", spread_dir="up"),
    dict(bones=["LeftForeArm", "RightForeArm"],
         roles={"bend": (0, 145)}, bend_dir="front"),
    dict(bones=["LeftHand", "RightHand"],
         roles={"bend": (-70, 70), "spread": (-20, 30), "twist": (-90, 90)},
         bend_dir="down"),

    # --- бёдра / колени / стопы ---
    dict(bones=["LeftUpLeg", "RightUpLeg"],
         roles={"bend": (0, 120), "spread": (0, 45), "twist": (-40, 40)},
         bend_dir="front", spread_dir="side"),
    dict(bones=["LeftLeg", "RightLeg"],
         roles={"bend": (0, 135)}, bend_dir="back"),
    dict(bones=["LeftFoot", "RightFoot"],
         roles={"bend": (-50, 20), "spread": (-20, 20)}, bend_dir="up"),
]

ROLE_ORDER = ("bend", "spread", "twist")
DIRS = {
    "front":  FORWARD,
    "back":  -FORWARD,
    "up":     UP,
    "down":  -UP,
}
SIDE = UP.cross(FORWARD).normalized()   # влево от персонажа: +X при взгляде в -Y
AXIS_NAME = ("X", "Y", "Z")


# ================================ УТИЛИТЫ ================================

def pick_rig():
    """Активный объект -> его арматура -> первая арматура в сцене."""
    ob = bpy.context.view_layer.objects.active
    if ob and ob.type == "ARMATURE":
        return ob
    if ob and ob.type == "MESH":
        for m in ob.modifiers:
            if m.type == "ARMATURE" and m.object:
                return m.object
        if ob.parent and ob.parent.type == "ARMATURE":
            return ob.parent
    for o in bpy.context.scene.objects:
        if o.type == "ARMATURE":
            return o
    return None


def resolve_bone(rig, canonical):
    """Находит кость по имени без префикса: mixamorig:LeftArm, mixamorig_LeftArm, LeftArm."""
    if canonical in rig.pose.bones:
        return rig.pose.bones[canonical]
    exact = [pb for pb in rig.pose.bones if pb.name.split(":")[-1] == canonical]
    if len(exact) == 1:
        return exact[0]
    suffix = [pb for pb in rig.pose.bones if pb.name.endswith(canonical)]
    if len(suffix) == 1:
        return suffix[0]
    return None


def bone_basis(pb):
    """Поворот кости в покое: матрица «локальные оси кости -> оси арматуры»."""
    return pb.bone.matrix_local.to_3x3().normalized()


def probe_displacement(pb, axis_index, angle_deg):
    """
    Аналитическая проба: куда уедет хвост кости, если повернуть её на angle_deg
    вокруг локальной оси axis_index. Считаем по rest-матрице кости, а не по
    текущей позе, — результат не зависит от депсграфа, IK и порядка обновлений.
    """
    m = bone_basis(pb)
    axis_local = Vector((0.0, 0.0, 0.0))
    axis_local[axis_index] = 1.0
    world_axis = (m @ axis_local).normalized()

    world_tail = m @ Vector((0.0, pb.bone.length, 0.0))

    ang = math.radians(angle_deg)
    cos_a, sin_a = math.cos(ang), math.sin(ang)
    rotated = (world_tail * cos_a
               + world_axis.cross(world_tail) * sin_a
               + world_axis * (world_axis.dot(world_tail) * (1.0 - cos_a)))
    return rotated - world_tail


def calibrate(pb, bend_dir, spread_dir):
    """
    Раскладывает локальные оси кости по ролям:
      twist  — ось, вокруг которой хвост почти не едет (скрутка вдоль кости);
      bend   — из оставшихся та, что сильнее двигает хвост по подсказке bend_dir;
      spread — оставшаяся.
    Возвращает {роль: (индекс_оси, знак)} или None, если кость не двигается.
    """
    disp = {i: probe_displacement(pb, i, PROBE_DEG) for i in range(3)}

    mags = {i: disp[i].length for i in range(3)}
    max_mag = max(mags.values())
    if max_mag < 1e-9:
        return None

    # ось скрутки — та, вокруг которой хвост кости практически не двигается
    dead = [i for i in range(3) if mags[i] < 0.25 * max_mag]
    twist_axis = min(dead, key=mags.get) if dead else min(mags, key=mags.get)
    rest = [i for i in (0, 1, 2) if i != twist_axis]

    # ось сгибания ищем по той же подсказке, по которой потом берём знак:
    # для стопы это «вверх», для кисти «вниз», для остальных «вперёд».
    # Ничьи разрешаем по величине смещения, иначе выбор зависит от порядка осей.
    bend_hint = DIRS.get(bend_dir) or FORWARD
    bend_axis = max(rest, key=lambda i: (round(abs(disp[i].dot(bend_hint)), 9), mags[i]))
    spread_axis = [i for i in rest if i != bend_axis][0]

    def sign_for(axis, hints):
        """Знак оси, при котором хвост кости едет в сторону первого подходящего hint."""
        if mags[axis] <= 1e-6:
            return 1
        for hint in hints:
            if hint is None:
                continue
            proj = disp[axis].dot(hint)
            if abs(proj) > 0.2 * mags[axis]:
                return 1 if proj > 0 else -1
        return 1              # ни одна подсказка не сработала — оставляем как есть

    bend_sign = sign_for(bend_axis, [DIRS.get(bend_dir)])

    spread_sign = 1
    if spread_dir == "up":
        # плечо: в T-позе рука уже в стороны, поэтому отведение — это подъём
        spread_sign = sign_for(spread_axis, [UP])
    elif spread_dir == "side":
        # бедро: отведение — наружу от средней линии
        side = SIDE if pb.head.dot(SIDE) >= 0 else -SIDE
        spread_sign = sign_for(spread_axis, [side])

    return {
        "bend":   (bend_axis, bend_sign),
        "spread": (spread_axis, spread_sign),
        "twist":  (twist_axis, 1),
    }


def sweep(pb, axis, sign, lo, hi, f0):
    """Нейтраль -> hi -> нейтраль -> lo -> нейтраль."""
    def put(deg, frame):
        pb.rotation_euler[axis] = math.radians(sign * deg)
        pb.keyframe_insert("rotation_euler", index=axis, frame=frame, group=pb.name)

    put(0.0, f0)
    if abs(hi) > 0.5:
        put(hi, f0 + HALF)
    put(0.0, f0 + 2 * HALF)
    if abs(lo) > 0.5:
        put(lo, f0 + 3 * HALF)
    put(0.0, f0 + 4 * HALF)


def action_fcurves(act):
    """Достаёт f-кривые и из старых экшенов, и из слоёных (Blender 4.4+)."""
    try:
        if hasattr(act, "layers") and len(act.layers):
            curves = []
            for layer in act.layers:
                for strip in layer.strips:
                    for bag in getattr(strip, "channelbags", []):
                        curves.extend(bag.fcurves)
            if curves:
                return curves
    except Exception:
        pass
    try:
        return list(act.fcurves)
    except Exception:
        return []


def smooth_curves(act):
    curves = action_fcurves(act)
    for fc in curves:
        for kp in fc.keyframe_points:
            kp.interpolation = "BEZIER"
            kp.handle_left_type = "AUTO_CLAMPED"
            kp.handle_right_type = "AUTO_CLAMPED"
        fc.update()
    return len(curves)


# ================================= СБОРКА =================================

def build_plan(rig):
    plan = []
    missing = []
    for item in JOINTS:
        bones = []
        for name in item["bones"]:
            if ONLY_BONES and name not in ONLY_BONES:
                continue
            pb = resolve_bone(rig, name)
            if pb is None:
                missing.append(name)
                continue
            pb.rotation_mode = "XYZ"
            mapping = calibrate(pb, item.get("bend_dir"), item.get("spread_dir"))
            if mapping is None:
                missing.append(name + " (кость не двигается)")
                continue
            bones.append({"pb": pb, "name": name, "map": mapping})
        if not bones:
            continue
        # правая сторона идёт со сдвигом, левая — ведущая: получается «волна»,
        # а не синхронное движение двумя руками
        offsets = {}
        for i, bone in enumerate(bones):
            # левая половина тела — ведущая, правая догоняет на PHASE кадров
            leading = bone["name"].startswith("Left") or not bone["name"].startswith("Right")
            offsets[bone["name"]] = 0 if leading else PHASE
        if len(bones) == 1:
            offsets[bones[0]["name"]] = 0
        plan.append({
            "bones": bones,
            "roles": item["roles"],
            "offsets": offsets,
            "span": 4 * HALF * len(item["roles"]) + max(offsets.values()) + GAP,
        })
    return plan, missing


def plan_end(plan):
    """Последний кадр анимации: сумма span минус хвостовая пауза."""
    return START_FRAME + sum(item["span"] for item in plan) - GAP


def report(plan, missing, end):
    print("\n" + "=" * 72)
    print("ROM Mobility Test — план анимации")
    print("=" * 72)
    print(f"{'кость':<26}{'роль':<8}{'ось':<5}{'знак':<6}диапазон")
    print("-" * 72)
    for item in plan:
        for bone in item["bones"]:
            for role in ROLE_ORDER:
                if role not in item["roles"]:
                    continue
                axis, sign = bone["map"][role]
                lo, hi = item["roles"][role]
                print(f"{bone['name']:<26}{role:<8}{AXIS_NAME[axis]:<5}"
                      f"{'+' if sign > 0 else '-':<6}{lo:>5} .. {hi:<5}")
    print("-" * 72)
    if missing:
        print("НЕ НАЙДЕНЫ / ПРОПУЩЕНЫ: " + ", ".join(missing))
    frames = end - START_FRAME + 1
    print(f"Кадров: {frames}  ({frames / FPS:.1f} с при {FPS} fps)")
    print("=" * 72 + "\n")


def main():
    rig = bpy.data.objects.get(RIG_NAME) if RIG_NAME else pick_rig()
    if rig is None or rig.type != "ARMATURE":
        print("Арматура не найдена. Выдели модель с ригом и запусти снова.")
        return

    prev_active = bpy.context.view_layer.objects.active
    prev_mode = bpy.context.object.mode if bpy.context.object else "OBJECT"

    bpy.context.view_layer.objects.active = rig
    try:
        if rig.mode != "POSE":
            bpy.ops.object.mode_set(mode="POSE")
    except RuntimeError as exc:
        print(f"Не удалось войти в Pose Mode: {exc}")
        return

    constrained = [pb.name for pb in rig.pose.bones if pb.constraints]
    if constrained:
        print("! На костях есть констрейнты (IK и т.п.): "
              f"{', '.join(constrained[:6])}{' ...' if len(constrained) > 6 else ''}")
        print("  Калибровка по локальным углам может врать — отключи IK или запекай после.\n")

    plan, missing = build_plan(rig)
    end = plan_end(plan)
    report(plan, missing, end)

    if REPORT_ONLY or not plan:
        return

    scene = bpy.context.scene
    scene.render.fps = FPS

    # старый экшен отвязываем и убираем, чтобы повторный запуск не плодил копии
    ad = rig.animation_data or rig.animation_data_create()
    old = ad.action
    ad.action = None
    if old is not None and old.users <= 1:
        try:
            bpy.data.actions.remove(old)
        except Exception:
            pass
    stale = bpy.data.actions.get(ACTION_NAME)
    if stale is not None and stale.users == 0:
        try:
            bpy.data.actions.remove(stale)
        except Exception:
            pass

    # новые ключи сразу с правильными ручками — не надо потом чинить кривые
    try:
        bpy.context.preferences.edit.keyframe_new_interpolation_type = "BEZIER"
        bpy.context.preferences.edit.keyframe_new_handle_type = "AUTO_CLAMPED"
    except Exception:
        pass

    frame = START_FRAME
    for item in plan:
        for role in ROLE_ORDER:
            if role not in item["roles"]:
                continue
            lo, hi = item["roles"][role]
            for bone in item["bones"]:
                axis, sign = bone["map"][role]
                sweep(bone["pb"], axis, sign, lo, hi,
                      frame + item["offsets"][bone["name"]])
            frame += 4 * HALF
        frame += max(item["offsets"].values()) + GAP

    end = frame - GAP
    assert end == plan_end(plan), f"расчёт конца разошёлся: {end} != {plan_end(plan)}"
    scene.frame_start = START_FRAME
    scene.frame_end = end

    act = rig.animation_data.action
    if act:
        act.name = ACTION_NAME
        act.use_fake_user = True
        n = smooth_curves(act)
        print(f"Сглажено f-кривых: {n}")

    scene.frame_set(START_FRAME)

    if EXPORT_FBX:
        try:
            bpy.ops.object.mode_set(mode="OBJECT")
            bpy.ops.object.select_all(action="DESELECT")
            rig.select_set(True)
            bpy.context.view_layer.objects.active = rig
            path = bpy.path.abspath("//rom_mobility_test.fbx")
            bpy.ops.export_scene.fbx(
                filepath=path, use_selection=True, bake_anim=True,
                bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
                bake_anim_force_startend_keying=True,
            )
            print(f"FBX сохранён: {path}")
        except Exception as exc:
            print(f"Экспорт FBX не удался: {exc}")

    # вернуть как было
    try:
        bpy.ops.object.mode_set(mode=prev_mode)
    except RuntimeError:
        pass
    if prev_active is not None:
        bpy.context.view_layer.objects.active = prev_active

    print(f"Готово: кадры {START_FRAME}..{end}, "
          f"{(end - START_FRAME + 1) / FPS:.1f} с. Экшен: {ACTION_NAME}")


main()
