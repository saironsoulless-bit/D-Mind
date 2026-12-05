# -*- coding: utf-8 -*-
"""
Проверка rom_mobility_test.py в НАСТОЯЩЕМ Blender (headless).

    blender -b -P _blender_test.py

Строит синтетический Mixamo-подобный риг (T-поза, с произвольными roll у костей),
прогоняет скрипт и проверяет результат по фактической позе в сцене:
  * калибровка осей и знаков — по реальному смещению хвоста кости;
  * колено гнётся назад, локоть вперёд, носок вверх, плечо/бедро наружу;
  * старт и финиш — ровно rest;
  * ключи не выходят за анатомические диапазоны и не накладываются.
"""
import math
import os
import sys
import traceback

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPT = os.path.join(HERE, "rom_mobility_test.py")

FORWARD = Vector((0.0, -1.0, 0.0))
UP = Vector((0.0, 0.0, 1.0))
SIDE = UP.cross(FORWARD).normalized()

# имя, голова, хвост, родитель, roll
SPEC = [
    ("Hips",       (0, 0, 1.00), (0, 0, 1.10), None,      0.0),
    ("Spine",      (0, 0, 1.10), (0, 0, 1.25), "Hips",    0.3),
    ("Spine1",     (0, 0, 1.25), (0, 0, 1.35), "Spine",   0.0),
    ("Spine2",     (0, 0, 1.35), (0, 0, 1.45), "Spine1",  0.0),
    ("Neck",       (0, 0, 1.45), (0, 0, 1.55), "Spine2", -0.2),
    ("Head",       (0, 0, 1.55), (0, 0, 1.75), "Neck",    0.0),
    ("LeftArm",    (0.18, 0, 1.45), (0.45, 0, 1.45), "Spine2",  0.0),
    ("LeftForeArm", (0.45, 0, 1.45), (0.72, 0, 1.45), "LeftArm", 0.4),
    ("LeftHand",   (0.72, 0, 1.45), (0.85, 0, 1.45), "LeftForeArm", -0.3),
    ("RightArm",   (-0.18, 0, 1.45), (-0.45, 0, 1.45), "Spine2", 0.0),
    ("RightForeArm", (-0.45, 0, 1.45), (-0.72, 0, 1.45), "RightArm", -0.4),
    ("RightHand",  (-0.72, 0, 1.45), (-0.85, 0, 1.45), "RightForeArm", 0.3),
    ("LeftUpLeg",  (0.10, 0, 0.95), (0.10, 0, 0.50), "Hips",  0.0),
    ("LeftLeg",    (0.10, 0, 0.50), (0.10, 0, 0.10), "LeftUpLeg", 0.2),
    ("LeftFoot",   (0.10, 0, 0.10), (0.10, -0.12, 0.02), "LeftLeg", 0.0),
    ("RightUpLeg", (-0.10, 0, 0.95), (-0.10, 0, 0.50), "Hips", 0.0),
    ("RightLeg",   (-0.10, 0, 0.50), (-0.10, 0, 0.10), "RightUpLeg", -0.2),
    ("RightFoot",  (-0.10, 0, 0.10), (-0.10, -0.12, 0.02), "RightLeg", 0.0),
]

# какому суставу какая роль и в какую сторону должен ехать хвост
EXPECT = {
    "LeftForeArm":  [("bend", FORWARD)],
    "RightForeArm": [("bend", FORWARD)],
    "LeftLeg":      [("bend", -FORWARD)],
    "RightLeg":     [("bend", -FORWARD)],
    "LeftFoot":     [("bend", UP)],
    "RightFoot":    [("bend", UP)],
    "LeftUpLeg":    [("bend", FORWARD), ("spread", SIDE)],
    "RightUpLeg":   [("bend", FORWARD), ("spread", -SIDE)],
    "LeftArm":      [("spread", UP)],
    "RightArm":     [("spread", UP)],
    "Head":         [("bend", FORWARD)],
    "Neck":         [("bend", FORWARD)],
    "Spine":        [("bend", FORWARD)],
    "LeftHand":     [("bend", -UP)],
    "RightHand":    [("bend", -UP)],
}


