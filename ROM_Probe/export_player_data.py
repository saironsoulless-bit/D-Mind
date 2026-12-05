# -*- coding: utf-8 -*-
"""
Экспорт данных для HTML-плеера: позиции суставов по кадрам + таймлайн.

    blender -b --factory-startup -P export_player_data.py

Читает T-Pose.fbx (ТОЛЬКО ЧТЕНИЕ, файл не перезаписывается), прогоняет
протокол и складывает в player_data.js:

  frames  — позиции суставов в каждом кадре (арматурное пространство);
  edges   — какие суставы соединять линиями (по иерархии);
  events  — что измеряется в каждом кадре: сустав, роль, угол, вид точки.

Плеер потом сам рисует скелет и подписывает, что сейчас измеряется.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
FBX = os.path.join(ROOT, "Roxy", "Model", "T-Pose.fbx")
SCRIPT = os.path.join(HERE, "rom_mobility_test.py")
OUT = os.path.join(HERE, "player_data.js")

# какие кости рисуем (остальные — волосы/уши/пальцы, только мешают)
DRAW = [
    "Hips", "Spine", "Chest", "Neck", "Head",
    "Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
    "Right Shoulder", "Right Arm", "Right Elbow", "Right Hand",
    "Left leg", "Left Knee", "Left Foot", "Left Toe",
    "Right leg", "Right Knee", "Right Foot", "Right Toe",
    "Tail 1", "Tail 2", "Tail 3", "Tail 4", "Tail 5",
]

bpy.ops.wm.read_factory_settings(use_empty=True)
print(f"[import] {FBX}")
bpy.ops.import_scene.fbx(filepath=FBX)

rig = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"][0]
bpy.context.view_layer.objects.active = rig

src = open(SCRIPT, encoding="utf-8").read()
g = {"__name__": "rom_export", "__file__": SCRIPT}
exec(compile(src.rstrip()[:-len("main()")], SCRIPT, "exec"), g)

bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="POSE")
plan, missing = g["build_plan"](rig)

# не пишем манифесты рядом с моделью — только сюда
g["MANIFEST_DIR"] = os.path.join(HERE, "_manifest")
g["REPORT_ONLY"] = False
g["WRITE_MANIFEST"] = False
g["EXPORT_FBX"] = False
g["main"]()

scene = bpy.context.scene
events, end = g["build_timeline"](plan)

# --- какие кости реально есть ---
draw = [n for n in DRAW if n in rig.pose.bones]
print(f"[draw] костей для отрисовки: {len(draw)}")

# --- рёбра: кость -> её дочерние (рисуем сегмент к суставу ребёнка) ---
edges = []
for name in draw:
    pb = rig.pose.bones[name]
    for child in pb.bone.children:
        if child.name in draw:
            edges.append([name, child.name])
# корень
if "Hips" in draw:
    for c in rig.pose.bones["Hips"].bone.children:
        if c.name in draw and ["Hips", c.name] not in edges:
            edges.append(["Hips", c.name])

# --- что измеряется в каждом кадре ---
by_frame = {}
for ev in events:
    if ev["kind"] == "hold" or ev["kind"] == "ramp":
        cur = by_frame.get(ev["frame"])
        # приоритет у кадра удержания — это точка замера
        if cur is None or ev["kind"] == "hold":
            by_frame[ev["frame"]] = {
                "bone": ev["bone"],
                "canon": ev["canonical"],
                "role": ev["role"],
                # anat — анатомический угол (плюс = сгибание/отведение),
                # raw  — сырое значение локальной оси, как в манифесте
                "anat": round(ev["deg"], 2),
                "raw": round(ev["sign"] * ev["deg"], 2),
                "plane": ev["plane"],
                "hold": ev["kind"] == "hold",
            }

# --- позиции суставов по кадрам ---
frames = []
scene.frame_set(scene.frame_start)
bpy.context.view_layer.update()

all_frames = list(range(scene.frame_start, scene.frame_end + 1))
print(f"[frames] {len(all_frames)} кадров")

last_event = None
for f in all_frames:
    scene.frame_set(f)
    bpy.context.view_layer.update()

    pts = {}
    for name in draw:
        pb = rig.pose.bones[name]
        pts[name] = [round(pb.head.x, 4), round(pb.head.y, 4), round(pb.head.z, 4)]

    ev = by_frame.get(f)
    if ev is not None:
        last_event = ev
    cur = ev if ev is not None else last_event

    frames.append({
        "p": pts,
        "e": cur,
    })

# --- диапазоны по каждой степени свободы (для шкалы в плеере) ---
dofs = {}
for item in plan:
    for bone in item["bones"]:
        key = bone["name"]
        entry = dofs.setdefault(key, {})
        for role in ("bend", "spread", "twist"):
            if role not in item["roles"]:
                continue
            axis, sign = bone["map"][role]
            lo, hi = item["roles"][role]
            entry[role] = {
                "min": lo,
                "max": hi,
                "plane": g["plane_of"](bone["pb"], axis, role == "twist"),
                "bone": bone["pb"].name,
            }

# --- габариты, чтобы плеер сам подобрал масштаб ---
lo = [1e9, 1e9, 1e9]
hi = [-1e9, -1e9, -1e9]
for fr in frames:
    for p in fr["p"].values():
        for i in range(3):
            lo[i] = min(lo[i], p[i])
            hi[i] = max(hi[i], p[i])

doc = {
    "source": "Roxy T-Pose.fbx",
    "fps": g["FPS"],
    "frame_start": scene.frame_start,
    "frame_end": scene.frame_end,
    "dwell": g["DWELL"],
    "ramp": g["RAMP"],
    "missing": missing,
    "bones": draw,
    "edges": edges,
    "dofs": dofs,
    "bounds": {"lo": lo, "hi": hi},
    "frames": frames,
}

with open(OUT, "w", encoding="utf-8") as fh:
    fh.write("window.PLAYER_DATA = ")
    json.dump(doc, fh, ensure_ascii=False, separators=(",", ":"))
    fh.write(";\n")

size = os.path.getsize(OUT)
print(f"[ok] {OUT}  {size / 1024:.0f} KB, кадров {len(frames)}, рёбер {len(edges)}")
print(f"[ok] пропущено при разборе: {missing}")
