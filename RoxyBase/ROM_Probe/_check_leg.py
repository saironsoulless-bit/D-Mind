# -*- coding: utf-8 -*-
"""Проверка направления костей реальной Roxy: куда едет КОЛЕНО при сгибе бедра."""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
FBX = os.path.join(HERE, "Roxy", "Model", "T-Pose.fbx")
SCRIPT = os.path.join(HERE, "rom_mobility_test.py")

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
rig = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"][0]
bpy.context.view_layer.objects.active = rig

print("=== иерархия ноги ===")
for name in ("Hips", "Left leg", "Left Knee", "Left Foot"):
    b = rig.data.bones.get(name)
    if not b:
        print(f"  {name}: НЕТ")
        continue
    print(f"  {name:12s} head={tuple(round(v,3) for v in b.head_local)} "
          f"tail={tuple(round(v,3) for v in b.tail_local)} parent={b.parent.name if b.parent else None}")

src = open(SCRIPT, encoding="utf-8").read()
g = {"__name__": "rom_real", "__file__": SCRIPT}
exec(compile(src.rstrip()[:-len("main()")], SCRIPT, "exec"), g)

bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="POSE")
plan, missing = g["build_plan"](rig)
print(f"\n=== пропущено: {missing} ===")

# берём Left leg и смотрим, куда едет КОЛЕНО (голова дочерней кости)
for item in plan:
    for bone in item["bones"]:
        if bone["name"] != "LeftUpLeg":
            continue
        pb = bone["pb"]
        axis, sign = bone["map"]["bend"]
        knee = rig.pose.bones["Left Knee"]

        print(f"\n=== {pb.name} bend: ось {axis} знак {sign} ===")
        print(f"    head(таз)={tuple(round(v,3) for v in pb.head)} "
              f"tail(колено)={tuple(round(v,3) for v in pb.tail)}")
        for deg in (0, 60, 120):
            pb.rotation_euler[axis] = math.radians(sign * deg)
            bpy.context.view_layer.update()
            print(f"    {deg:3d}°: таз={tuple(round(v,3) for v in pb.head)} "
                  f"колено={tuple(round(v,3) for v in pb.tail)} "
                  f"стопа={tuple(round(v,3) for v in knee.tail)}")
        pb.rotation_euler[axis] = 0.0
        bpy.context.view_layer.update()
