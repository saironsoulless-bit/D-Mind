# -*- coding: utf-8 -*-
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import _blender_test as T

T.wipe_scene()
rig = T.build_rig()
g = T.load_script()
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="POSE")
g["REPORT_ONLY"] = False
g["main"]()

scene = bpy.context.scene
for frame in (1, 10, 200, 400, 600, 700):
    scene.frame_set(frame)
    bpy.context.view_layer.update()
    print(f"--- frame {frame} ---")
    for pb in rig.pose.bones:
        h, t = pb.head, pb.tail
        print(f"  {pb.name:<14} head=({h.x:+.3f},{h.y:+.3f},{h.z:+.3f}) "
              f"tail=({t.x:+.3f},{t.y:+.3f},{t.z:+.3f})")