def wipe_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def build_rig(name="Armature", roll_scale=1.0, mirrored=False, prefix="", skip=()):
    arm = bpy.data.armatures.new(name)
    obj = bpy.data.objects.new(name, arm)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)

    bpy.ops.object.mode_set(mode="EDIT")
    made = {}
    for bone_name, head, tail, parent, roll in SPEC:
        if bone_name in skip:
            continue
        eb = arm.edit_bones.new(prefix + bone_name)
        if mirrored:
            head = (-head[0], head[1], head[2])
            tail = (-tail[0], tail[1], tail[2])
        eb.head = Vector(head)
        eb.tail = Vector(tail)
        eb.roll = roll * roll_scale
        if parent and parent in made:
            eb.parent = made[parent]
        made[bone_name] = eb
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def load_script():
    src = open(SCRIPT, encoding="utf-8").read()
    assert src.rstrip().endswith("main()"), "скрипт должен заканчиваться main()"
    g = {"__name__": "rom_test", "__file__": SCRIPT}
    exec(compile(src.rstrip()[:-len("main()")], SCRIPT, "exec"), g)
    return g


def rest_tails(rig):
    out = {}
    for pb in rig.pose.bones:
        out[pb.name] = pb.tail.copy()
    return out


def fcurves_of(action):
    if hasattr(action, "fcurves") and len(action.fcurves):
        return list(action.fcurves)
    curves = []
    for layer in getattr(action, "layers", []):
        for strip in layer.strips:
            for bag in getattr(strip, "channelbags", []):
                curves.extend(bag.fcurves)
    return curves


