# -*- coding: utf-8 -*-
"""
ROM Mobility Test — измерительный протокол подвижности для гуманоидного рига.

Blender 3.6+ / 4.x.  Scripting -> New -> вставить -> Run Script.
Модель с ригом выделена (или укажи RIG_NAME).

ЭТО ИНСТРУМЕНТ, А НЕ КРАСИВАЯ АНИМАЦИЯ.
Задача — прогнать каждый сустав через его анатомический диапазон так, чтобы
результат можно было СВЕРИТЬ с рэгдоллом другого персонажа. Поэтому:

  * старт — T-поза (совпадает с bind-позой рэгдолла: пределы читаются без
    смещения от позы покоя);
  * в каждый момент движется ОДНА ось одного сустава — остальные в нейтрали,
    иначе замер нельзя отнести к конкретной степени свободы;
  * на каждом краю диапазона сустав СТОИТ DWELL кадров: поза удерживается,
    чтобы её поймал сэмплер, а не пролетел между кадрами;
  * левая и правая сторона идут синхронно и зеркально (как в настоящем
    тесте подвижности), без сдвига фазы — сдвиг только мешает сверке;
  * рядом с .blend пишутся манифесты: CSV «кадр → сустав → ось → угол»
    и JSON со сводкой по каждому суставу.

Оси определяются САМИ по rest-матрице кости: скрипт поворачивает кость
мысленно вокруг каждой локальной оси и смотрит, куда уезжает хвост. Поэтому
Mixamo, Rigify и кастомный скелет с любыми roll работают без правки таблицы.

Перед первым запуском поставь REPORT_ONLY = True и посмотри таблицу в консоли.
"""

import bpy
import math
import os
import csv
import json
from mathutils import Vector

# ============================== НАСТРОЙКИ ==============================

RIG_NAME    = None          # None = взять активный объект; или "Armature"
FPS         = 30
START_FRAME = 1

# Тайминг одного захода к краю. Больше DWELL — надёжнее замер.
RAMP        = 6             # кадров на подход к краю (плавно, без рывка)
DWELL       = 10            # кадров удержания НА краю — окно замера
SETTLE      = 4             # кадров в нейтрали между осями
GAP         = 4             # пауза между суставами

PROBE_DEG   = 10.0          # угол пробы для калибровки осей
ACTION_NAME = "ROM_Mobility_Test"
REPORT_ONLY = False         # True = только таблица в консоль, сцену не трогать
EXPORT_FBX  = False         # True = сохранить FBX рядом с .blend
WRITE_MANIFEST = True       # True = писать CSV + JSON рядом с .blend
MANIFEST_DIR = None         # None = рядом с .blend; или папка, например r"D:\ROM"
ONLY_BONES  = []            # [] = все; ["LeftForeArm"] = проверить один

# Куда персонаж смотрит и где у него верх — в ЛОКАЛЬНЫХ осях арматуры.
# Стандартный импорт Mixamo смотрит в -Y. Если анимация «вывернута» — поменяй.
FORWARD = Vector((0.0, -1.0, 0.0))
UP      = Vector((0.0, 0.0, 1.0))

# ======================== АНАТОМИЧЕСКИЕ ДИАПАЗОНЫ ========================
# bones      — имена костей без префикса (mixamorig: ищется сам);
# roles      — диапазоны в градусах, «плюс» = сгибание/отведение по смыслу;
# bend_dir   — куда едет хвост кости при сгибании: front / back / up / down;
# spread_dir — куда уходит хвост при отведении:
#              "up"   — плечо (в T-позе рука уже в стороны, отведение = вверх);
#              "side" — бедро (наружу от средней линии).
#
# Диапазоны — по стандартным таблицам ROM (AAOS) с поправкой на T-позу.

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

