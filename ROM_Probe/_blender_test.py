# -*- coding: utf-8 -*-
"""
Проверка rom_mobility_test.py в НАСТОЯЩЕМ Blender (headless).

    blender -b --factory-startup -P _blender_test.py

Строит синтетический Mixamo-подобный риг (T-поза, произвольные roll),
прогоняет протокол и проверяет КОНТРАКТ ИЗМЕРЕНИЯ, а не «красоту»:
  * старт и финиш — ровно rest;
  * в каждый момент движется только одна ось одного сустава (плюс её
    зеркальный партнёр — это симметричный тест подвижности);
  * на каждом краю диапазона есть непрерывное ПЛОСКОЕ окно не короче DWELL;
  * крайние значения совпадают с заданными градусами;
  * направления анатомически верные (колено назад, локоть вперёд, плечо вверх);
  * манифест CSV/JSON совпадает с фактическими ключами и позой в сцене;
  * имена разрешаются в правильные кости (Mixamo, Roxy, префиксы);
  * повторный запуск идемпотентен.
"""
import csv
import json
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

# имена как в реальном рэгдолле Roxy (из Roxy/Docs/ragdoll_bones.csv)
ROXY_NAMES = {
    "Spine2": "Chest",
    "LeftArm": "Left Arm",
    "RightArm": "Right Arm",
    "LeftForeArm": "Left Elbow",
    "RightForeArm": "Right Elbow",
    "LeftHand": "Left Hand",
    "RightHand": "Right Hand",
    "LeftUpLeg": "Left leg",
    "RightUpLeg": "Right leg",
    "LeftLeg": "Left Knee",
    "RightLeg": "Right Knee",
    "LeftFoot": "Left Foot",
    "RightFoot": "Right Foot",
}


def build_weird_rig():
    """
    Риг с ловушками реальной Roxy:
      * бедро нарисовано ВВЕРХ (tail выше головы), колено — в голове ребёнка;
      * у головы есть лишний ребёнок (челюсть), который не должен считаться
        её продолжением.
    Проверяет, что инструмент меряет distal-сустав, а не хвост наугад.
    """
    arm = bpy.data.armatures.new("Weird")
    obj = bpy.data.objects.new("Weird", arm)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, head, tail, parent=None, roll=0.0):
        eb = arm.edit_bones.new(name)
        eb.head = Vector(head)
        eb.tail = Vector(tail)
        eb.roll = roll
        if parent:
            eb.parent = arm.edit_bones[parent]
        return eb

    # ноги: бедро «вверх», колено в голове ребёнка (как у Roxy)
    bone("Hips", (0, 0, 1.0), (0, 0, 0.95))
    bone("Left leg", (0.10, 0, 0.95), (0.10, 0, 1.30), "Hips")     # хвост ВЫШЕ
    bone("Left Knee", (0.10, 0, 0.50), (0.10, 0, 0.08), "Left leg")  # ниже головы
    bone("Left Foot", (0.10, 0, 0.08), (0.10, -0.12, 0.02), "Left Knee")
    bone("Right leg", (-0.10, 0, 0.95), (-0.10, 0, 1.30), "Hips")
    bone("Right Knee", (-0.10, 0, 0.50), (-0.10, 0, 0.08), "Right leg")
    bone("Right Foot", (-0.10, 0, 0.08), (-0.10, -0.12, 0.02), "Right Knee")
    # позвоночник, голова с челюстью-ребёнком
    bone("Spine", (0, 0, 1.0), (0, 0, 1.2), "Hips")
    bone("Spine1", (0, 0, 1.2), (0, 0, 1.3), "Spine")
    bone("Chest", (0, 0, 1.3), (0, 0, 1.42), "Spine1")
    bone("Neck", (0, 0, 1.42), (0, 0, 1.52), "Chest")
    bone("Head", (0, 0, 1.52), (0, 0, 1.72), "Neck")
    bone("Jaw", (0, -0.02, 1.56), (0, -0.10, 1.53), "Head")
    # руки в T-позе
    bone("Left Arm", (0.18, 0, 1.42), (0.45, 0, 1.42), "Chest")
    bone("Left Elbow", (0.45, 0, 1.42), (0.72, 0, 1.42), "Left Arm")
    bone("Left Hand", (0.72, 0, 1.42), (0.85, 0, 1.42), "Left Elbow")
    bone("Right Arm", (-0.18, 0, 1.42), (-0.45, 0, 1.42), "Chest")
    bone("Right Elbow", (-0.45, 0, 1.42), (-0.72, 0, 1.42), "Right Arm")
    bone("Right Hand", (-0.72, 0, 1.42), (-0.85, 0, 1.42), "Right Elbow")
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def wipe_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def build_rig(name="Armature", roll_scale=1.0, mirrored=False, prefix="", skip=(),
              rename=None):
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
        eb = arm.edit_bones.new(prefix + (rename or {}).get(bone_name, bone_name))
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