def run_variant(label, roll_scale=1.0, mirrored=False, prefix="", skip=(),
                expect_missing=False, export_fbx=False):
    print(f"\n--- вариант: {label} ---")
    wipe_scene()
    rig = build_rig(roll_scale=roll_scale, mirrored=mirrored, prefix=prefix, skip=skip)
    g = load_script()

    # 1. план и калибровка
    g["REPORT_ONLY"] = True
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="POSE")
    plan, missing = g["build_plan"](rig)
    if expect_missing:
        assert missing, "ожидали предупреждение о недостающих костях"
        print(f"[ok] пропущенные кости перечислены: {missing}")
    else:
        assert not missing, f"не найдены кости: {missing}"
    print(f"[ok] план: {len(plan)} суставов")

    # 2. реальная сборка
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.objects.active = rig
    g["REPORT_ONLY"] = False
    g["EXPORT_FBX"] = export_fbx
    g["main"]()

    act = rig.animation_data.action
    assert act is not None, "экшен не создан"
    curves = fcurves_of(act)
    assert curves, "нет f-кривых"
    scene = bpy.context.scene
    print(f"[ok] экшен '{act.name}': {len(curves)} кривых, "
          f"кадры {scene.frame_start}..{scene.frame_end}")

    # 3. старт = rest
    scene.frame_set(scene.frame_start)
    bpy.context.view_layer.update()
    for pb in rig.pose.bones:
        if pb.rotation_mode != "XYZ":
            continue
        assert max(abs(v) for v in pb.rotation_euler) < 1e-6, \
            f"{pb.name} на старте не в rest: {tuple(pb.rotation_euler)}"
    print("[ok] старт — rest-поза")

    # 4. направления: на малом угле смотрим, куда реально едет хвост кости
    rest = {pb.name: pb.tail.copy() for pb in rig.pose.bones}
    flip = -1.0 if mirrored else 1.0
    checked = 0
    scene.frame_set(scene.frame_start)
    bpy.context.view_layer.update()
    for item in plan:
        for bone in item["bones"]:
            name = bone["name"]
            if name not in EXPECT:
                continue
            pb = bone["pb"]
            for role, hint in EXPECT[name]:
                hint = Vector((hint.x * flip, hint.y, hint.z))
                axis, sign = bone["map"][role]
                for probe in (15.0, 30.0):
                    pb.rotation_euler[axis] = math.radians(sign * probe)
                    bpy.context.view_layer.update()
                    disp = pb.tail - rest[pb.name]
                    pb.rotation_euler[axis] = 0.0
                    bpy.context.view_layer.update()
                    mag = disp.length
                    proj = disp.dot(hint)
                    assert mag > 1e-4, f"{name}.{role}: сустав не двигается"
                    assert proj > 0.25 * mag, (
                        f"{name}.{role} @{probe:.0f}°: хвост ушёл не туда "
                        f"(disp={tuple(round(v,3) for v in disp)}, "
                        f"proj={proj:.4f}, mag={mag:.4f})")
                    checked += 1
    print(f"[ok] направлений проверено: {checked}")

    # 5. финиш = rest
    scene.frame_set(scene.frame_end)
    bpy.context.view_layer.update()
    for pb in rig.pose.bones:
        if pb.rotation_mode != "XYZ":
            continue
        assert max(abs(v) for v in pb.rotation_euler) < 1e-6, \
            f"{pb.name} на финише не в rest: {tuple(pb.rotation_euler)}"
    print("[ok] финиш — rest-поза")

    # 6. диапазоны и отсутствие мусора
    for item in plan:
        for bone in item["bones"]:
            for role in ("bend", "spread", "twist"):
                if role not in item["roles"]:
                    continue
                axis, sign = bone["map"][role]
                lo, hi = item["roles"][role]
                path = f'pose.bones["{bone["pb"].name}"].rotation_euler'
                fc = next((c for c in curves
                           if c.data_path == path and c.array_index == axis), None)
                assert fc is not None, f"нет кривой {path}[{axis}]"
                vals = [math.degrees(k.co[1]) * sign for k in fc.keyframe_points]
                assert all(math.isfinite(v) for v in vals), f"{bone['name']}: NaN"
                assert min(vals) >= lo - 0.01 and max(vals) <= hi + 0.01, \
                    f"{bone['name']}.{role}: {min(vals):.1f}..{max(vals):.1f} вне {lo}..{hi}"
                assert max(abs(v) for v in vals) >= 0.95 * max(abs(lo), abs(hi)) - 0.01, \
                    f"{bone['name']}.{role}: амплитуда не выбрана"
    print("[ok] диапазоны соблюдены, амплитуда выбрана полностью")

    # 7. суставы идут последовательно, без наложения
    spans = []
    for item in plan:
        names = {b["pb"].name for b in item["bones"]}
        frames = [k.co[0] for c in curves
                  for k in c.keyframe_points
                  if c.data_path.startswith("pose.bones[")
                  and c.data_path.split('"')[1] in names]
        spans.append((min(frames), max(frames)))
    spans.sort()
    for (a0, a1), (b0, b1) in zip(spans, spans[1:]):
        assert b0 > a1, f"наложение: {a0:.0f}-{a1:.0f} и {b0:.0f}-{b1:.0f}"
    print("[ok] суставы не накладываются")

    # 7b. экспорт FBX
    if export_fbx:
        fbx = os.path.join(os.getcwd(), "rom_mobility_test.fbx")
        assert os.path.exists(fbx), f"FBX не создан: {fbx}"
        assert os.path.getsize(fbx) > 1000, "FBX подозрительно пустой"
        print(f"[ok] FBX: {os.path.getsize(fbx)} байт")
        os.remove(fbx)

    # 8. повторный запуск не падает и не плодит экшенов
    n_before = len(bpy.data.actions)
    g2 = load_script()
    g2["REPORT_ONLY"] = False
    g2["main"]()
    names = [a.name for a in bpy.data.actions]
    assert len(bpy.data.actions) == n_before, f"повторный запуск создал экшен: {names}"
    assert names.count("ROM_Mobility_Test") == 1, f"дубли экшена: {names}"
    print("[ok] повторный запуск идемпотентен")


def main():
    run_variant("обычные roll, лицом в -Y", roll_scale=1.0)
    run_variant("перекрученные roll (кость вращается иначе)", roll_scale=-2.5)
    run_variant("зеркальная арматура (лицом в +Y)", roll_scale=1.0, mirrored=True)
    run_variant("префикс mixamorig:", prefix="mixamorig:")
    run_variant("нет костей кистей и стоп", skip=("LeftHand", "RightHand",
                                                   "LeftFoot", "RightFoot"),
                expect_missing=True)
    run_variant("экспорт FBX", export_fbx=True)
    print("\nВСЁ ПРОШЛО")


if __name__ == "__main__":
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.exit(1)