# Алиасы имён: каноническое имя (как в таблице JOINTS) -> другие варианты.
# Нужны, потому что один и тот же сустав в разных ригах зовётся по-разному:
#   Mixamo   — LeftForeArm, LeftUpLeg, Spine2
#   Roxy     — "Left Elbow", "Left leg", "Chest"   (пробелы, другие корни)
#   Rigify   — forearm.L, thigh.L, spine.003
#
# ВАЖНО: алиасы — только запасной вариант. Сначала ищется каноническое имя,
# и алиас используется, лишь если он ведёт на СВОБОДНУЮ кость. Иначе, например,
# у Roxy (Spine + Chest) и Spine1, и Spine2 захотели бы «Chest».
ALIASES = {
    "Spine1":      ["Spine1", "spine.001"],
    "Spine2":      ["Spine2", "Chest", "spine.002"],
    "Neck":        ["Neck", "neck.001"],
    "Head":        ["Head", "head.001"],
    "LeftArm":     ["LeftArm", "Left Arm", "upper_arm.L"],
    "RightArm":    ["RightArm", "Right Arm", "upper_arm.R"],
    "LeftForeArm": ["LeftForeArm", "Left Elbow", "Left ForeArm", "forearm.L"],
    "RightForeArm": ["RightForeArm", "Right Elbow", "Right ForeArm", "forearm.R"],
    "LeftHand":    ["LeftHand", "Left Hand", "hand.L"],
    "RightHand":   ["RightHand", "Right Hand", "hand.R"],
    "LeftUpLeg":   ["LeftUpLeg", "Left leg", "Left UpLeg", "thigh.L"],
    "RightUpLeg":  ["RightUpLeg", "Right leg", "Right UpLeg", "thigh.R"],
    "LeftLeg":     ["LeftLeg", "Left Knee", "Left Leg", "shin.L"],
    "RightLeg":    ["RightLeg", "Right Knee", "Right Leg", "shin.R"],
    "LeftFoot":    ["LeftFoot", "Left Foot", "foot.L"],
    "RightFoot":   ["RightFoot", "Right Foot", "foot.R"],
}

# какую степень свободы Unity-шарнира напоминает роль (для сверки с рэгдоллом)
UNITY_HINT = {
    "twist":  "angularX (скрутка вдоль оси шарнира)",
    "bend":   "один из swing (angularY/angularZ)",
    "spread": "другой swing (angularZ/angularY)",
}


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


def resolve_bone(rig, canonical, claimed=None):
    """
    Находит кость по имени без префикса: mixamorig:LeftArm, mixamorig_LeftArm,
    LeftArm, "Left Arm" (Roxy), forearm.L (Rigify).

    claimed — множество уже занятых костей: алиас не должен увести два разных
    сустава на одну и ту же кость.
    """
    claimed = claimed or set()

    def free(pb):
        return pb is not None and pb.name not in claimed

    # 1. каноническое имя, в том числе с префиксом рига
    if canonical in rig.pose.bones and free(rig.pose.bones[canonical]):
        return rig.pose.bones[canonical]
    exact = [pb for pb in rig.pose.bones
             if pb.name.split(":")[-1] == canonical and free(pb)]
    if len(exact) == 1:
        return exact[0]

    # 2. алиасы
    for alias in ALIASES.get(canonical, []):
        if alias in rig.pose.bones and free(rig.pose.bones[alias]):
            return rig.pose.bones[alias]
        cand = [pb for pb in rig.pose.bones
                if pb.name.split(":")[-1] == alias and free(pb)]
        if len(cand) == 1:
            return cand[0]

    # 3. последняя попытка — по окончанию имени
    suffix = [pb for pb in rig.pose.bones if pb.name.endswith(canonical) and free(pb)]
    if len(suffix) == 1:
        return suffix[0]
    return None


def bone_basis(pb):
    """Поворот кости в покое: матрица «локальные оси кости -> оси арматуры»."""
    return pb.bone.matrix_local.to_3x3().normalized()


