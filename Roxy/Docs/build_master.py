"""
СБОРКА МАСТЕР-СКЕЛЕТА: GLB-меш + T-поза из T-Pose.fbx

Задача:
  • меш и текстуры — из GLB (у FBX их нет)
  • кости и имена — из GLB (чтобы веса вершин совпали сами)
  • REST-ПОЗА — из T-Pose.fbx (там настоящая T)

Как:
  1. импортируем GLB
  2. импортируем T-Pose.fbx
  3. для каждой пары костей (по маппингу) ставим pose-bone GLB
     в мировую ориентацию соответствующей кости FBX
  4. применяем позу как REST
  5. удаляем FBX-объекты, экспортируем FBX с текстурами

Запуск:
  blender --background --factory-startup --python build_master.py
"""
import bpy
import os
import json
from mathutils import Vector, Matrix, Quaternion

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
TPOSE = r"C:\SAIRON\Roxy\Model\T-Pose.fbx"
MAP_JSON = r"C:\SAIRON\Roxy\Docs\bone_map.json"
OUT_DIR = r"C:\SAIRON\Roxy\Model"
TEX_DIR = os.path.join(OUT_DIR, "Textures")
OUT_FBX = os.path.join(OUT_DIR, "Roxy_Master_Tpose.fbx")
TARGET_HEIGHT = 1.75


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_glb():
    bpy.ops.import_scene.gltf(filepath=GLB)
    arms = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE']
    return arms[0] if arms else None


def import_fbx():
    before = set(o.name for o in bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=TPOSE)
    after = [o for o in bpy.context.scene.objects if o.name not in before]
    arms = [o for o in after if o.type == 'ARMATURE']
    return arms[0] if arms else None, after


def main():
    clear()

    glb_arm = import_glb()
    if glb_arm is None:
        print("НЕТ GLB-арматуры")
        return
    print(f"GLB арматура: {glb_arm.name}, костей={len(glb_arm.data.bones)}")

    fbx_arm, fbx_objects = import_fbx()
    if fbx_arm is None:
        print("НЕТ FBX-арматуры")
        return
    print(f"FBX арматура: {fbx_arm.name}, костей={len(fbx_arm.data.bones)}")

    with open(MAP_JSON, 'r', encoding='utf-8-sig') as f:
        pairs = json.load(f)
    print(f"пар в маппинге: {len(pairs)}")

    # ---------- ставим pose-bones GLB по ориентации FBX ----------
    bpy.context.view_layer.objects.active = glb_arm
    bpy.ops.object.mode_set(mode='POSE')

    fbx_world = fbx_arm.matrix_world
    glb_world_inv = glb_arm.matrix_world.inverted()

    ordered = sorted(pairs, key=lambda p: len(
        glb_arm.data.bones[p['glb']].parent_recursive))

    done = 0
    skipped = []

    for p in ordered:
        fbx_name, glb_name = p['fbx'], p['glb']
        if fbx_name not in fbx_arm.data.bones:
            skipped.append(f"{fbx_name} нет в FBX")
            continue
        if glb_name not in glb_arm.data.bones:
            skipped.append(f"{glb_name} нет в GLB")
            continue

        fbx_bone = fbx_arm.data.bones[fbx_name]
        pb = glb_arm.pose.bones[glb_name]

        # желаемая мировая матрица поворота
        target_world = fbx_world @ fbx_bone.matrix_local
        target_quat = target_world.to_quaternion()

        # переводим в пространство арматуры GLB
        M = glb_world_inv @ fbx_world @ fbx_bone.matrix_local
        # сохраняем положение головы текущей кости
        head = pb.matrix.translation.copy()
        newm = M.to_quaternion().to_matrix().to_4x4()
        newm.translation = head
        pb.matrix = newm
        done += 1

    bpy.context.view_layer.update()
    print(f"выставлено костей: {done}")
    if skipped:
        print(f"пропущено: {len(skipped)}")
        for s in skipped[:10]:
            print("   ", s)

    bpy.ops.pose.select_all(action='SELECT')
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    print("поза применена как REST")

    # ---------- удаляем FBX-объекты ----------
    for o in fbx_objects:
        try:
            bpy.data.objects.remove(o, do_unlink=True)
        except Exception:
            pass
    print("FBX-объекты удалены")

    # ---------- нормализация роста ----------
    meshes = [o for o in bpy.context.scene.objects
              if o.type == 'MESH' and o.name != 'Body']
    if not meshes:
        meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']

    dg = bpy.context.evaluated_depsgraph_get()
    zmin, zmax = 1e9, -1e9
    for m in meshes:
        ev = m.evaluated_get(dg)
        me = ev.to_mesh()
        for v in me.vertices:
            w = m.matrix_world @ v.co
            zmin = min(zmin, w.z)
            zmax = max(zmax, w.z)
        ev.to_mesh_clear()

    h = zmax - zmin
    print(f"текущий рост: {h:.3f}")
    if h > 0.01:
        s = TARGET_HEIGHT / h
        for o in bpy.context.scene.objects:
            if o.parent is None:
                o.scale = o.scale * s
                o.location = o.location * s
        bpy.context.view_layer.update()
        print(f"масштаб {s:.4f} → рост {TARGET_HEIGHT}")

    # ---------- пути текстур ----------
    os.makedirs(TEX_DIR, exist_ok=True)
    for img in bpy.data.images:
        if not img.name or img.name == 'Render Result':
            continue
        path = os.path.join(TEX_DIR, img.name if '.' in img.name else img.name + '.png')
        try:
            if img.packed_file is not None:
                img.filepath_raw = path
                img.file_format = 'PNG'
                img.save()
                img.packed_file = None
            else:
                img.filepath_raw = path
                img.file_format = 'PNG'
                img.save()
        except Exception as e:
            print("текстура не сохранена:", img.name, e)

    # ---------- экспорт ----------
    bpy.ops.object.select_all(action='DESELECT')
    for o in bpy.context.scene.objects:
        if o.type in {'ARMATURE', 'MESH'}:
            o.select_set(True)
    bpy.context.view_layer.objects.active = glb_arm

    print("экспорт...")
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        embed_textures=False,
        path_mode='RELATIVE',
        use_mesh_modifiers=False,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
    )
    print("готово:", OUT_FBX, os.path.getsize(OUT_FBX) // (1024 * 1024), "МБ")


main()