def fcurves_of(action):
    if hasattr(action, "fcurves") and len(action.fcurves):
        return list(action.fcurves)
    curves = []
    for layer in getattr(action, "layers", []):
        for strip in layer.strips:
            for bag in getattr(strip, "channelbags", []):
                curves.extend(bag.fcurves)
    return curves


def read_manifest(d):
    csv_path = os.path.join(d, "rom_manifest.csv")
    json_path = os.path.join(d, "rom_manifest.json")
    rows = []
    if os.path.exists(csv_path):
        with open(csv_path, encoding="utf-8-sig", newline="") as fh:
            rows = list(csv.DictReader(fh, delimiter=";"))
    doc = {}
    if os.path.exists(json_path):
        with open(json_path, encoding="utf-8") as fh:
            doc = json.load(fh)
    return rows, doc


def mirror_ok(names):
    """Left/Right пара одного и того же сустава, с учётом префикса рига."""
    if len(names) != 2:
        return False
    canon = [n.split(":")[-1] for n in names]
    left = [c for c in canon if c.startswith("Left")]
    right = [c for c in canon if c.startswith("Right")]
    if len(left) != 1 or len(right) != 1:
        return False
    return left[0][len("Left"):] == right[0][len("Right"):]


def run_variant(label, roll_scale=1.0, mirrored=False, prefix="", skip=(),
                expect_missing=False, export_fbx=False, rename=None,
                expect_names=None):
    print(f"\n--- вариант: {label} ---")
    wipe_scene()
    rig = build_rig(roll_scale=roll_scale, mirrored=mirrored, prefix=prefix,
                    skip=skip, rename=rename)
    g = load_script()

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

    # алиасы должны были разрешиться в ОЖИДАЕМЫЕ кости, а не в первые попавшиеся
    if expect_names:
        got = {b["name"]: b["pb"].name for it in plan for b in it["bones"]}
        for canon, want in expect_names.items():
            assert got.get(canon) == want, \
                f"{canon} -> {got.get(canon)}, ждали '{want}'"
        print(f"[ok] имена разрешены: "
              f"{', '.join(f'{k}->{v}' for k, v in list(expect_names.items())[:4])} ...")

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.objects.active = rig
    g["REPORT_ONLY"] = False
    g["EXPORT_FBX"] = export_fbx
    g["WRITE_MANIFEST"] = True
    out_dir = os.path.join(HERE, "_manifest_out")
    g["MANIFEST_DIR"] = out_dir
    g["main"]()

    act = rig.animation_data.action
    assert act is not None, "экшен не создан"
    curves = fcurves_of(act)
    assert curves, "нет f-кривых"
    scene = bpy.context.scene
    print(f"[ok] экшен '{act.name}': {len(curves)} кривых, "
          f"кадры {scene.frame_start}..{scene.frame_end}")

    events, end = g["build_timeline"](plan)
    DWELL = g["DWELL"]
    assert end == scene.frame_end, f"конец {end} != frame_end {scene.frame_end}"

    # ---------- 1. старт и финиш — ровно rest ----------
    for f, what in ((scene.frame_start, "старте"), (scene.frame_end, "финише")):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        for pb in rig.pose.bones:
            if pb.rotation_mode != "XYZ":
                continue
            assert max(abs(v) for v in pb.rotation_euler) < 1e-6, \
                f"{pb.name} на {what} не в rest: {tuple(pb.rotation_euler)}"
    print("[ok] старт и финиш — rest-поза")

    # ---------- 2. манифест совпадает со сценой ----------
    rows, doc = read_manifest(out_dir)
    assert rows, "манифест CSV пуст"
    assert doc, "манифест JSON пуст"
    assert len(rows) == len(events), \
        f"в CSV {len(rows)} строк, событий {len(events)}"

    seen = set()
    for row in rows:
        k = (int(row["frame"]), row["bone"], row["role"])
        assert k not in seen, f"дубль строки манифеста: {k}"
        seen.add(k)
    print(f"[ok] строки манифеста уникальны: {len(seen)}")

    keyed = {}
    for fc in curves:
        bone = fc.data_path.split('"')[1]
        for kp in fc.keyframe_points:
            keyed[(bone, fc.array_index, int(round(kp.co[0])))] = kp.co[1]

    for ev, row in zip(sorted(events, key=lambda e: (e["frame"], e["bone"], e["role"])),
                       rows):
        key = (ev["bone"], ev["axis"], ev["frame"])
        man_deg = float(row["angle_deg"])
        if ev["key"]:
            assert key in keyed, f"в сцене нет ключа {key}, а манифест его обещает"
            scene_deg = math.degrees(keyed[key])
            assert abs(scene_deg - man_deg) < 0.01, \
                f"{key}: сцена {scene_deg:.3f}°, манифест {man_deg:.3f}°"
        else:
            scene.frame_set(ev["frame"])
            bpy.context.view_layer.update()
            scene_deg = math.degrees(ev["pb"].rotation_euler[ev["axis"]])
            assert abs(scene_deg - man_deg) < 0.05, \
                f"{key}: в окне сцена {scene_deg:.3f}°, манифест {man_deg:.3f}°"
    print(f"[ok] манифест совпадает со сценой: {len(rows)} строк, "
          f"{len(doc['joints'])} суставов в JSON")

    # ---------- 3. окна удержания: непрерывные, плоские, не короче DWELL ----------
    holds = [e for e in events if e["kind"] == "hold"]
    assert holds, "нет ни одного удержания на краю"
    by_window = {}
    for e in holds:
        by_window.setdefault((e["bone"], e["role"], e["deg"]), []).append(e["frame"])
    for (bone, role, deg), frames in by_window.items():
        frames.sort()
        assert frames == list(range(frames[0], frames[-1] + 1)), \
            f"{bone}.{role} @{deg}°: окно с дырками {frames[:6]}"
        span = frames[-1] - frames[0] + 1
        assert span >= DWELL, f"{bone}.{role} @{deg}°: окно {span} < DWELL {DWELL}"

        axis = next(e["axis"] for e in holds
                    if e["bone"] == bone and e["role"] == role)
        sign = next(e["sign"] for e in holds
                    if e["bone"] == bone and e["role"] == role)
        vals = []
        for f in frames:
            scene.frame_set(f)
            bpy.context.view_layer.update()
            vals.append(math.degrees(rig.pose.bones[bone].rotation_euler[axis]) * sign)
        spread = max(vals) - min(vals)
        assert spread < 0.01, \
            f"{bone}.{role} @{deg}°: окно не плоское, разброс {spread:.3f}°"
        assert abs(vals[0] - deg) < 0.01, \
            f"{bone}.{role}: в окне {vals[0]:.2f}°, ожидали {deg}°"
    print(f"[ok] окон удержания: {len(by_window)}, каждое >= {DWELL} кадров, все плоские")

    # ---------- 4. крайние значения равны заданным ----------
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
                if abs(hi) > 0.5:
                    assert min(abs(v - hi) for v in vals) < 0.01, \
                        f"{bone['name']}.{role}: верх {hi}° не достигнут"
                if abs(lo) > 0.5:
                    assert min(abs(v - lo) for v in vals) < 0.01, \
                        f"{bone['name']}.{role}: низ {lo}° не достигнут"
    print("[ok] крайние значения совпадают с заданными градусами")

    # ---------- 5. одна ось за раз ----------
    per_frame = {}
    for fc in curves:
        bone = fc.data_path.split('"')[1]
        for kp in fc.keyframe_points:
            f = int(round(kp.co[0]))
            if abs(kp.co[1]) > 1e-6:
                per_frame.setdefault(f, set()).add((bone, fc.array_index))
    for f, moving in per_frame.items():
        names = {b for b, _ in moving}
        assert len(moving) <= 2, f"кадр {f}: движутся {sorted(moving)}"
        if len(moving) == 2:
            axes = {a for _, a in moving}
            assert len(axes) == 1, f"кадр {f}: разные оси одновременно {sorted(moving)}"
            assert mirror_ok(names), \
                f"кадр {f}: не зеркальная пара, а {sorted(names)}"
    print(f"[ok] в каждом кадре одна ось; одновременно только зеркальная пара "
          f"(кадров с движением: {len(per_frame)})")

    # ---------- 5b. и на всём протяжении захода ----------
    for item in plan:
        for bone in item["bones"]:
            for role in ("bend", "spread", "twist"):
                if role not in item["roles"]:
                    continue
                my = [e for e in events
                      if e["bone"] == bone["pb"].name and e["role"] == role]
                f0 = min(e["frame"] for e in my)
                f1 = max(e["frame"] for e in my)
                others = [(b["pb"].name, a) for it in plan for b in it["bones"]
                          for r in ("bend", "spread", "twist")
                          if r in it["roles"]
                          and not (b["pb"].name == bone["pb"].name and r == role)
                          for a in [b["map"][r][0]]]
                me = bone["pb"].name
                stem = me.split(":")[-1]
                if stem.startswith("Left"):
                    twin = me[:len(me) - len(stem)] + stem.replace("Left", "Right", 1)
                elif stem.startswith("Right"):
                    twin = me[:len(me) - len(stem)] + stem.replace("Right", "Left", 1)
                else:
                    twin = None
                others = [(n, a) for (n, a) in others if n != twin]
                for f in range(f0, f1 + 1, 3):
                    scene.frame_set(f)
                    bpy.context.view_layer.update()
                    busy = [(n, a) for (n, a) in others
                            if abs(rig.pose.bones[n].rotation_euler[a]) > 1e-5]
                    assert not busy, \
                        f"кадр {f} ({bone['name']}.{role}): одновременно двигается {busy[:3]}"
    print("[ok] на всём протяжении каждого захода другие оси в нуле")

    # ---------- 6. направления анатомически верные ----------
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

    # ---------- 6b. плечо: верх поднимает руку, низ опускает ----------
    scene.frame_set(scene.frame_start)
    bpy.context.view_layer.update()
    for canon in ("LeftArm", "RightArm"):
        pb = next((b["pb"] for it in plan for b in it["bones"] if b["name"] == canon), None)
        if pb is None:
            continue
        z_rest = pb.tail.z
        axis = sign = None
        for it in plan:
            for b in it["bones"]:
                if b["name"] == canon and "spread" in it["roles"]:
                    axis, sign = b["map"]["spread"]
        lo, hi = next(it["roles"]["spread"] for it in plan
                      if any(b["name"] == canon for b in it["bones"]))
        vals = {}
        for deg in (lo, hi):
            pb.rotation_euler[axis] = math.radians(sign * deg)
            bpy.context.view_layer.update()
            vals[deg] = pb.tail.z
            pb.rotation_euler[axis] = 0.0
            bpy.context.view_layer.update()
        assert vals[hi] > z_rest + 0.05, \
            f"{canon}: верх {hi}° не поднимает руку ({vals[hi]:.3f} vs rest {z_rest:.3f})"
        assert vals[lo] < z_rest - 0.05, \
            f"{canon}: низ {lo}° не опускает руку ({vals[lo]:.3f} vs rest {z_rest:.3f})"
    print("[ok] плечо: +90° поднимает руку, -45° опускает")

    # ---------- 7. левая и правая сторона синхронны ----------
    paired = 0
    for item in plan:
        left = [b for b in item["bones"] if b["name"].startswith("Left")]
        right = [b for b in item["bones"] if b["name"].startswith("Right")]
        for lb, rb in zip(left, right):
            for role in ("bend", "spread", "twist"):
                if role not in item["roles"]:
                    continue
                lf = [e["frame"] for e in events
                      if e["bone"] == lb["pb"].name and e["role"] == role]
                rf = [e["frame"] for e in events
                      if e["bone"] == rb["pb"].name and e["role"] == role]
                assert lf and rf, f"{lb['name']}/{rb['name']}.{role}: нет событий"
                assert lf == rf, (
                    f"{lb['name']}/{rb['name']}.{role}: стороны не синхронны "
                    f"({lf[:4]} vs {rf[:4]})")
                paired += 1
    print(f"[ok] синхронных пар: {paired} (тест подвижности, а не танец)")

    # ---------- 8. плоскости: по оси вращения в T-позе ----------
    seen_planes = set()
    for item in plan:
        for bone in item["bones"]:
            for role in ("bend", "spread", "twist"):
                if role not in item["roles"]:
                    continue
                axis, _ = bone["map"][role]
                plane = g["plane_of"](bone["pb"], axis, role == "twist")
                seen_planes.add((role, plane))
                if role == "twist":
                    assert plane == "axial", \
                        f"{bone['name']}: скрутка не вокруг оси кости ({plane})"

    expect_plane = {
        ("Spine", "bend"): "sagittal",
        ("Spine1", "bend"): "sagittal",
        ("Spine2", "bend"): "sagittal",
        ("Neck", "bend"): "sagittal",
        ("Head", "bend"): "sagittal",
        ("LeftUpLeg", "bend"): "sagittal",
        ("RightUpLeg", "bend"): "sagittal",
        ("LeftLeg", "bend"): "sagittal",
        ("RightLeg", "bend"): "sagittal",
        ("LeftUpLeg", "spread"): "frontal",
        ("RightUpLeg", "spread"): "frontal",
        ("LeftArm", "twist"): "axial",
        ("LeftUpLeg", "twist"): "axial",
        ("Spine", "twist"): "axial",
    }
    for item in plan:
        for bone in item["bones"]:
            for role in ("bend", "spread", "twist"):
                if role not in item["roles"]:
                    continue
                want = expect_plane.get((bone["name"], role))
                if want is None:
                    continue
                axis, _ = bone["map"][role]
                got = g["plane_of"](bone["pb"], axis, role == "twist")
                assert got == want, \
                    f"{bone['name']}.{role}: плоскость {got}, ждали {want}"
    print(f"[ok] плоскости: {sorted(seen_planes)}")

    # ---------- 9. экспорт FBX ----------
    if export_fbx:
        fbx = os.path.join(HERE, "rom_mobility_test.fbx")
        assert os.path.exists(fbx), f"FBX не создан: {fbx}"
        assert os.path.getsize(fbx) > 1000, "FBX подозрительно пустой"
        print(f"[ok] FBX: {os.path.getsize(fbx)} байт")
        os.remove(fbx)

    # ---------- 10. повторный запуск идемпотентен ----------
    n_before = len(bpy.data.actions)
    g2 = load_script()
    g2["REPORT_ONLY"] = False
    g2["WRITE_MANIFEST"] = False
    g2["main"]()
    names = [a.name for a in bpy.data.actions]
    assert len(bpy.data.actions) == n_before, f"повторный запуск создал экшен: {names}"
    assert names.count("ROM_Mobility_Test") == 1, f"дубли экшена: {names}"
    print("[ok] повторный запуск идемпотентен")