def bone_dir(pb):
    """Направление кости в покое (единичный вектор)."""
    return (pb.tail - pb.head).normalized()


def probe_axis(pb, axis_index):
    """Мировая ось, вокруг которой крутит локальная ось axis_index."""
    local = Vector((0.0, 0.0, 0.0))
    local[axis_index] = 1.0
    return (bone_basis(pb) @ local).normalized()


def bone_tip_local(pb):
    """
    Где на самом деле заканчивается кость — в её локальных координатах.

    По умолчанию это хвост, (0, length, 0). Но у некоторых ригов кость
    нарисована «наоборот»: у Roxy "Left leg" идёт ВВЕРХ (head 2.58 -> tail 3.62),
    а колено физически на 1.53 — то есть в голове дочерней кости. Если мерить
    по хвосту, сгиб бедра уводит ногу назад вместо вперёд.

    Правило: берём хвост. Если у кости РОВНО ОДИН ребёнок и он лежит ПОЗАДИ
    головы (то есть кость нарисована в обратную сторону) — берём голову
    ребёнка. Больше одного ребёнка (голова: челюсть, волосы, уши) — всегда
    хвост, иначе челюсть выдаст себя за продолжение головы.
    """
    children = list(pb.bone.children)
    if len(children) == 1:
        child = children[0]
        offset = child.head_local - pb.bone.head_local
        along = offset.dot(bone_dir(pb)) if offset.length > 1e-9 else 0.0
        if along < 0.0:
            # кость нарисована в обратную сторону — distal-сустав в ребёнке
            return bone_basis(pb).inverted() @ offset

    return Vector((0.0, pb.bone.length, 0.0))


def probe_displacement(pb, axis_index, angle_deg):
    """
    Куда уедет distal-конец кости, если повернуть её на angle_deg вокруг
    локальной оси axis_index. Считаем по rest-матрице, без депсграфа, —
    результат не зависит от того, обновился ли view_layer, и от IK.
    """
    m = bone_basis(pb)
    world_tip = m @ bone_tip_local(pb)

    local_axis = Vector((0.0, 0.0, 0.0))
    local_axis[axis_index] = 1.0
    world_axis = (m @ local_axis).normalized()

    ang = math.radians(angle_deg)
    cos_a, sin_a = math.cos(ang), math.sin(ang)
    rotated = (world_tip * cos_a
               + world_axis.cross(world_tip) * sin_a
               + world_axis * (world_axis.dot(world_tip) * (1.0 - cos_a)))
    return rotated - world_tip


def plane_of(pb, axis_index, is_twist=False):
    """
    Плоскость, в которой хвост кости описывает дугу, — определяется ОСЬЮ
    ВРАЩЕНИЯ, а не направлением смещения хвоста. Это важно: смещение «вверх»
    бывает и в сагиттальной, и во фронтальной плоскости, поэтому по смещению
    плоскость однозначно не восстановить.

      ось вращения влево-вправо (X)  -> хвост идёт в YZ -> sagittal
      ось вращения вперёд-назад (Y)  -> хвост идёт в XZ -> frontal
      ось вращения вверх-вниз (Z)    -> хвост идёт в XY -> transverse
      ось вдоль самой кости          -> скрутка          -> axial

    ВАЖНО: плоскость считается В T-ПОЗЕ. У локтя в T-позе предплечье ходит
    горизонтально, поэтому он честно «transverse» — а в анатомической стойке
    тот же сгиб был бы сагиттальным. Поэтому основная характеристика сустава
    в манифесте — роль (сгиб/отведение/скрутка), а плоскость — производная
    геометрия конкретной позы.
    """
    if is_twist:
        return "axial"

    ax = probe_axis(pb, axis_index)
    bd = bone_dir(pb)
    if abs(ax.dot(bd)) > 0.7:
        return "axial"
    if abs(ax.dot(SIDE)) > 0.7:
        return "sagittal"
    if abs(ax.dot(FORWARD)) > 0.7:
        return "frontal"
    if abs(ax.dot(UP)) > 0.7:
        return "transverse"
    return "oblique"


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


