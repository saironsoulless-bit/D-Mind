# -*- coding: utf-8 -*-
"""
Прогон инструмента на РЕАЛЬНОЙ модели Roxy (T-Pose.fbx).

    blender -b --factory-startup -P _run_on_roxy.py

Импортирует T-позу, находит арматуру, запускает rom_mobility_test.py,
печатает что нашлось и что нет. Это проверка на живом скелете, а не на синтетике.
"""
import os
import sys
import traceback

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
FBX = os.path.join(HERE, "Roxy", "Model", "T-Pose.fbx")
SCRIPT = os.path.join(HERE, "rom_mobility_test.py")

bpy.ops.wm.read_factory_settings(use_empty=True)

print(f"[import] {FBX}")
bpy.ops.import_scene.fbx(filepath=FBX)

arms = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
print(f"[import] арматур: {len(arms)}")
for a in arms:
    print(f"  {a.name}: костей {len(a.data.bones)}, "
          f"scale={tuple(round(v,3) for v in a.scale)}")

rig = arms[0]
bpy.context.view_layer.objects.active = rig
rig.select_set(True)

# какие кости реально есть — чтобы понять, куда попадут алиасы
names = sorted(b.name for b in rig.data.bones)
print(f"[bones] первые 40: {names[:40]}")

src = open(SCRIPT, encoding="utf-8").read()
g = {"__name__": "rom_real", "__file__": SCRIPT}
exec(compile(src.rstrip()[:-len("main()")], SCRIPT, "exec"), g)

g["REPORT_ONLY"] = False
g["WRITE_MANIFEST"] = True
g["MANIFEST_DIR"] = os.path.join(HERE, "_roxy_manifest")
g["EXPORT_FBX"] = False
g["main"]()

print("\n[result] манифест:", os.listdir(g["MANIFEST_DIR"])
      if os.path.isdir(g["MANIFEST_DIR"]) else "НЕТ")
