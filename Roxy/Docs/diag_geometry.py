"""
Диагностика геометрии: почему bbox GLB считается неверно.
Печатает иерархию, матрицы, размеры по вершинам и по bound_box.
"""
import bpy
import sys
import os
import math
from mathutils import Vector, Matrix

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
FBX = r"C:\SAIRON\Roxy\Model\T-Pose.fbx"


def dump(path, label):
    print("\n" + "=" * 70)
    print(label, "->", os.path.basename(path))
    print("=" * 70)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if path.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path, use_anim=False, ignore_leaf_bones=False)
    else:
        bpy.ops.import_scene.gltf(filepath=path)

    print("\n-- ИЕРАРХИЯ --")
    for o in bpy.data.objects:
        parent = o.parent.name if o.parent else "-"
        print(f"  {o.name:34s} type={o.type:9s} parent={parent}")
        print(f"      loc={tuple(round(v,4) for v in o.location)} "
              f"scale={tuple(round(v,4) for v in o.scale)}")
        print(f"      matrix_world translation={tuple(round(v,4) for v in o.matrix_world.translation)}")

    print("\n-- МЕШИ: размеры --")
    dg = bpy.context.evaluated_depsgraph_get()
    for m in [o for o in bpy.data.objects if o.type == 'MESH']:
        ev = m.evaluated_get(dg)
        me = ev.to_mesh()
        mw = ev.matrix_world
        if me and len(me.vertices):
            pts = [mw @ v.co for v in me.vertices]
            mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
            mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
            print(f"  {m.name}: verts={len(me.vertices)}")
            print(f"    deformed bbox min={tuple(round(v,4) for v in mn)}")
            print(f"    deformed bbox max={tuple(round(v,4) for v in mx)}")
            print(f"    size={tuple(round(v,4) for v in (mx-mn))}")
        ev.to_mesh_clear()

        bb = [m.matrix_world @ Vector(c) for c in m.bound_box]
        bmn = Vector((min(p.x for p in bb), min(p.y for p in bb), min(p.z for p in bb)))
        bmx = Vector((max(p.x for p in bb), max(p.y for p in bb), max(p.z for p in bb)))
        print(f"    bound_box size={tuple(round(v,4) for v in (bmx-bmn))}")

    print("\n-- АРМАТУРА: кости --")
    for a in [o for o in bpy.data.objects if o.type == 'ARMATURE']:
        print(f"  {a.name}: bones={len(a.data.bones)}")
        print(f"    matrix_world scale={tuple(round(v,4) for v in a.matrix_world.to_scale())}")
        heads = [a.matrix_world @ b.head_local for b in a.data.bones]
        if heads:
            mn = Vector((min(p.x for p in heads), min(p.y for p in heads), min(p.z for p in heads)))
            mx = Vector((max(p.x for p in heads), max(p.y for p in heads), max(p.z for p in heads)))
            print(f"    heads bbox size={tuple(round(v,4) for v in (mx-mn))}")
        # первые 6 костей
        for b in list(a.data.bones)[:6]:
            h = a.matrix_world @ b.head_local
            t = a.matrix_world @ b.tail_local
            print(f"      {b.name:30s} head={tuple(round(v,3) for v in h)} "
                  f"tail={tuple(round(v,3) for v in t)} len={b.length:.4f}")


dump(FBX, "FBX")
dump(GLB, "GLB")