# ================================ ТАЙМИНГ ================================

def role_window(lo, hi):
    """
    Раскладка одного захода по одной оси — список СЕГМЕНТОВ
    (длительность_кадров, градусы, вид).

    Сегмент заканчивается ключом с указанным углом. У сегмента "hold" угол
    одинаков на входе и на выходе, поэтому кривая на нём плоская — это и есть
    окно замера: DWELL кадров подряд сустав стоит на краю.

    Нейтраль -> подход -> УДЕРЖАНИЕ на hi -> возврат -> нейтраль
             -> подход -> УДЕРЖАНИЕ на lo -> возврат -> нейтраль

    Край, равный нулю, не проигрывается: у колена диапазон 0..135, второй
    край совпадает с нейтралью, гонять его бессмысленно.
    """
    segs = [(SETTLE, 0.0, "neutral")]

    if abs(hi) > 0.5:
        segs += [(RAMP, hi, "ramp"), (DWELL, hi, "hold"),
                 (RAMP, 0.0, "ramp"), (SETTLE, 0.0, "neutral")]
    if abs(lo) > 0.5:
        segs += [(RAMP, lo, "ramp"), (DWELL, lo, "hold"),
                 (RAMP, 0.0, "ramp"), (SETTLE, 0.0, "neutral")]

    if abs(hi) <= 0.5 and abs(lo) <= 0.5:
        segs.append((SETTLE, 0.0, "neutral"))

    return segs, sum(s[0] for s in segs)


def build_timeline(plan):
    """
    Единый источник правды: и ключи, и манифест строятся из этого списка,
    поэтому они не могут разойтись.

    Возвращает (события, последний_кадр).
    Событие с kind="hold" — кадр внутри окна удержания: у него key=False,
    отдельный ключ там не нужен (кривая и так плоская), но в манифесте
    строка есть — сэмплер поймает любой кадр окна.
    """
    events = []
    frame = START_FRAME

    for item in plan:
        for role in ROLE_ORDER:
            if role not in item["roles"]:
                continue
            lo, hi = item["roles"][role]
            segs, span = role_window(lo, hi)

            for bone in item["bones"]:
                axis, sign = bone["map"][role]
                pb = bone["pb"]
                plane = plane_of(pb, axis, role == "twist")
                t = frame

                for dur, deg, kind in segs:
                    start, end = t, t + dur
                    common = {
                        "pb": pb, "bone": pb.name, "canonical": bone["name"],
                        "role": role, "axis": axis, "sign": sign,
                        "deg": deg, "plane": plane, "unity": UNITY_HINT[role],
                    }
                    if kind == "hold":
                        # окно замера: DWELL кадров подряд на одном угле.
                        # Кадр `start` уже занят ключом конца подхода, поэтому
                        # окно начинается со следующего — иначе в манифесте
                        # было бы две строки на один кадр.
                        # Ключ ставим только на выходе окна; кадры внутри —
                        # строки манифеста без ключей.
                        for f in range(start + 1, end + 1):
                            events.append(dict(common, frame=f, kind="hold",
                                               key=(f == end)))
                    else:
                        events.append(dict(common, frame=end, kind=kind, key=True))
                    t = end

            frame += span

        frame += GAP

    return events, frame - GAP


def plan_end(plan):
    """Последний кадр анимации — без прогона всей раскладки."""
    total = sum(role_window(*item["roles"][role])[1]
                for item in plan
                for role in ROLE_ORDER if role in item["roles"])
    return START_FRAME + total + GAP * len(plan) - GAP


# ================================= СБОРКА =================================