def check_weird_rig():
    """Ловушки Roxy: обратное бедро и голова с челюстью."""
    print("\n--- вариант: риг с ловушками Roxy (бедро «вверх», челюсть) ---")
    wipe_scene()
    rig = build_weird_rig()
    g = load_script()
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="POSE")
    plan, missing = g["build_plan"](rig)
    assert not missing, f"не найдены кости: {missing}"

    maps = {b["name"]: b["map"] for it in plan for b in it["bones"]}
    pbs = {b["name"]: b["pb"] for it in plan for b in it["bones"]}

    # 1. бедро, нарисованное вверх, должно сгибаться ВПЕРЁД, а не назад
    hip = pbs["LeftUpLeg"]
    axis, sign = maps["LeftUpLeg"]["bend"]
    scene = bpy.context.scene
    scene.frame_set(scene.frame_start)
    bpy.context.view_layer.update()
    knee = rig.pose.bones["Left Knee"]
    rest_knee_y = knee.head.y
    hip.rotation_euler[axis] = math.radians(sign * 60.0)
    bpy.context.view_layer.update()
    moved = knee.head.y - rest_knee_y
    hip.rotation_euler[axis] = 0.0
    bpy.context.view_layer.update()
    assert moved < -0.05, (
        f"бедро уводит колено не вперёд, а в сторону {moved:+.3f} "
        f"(ось {axis}, знак {sign}) — значит меряется хвост, а не сустав")
    print(f"[ok] бедро «вверх»: колено уходит вперёд ({moved:+.3f} по Y)")

    # 2. голова с челюстью-ребёнком должна иметь осмысленные роли
    head_map = maps["Head"]
    planes = {r: g["plane_of"](pbs["Head"], head_map[r][0], r == "twist")
              for r in ("bend", "spread", "twist")}
    assert planes["twist"] == "axial", f"скрутка головы не axial: {planes}"
    assert planes["bend"] != "axial", \
        f"сгиб головы помечен axial — значит челюсть выдала себя за продолжение: {planes}"
    print(f"[ok] голова с челюстью: {planes}")


def main():
    run_variant("обычные roll, лицом в -Y", roll_scale=1.0)
    run_variant("перекрученные roll (кость вращается иначе)", roll_scale=-2.5)
    run_variant("зеркальная арматура (лицом в +Y)", roll_scale=1.0, mirrored=True)
    run_variant("префикс mixamorig:", prefix="mixamorig:")
    run_variant("имена как в рэгдолле Roxy", rename=ROXY_NAMES,
                expect_names={"Spine2": "Chest", "LeftForeArm": "Left Elbow",
                              "LeftUpLeg": "Left leg", "LeftLeg": "Left Knee",
                              "LeftArm": "Left Arm", "LeftFoot": "Left Foot"})
    check_weird_rig()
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
