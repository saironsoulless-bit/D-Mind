"""
ПЕРЕНОС ВЕСОВ КОНЧИКА ХВОСТА.

Проблема: в T-Pose.fbx хвост имеет только кости Tail 1..5, все вершины
хвоста привязаны к ним. Кончик визуально обрывается на Tail 5.

Что делаем:
  1. добавляем в арматуру три кости кончика (TailF, TailEND, TailEND_end)
     как продолжение цепочки
  2. вершины, привязанные к Tail 5 и лежащие далеко от её головы,
     перевешиваем на новые кости по расстоянию вдоль хвоста
  3. экспортируем
"""
import bpy
import os
from mathutils import Vector

FBX = r"C:\SAIRON\Roxy\Model\T-Pose.fbx"
OUT = r"C:\SAIRON\Roxy\Model\T-Pose_Tail.fbx"

TAIL_LAST = "Tail 5"
NEW_BONES = ["TipA", "TipB"]
SEG_LEN = [0.20, 0.22]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX)

    arms = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if not arms or not meshes:
        print("НЕТ АРМАТУРЫ ИЛИ МЕША")
        return
    arm = arms[0]
    me = meshes[0]
    print(f"арматура={arm.name} костей={len(arm.data.bones)} меш={me.name} вершин={len(me.data.vertices)}")

    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')

    last = arm.data.edit_bones.get(TAIL_LAST)
    if last is None:
        print(f"НЕТ КОСТИ {TAIL_LAST}")
        bpy.ops.object.mode_set(mode='OBJECT')
        return

    # направление продолжения — ОБЩАЯ ось хвоста от Tail 1 к Tail 5
    first = arm.data.edit_bones.get("Tail 1")
    # Направление из GLB: TailE -> TailEND_end = (0.20, -0.53, -0.80) в Unity.
    # Пересчёт Unity -> Blender: (x, y, z) -> (x, -z, y)
    #   => (0.20, 0.80, -0.53), нормируем
    raw = Vector((0.204, 0.816, -0.541)).normalized()
    print(f"ось хвоста Tail1->Tail5: ({raw.x:.3f},{raw.y:.3f},{raw.z:.3f})")
    # проверяем знак: продолжение должно уводить от тела
    print(f"  Tail1.head=({first.head.x:.3f},{first.head.y:.3f},{first.head.z:.3f})")
    print(f"  Tail5.tail=({last.tail.x:.3f},{last.tail.y:.3f},{last.tail.z:.3f})")
    direction = raw
    cur_tail = last.tail.copy()
    cur_name = TAIL_LAST

    for name, seg in zip(NEW_BONES, SEG_LEN):
        if arm.data.edit_bones.get(name):
            cur_name = name
            cur_tail = arm.data.edit_bones[name].tail.copy()
            continue
        nb = arm.data.edit_bones.new(name)
        nb.head = cur_tail.copy()
        nb.tail = cur_tail + direction * seg
        nb.parent = arm.data.edit_bones[cur_name]
        nb.use_connect = True
        cur_tail = nb.tail.copy()
        cur_name = name
        print(f"добавлена кость {name} длиной {seg}")

    bpy.ops.object.mode_set(mode='OBJECT')

    # группы весов для новых костей
    for name in NEW_BONES:
        if name not in me.vertex_groups:
            me.vertex_groups.new(name=name)

    # геометрия: перевешиваем вершины Tail 5, лежащие далеко
    vg_last = me.vertex_groups.get(TAIL_LAST)
    if vg_last is None:
        print("НЕТ ГРУППЫ Tail 5")
        return

    b_last = arm.data.bones.get(TAIL_LAST)
    head_w = arm.matrix_world @ b_last.head_local
    tail_w = arm.matrix_world @ b_last.tail_local
    axis = (tail_w - head_w)
    axis_len = axis.length
    if axis_len < 1e-6:
        print("НУЛЕВАЯ ДЛИНА Tail 5")
        return
    axis_n = axis.normalized()

    moved = 0
    for v in me.data.vertices:
        w = None
        for g in v.groups:
            if g.group == vg_last.index:
                w = g.weight
                break
        if w is None or w < 0.05:
            continue

        p = me.matrix_world @ v.co
        t = (p - head_w).dot(axis_n) / axis_len   # 0 у головы, 1 у кончика
        if t < 0.6:
            continue

        # доля, уходящая на новые кости
        k = min(1.0, (t - 0.6) / 0.4)
        each = w * k / len(NEW_BONES)
        for name in NEW_BONES:
            me.vertex_groups[name].add([v.index], each, 'REPLACE')
        vg_last.add([v.index], w * (1.0 - k), 'REPLACE')
        moved += 1

    print(f"перевешено вершин кончика: {moved}")

    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(
        filepath=OUT,
        use_selection=True,
        embed_textures=False,
        path_mode='RELATIVE',
        use_mesh_modifiers=False,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        bake_anim=False,
    )
    print("готово:", OUT, os.path.getsize(OUT) // 1024, "КБ")


main()