def build_plan(rig):
    plan = []
    missing = []
    claimed = set()
    for item in JOINTS:
        bones = []
        for name in item["bones"]:
            if ONLY_BONES and name not in ONLY_BONES:
                continue
            pb = resolve_bone(rig, name, claimed)
            if pb is None:
                missing.append(name)
                continue
            claimed.add(pb.name)
            pb.rotation_mode = "XYZ"
            mapping = calibrate(pb, item.get("bend_dir"), item.get("spread_dir"))
            if mapping is None:
                missing.append(name + " (кость не двигается)")
                continue
            bones.append({"pb": pb, "name": name, "map": mapping})
        if bones:
            plan.append({"bones": bones, "roles": item["roles"]})
    return plan, missing


def report(plan, missing, end):
    print("\n" + "=" * 92)
    print("ROM Mobility Test — измерительный протокол")
    print("=" * 92)
    print(f"{'кость в риге':<24}{'канон':<14}{'роль':<8}{'ось':<5}{'±':<3}"
          f"{'плоскость':<12}диапазон")
    print("-" * 92)
    for item in plan:
        for bone in item["bones"]:
            for role in ROLE_ORDER:
                if role not in item["roles"]:
                    continue
                axis, sign = bone["map"][role]
                lo, hi = item["roles"][role]
                plane = plane_of(bone["pb"], axis, role == "twist")
                print(f"{bone['pb'].name:<24}{bone['name']:<14}{role:<8}"
                      f"{AXIS_NAME[axis]:<5}{'+' if sign > 0 else '-':<3}"
                      f"{plane:<12}{lo:>5} .. {hi:<5}")
    print("-" * 92)

    # что не нашлось и почему — это важнее, чем «всё ок»
    if missing:
        print("НЕ НАЙДЕНЫ (эти суставы в анимацию НЕ вошли):")
        for name in missing:
            print(f"  · {name}")
        print("  Если в риге меньше сегментов позвоночника или другие имена —")
        print("  добавь нужное имя в ALIASES в начале скрипта.")
    else:
        print("Найдены все суставы из таблицы.")

    frames = end - START_FRAME + 1
    print(f"Кадров: {frames}  ({frames / FPS:.1f} с при {FPS} fps)")
    print(f"Удержание на краю: {DWELL} кадров ({DWELL / FPS:.2f} с) — окно замера")
    print("=" * 92 + "\n")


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


# ================================ МАНИФЕСТ ================================

def manifest_dir():
    """
    Куда писать манифесты:
      1. MANIFEST_DIR, если задан;
      2. папка .blend, если файл сохранён;
      3. домашняя папка (headless-прогон без сохранённого .blend).
    """
    if MANIFEST_DIR:
        path = bpy.path.abspath(MANIFEST_DIR)
    elif bpy.data.filepath:
        path = os.path.dirname(bpy.path.abspath(bpy.data.filepath))
    else:
        path = os.path.expanduser("~")
    try:
        os.makedirs(path, exist_ok=True)
    except OSError:
        pass
    return path


def write_manifest(events, plan, end):
    """CSV «кадр → сустав → ось → угол» + JSON со сводкой по суставам."""
    out_dir = manifest_dir()
    csv_path = os.path.join(out_dir, "rom_manifest.csv")
    json_path = os.path.join(out_dir, "rom_manifest.json")

    # ---- CSV: все ключи, с пометкой вида точки -------------------------
    # utf-8-sig, чтобы Excel открыл кириллицу без пляски с кодировками
    with open(csv_path, "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.writer(fh, delimiter=";")
        w.writerow(["frame", "time_sec", "bone", "canonical", "role",
                    "plane", "axis", "sign", "angle_deg", "kind", "unity"])
        for ev in sorted(events, key=lambda e: (e["frame"], e["bone"], e["role"])):
            w.writerow([
                ev["frame"],
                f"{(ev['frame'] - START_FRAME) / FPS:.4f}",
                ev["bone"],
                ev["canonical"],
                ev["role"],
                ev["plane"],
                AXIS_NAME[ev["axis"]],
                ev["sign"],
                f"{ev['sign'] * ev['deg']:.3f}",
                ev["kind"],
                ev["unity"],
            ])

    # ---- JSON: сводка, по которой удобно сверять с рэгдоллом -----------
    joints = {}
    for item in plan:
        for bone in item["bones"]:
            pb = bone["pb"]
            key = pb.name
            entry = joints.setdefault(key, {
                "canonical": bone["name"],
                "rest_head": [round(v, 5) for v in pb.head],
                "rest_tail": [round(v, 5) for v in pb.tail],
                "rest_dir": [round(v, 5) for v in bone_dir(pb)],
                "length": round(pb.bone.length, 5),
                "dof": [],
            })
            for role in ROLE_ORDER:
                if role not in item["roles"]:
                    continue
                axis, sign = bone["map"][role]
                lo, hi = item["roles"][role]
                holds = [e for e in events
                         if e["bone"] == key and e["role"] == role and e["kind"] == "hold"]
                entry["dof"].append({
                    "role": role,
                    "plane": plane_of(pb, axis, role == "twist"),
                    "local_axis": AXIS_NAME[axis],
                    "sign": sign,
                    "min_deg": lo,
                    "max_deg": hi,
                    "unity_hint": UNITY_HINT[role],
                    "hold_windows": [
                        {"from": min(e["frame"] for e in holds if e["deg"] == deg),
                         "to": max(e["frame"] for e in holds if e["deg"] == deg),
                         "deg": deg}
                        for deg in sorted({e["deg"] for e in holds})
                    ],
                })

    doc = {
        "tool": "ROM Mobility Test",
        "generated_by": "rom_mobility_test.py",
        "fps": FPS,
        "frame_start": START_FRAME,
        "frame_end": end,
        "dwell_frames": DWELL,
        "ramp_frames": RAMP,
        "axes": {"forward": list(FORWARD), "up": list(UP), "side": list(SIDE)},
        "note": (
            "РОЛЬ — главная характеристика: bend (сгиб), spread (отведение), "
            "twist (скрутка). ПЛОСКОСТЬ считается по оси вращения В T-ПОЗЕ, "
            "поэтому у локтя и предплечья в T-позе она transverse: рука ходит "
            "горизонтально, хотя в стойке смирно тот же сгиб был бы сагиттальным. "
            "Не путай это с ошибкой: сравнивай роли и диапазоны. "
            "В Unity ConfigurableJoint скрутка — это angularX, а два swing "
            "(angularY/angularZ) задаются произвольно через secondaryAxis, "
            "поэтому swing сверяй по ПЛОСКОСТИ, а не по букве оси."
        ),
        "joints": joints,
    }
    with open(json_path, "w", encoding="utf-8") as fh:
        json.dump(doc, fh, ensure_ascii=False, indent=2)

    return csv_path, json_path


# ================================== MAIN ==================================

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
        print("  Оси считаются по rest-матрице, но IK может перебить позу — "
              "отключи IK или запекай после.\n")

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

    events, end = build_timeline(plan)
    for ev in events:
        if not ev["key"]:
            continue
        ev["pb"].rotation_euler[ev["axis"]] = math.radians(ev["sign"] * ev["deg"])
        ev["pb"].keyframe_insert("rotation_euler", index=ev["axis"],
                                 frame=ev["frame"], group=ev["bone"])

    scene.frame_start = START_FRAME
    scene.frame_end = end

    act = rig.animation_data.action
    if act:
        act.name = ACTION_NAME
        act.use_fake_user = True
        n = smooth_curves(act)
        print(f"Сглажено f-кривых: {n}, ключей: {len(events)}")

    scene.frame_set(START_FRAME)

    if WRITE_MANIFEST:
        csv_path, json_path = write_manifest(events, plan, end)
        print(f"Манифест CSV:  {csv_path}")
        print(f"Манифест JSON: {json_path}")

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
