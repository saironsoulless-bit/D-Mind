"""
СБОРКА МАСТЕР-МОДЕЛИ: меш GLB + скелет в T-позе + человеческие имена.

Почему так:
  • меш, UV, текстуры и веса вершин — родные из GLB, ничего не теряем
  • rest-поза переводится в T (руки горизонтально, ноги прямо) — тогда
    Mixamo-анимации лягут нативно
  • кости и группы вершин переименовываются в человеческие имена
    (Hips, Spine, Left Arm…) — по готовому маппингу

ВАЖНО: скрутка (roll) костей НЕ меняется — крутим только направление,
поэтому меш не выкручивается.

Запуск:
  blender --background --factory-startup --python build_master2.py
"""
import bpy
import os
import json
from mathutils import Vector, Matrix

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
TPOSE = r"C:\SAIRON\Roxy\Model\T-Pose.fbx"
MAP_JSON = r"C:\SAIRON\Roxy\Docs\bone_map.json"
OUT_DIR = r"C:\SAIRON\Roxy\Model"
TEX_DIR = os.path.join(OUT_DIR, "Textures")
OUT_FBX = os.path.join(OUT_DIR, "Roxy_Master2.fbx")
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
        print("НЕТ GLB-арматуры"); return
    print(f"GLB: костей={len(glb_arm.data.bones)}, мешей="
          f"{len([o for o in bpy.context.scene.objects if o.type=='MESH'])}")

    fbx_arm, fbx_objects = import_fbx()
    if fbx_arm is None:
        print("НЕТ FBX-арматуры"); return
    print(f"FBX: костей={len(fbx_arm.data.bones)}")

    with open(MAP_JSON, 'r', encoding='utf-8-sig') as f:
        raw = json.load(f)
    # fbx -> glb
    fbx_to_glb = {p['fbx']: p['glb'] for p in raw}
    glb_to_fbx = {p['glb']: p['fbx'] for p in raw}
    print(f"пар в маппинге: {len(fbx_to_glb)}")

    # ---------- 1. ставим GLB-скелет в T-позу ----------
    bpy.context.view_layer.objects.active = glb_arm
    bpy.ops.object.mode_set(mode='POSE')

    # порядок: родители раньше детей
    def depth(name):
        b = glb_arm.data.bones.get(name)
        return len(b.parent_recursive) if b else 0

    ordered = sorted(glb_to_fbx.keys(), key=depth)
    done, skipped = 0, 0

    for glb_name in ordered:
        fbx_name = glb_to_fbx[glb_name]
        if fbx_name not in fbx_arm.data.bones:
            skipped += 1; continue
        if glb_name not in glb_arm.pose.bones:
            skipped += 1; continue

        fb = fbx_arm.data.bones[fbx_name]
        pb = glb_arm.pose.bones[glb_name]

        # направление кости в эталоне (в пространстве FBX-арматуры)
        d_fbx = (fb.tail_local - fb.head_local)
        if d_fbx.length < 1e-7:
            skipped += 1; continue
        d_fbx.normalize()

        # текущее направление нашей кости (в пространстве GLB-арматуры)
        d_cur = (pb.tail - pb.head)
        if d_cur.length < 1e-7:
            skipped += 1; continue
        d_cur.normalize()

        # поворот, совмещающий направления; скрутку НЕ трогаем
        q = d_cur.rotation_difference(d_fbx)
        if q.angle < 1e-6:
            done += 1; continue

        M = pb.matrix.copy()
        rot = q.to_matrix().to_4x4()
        newM = rot @ M
        newM.translation = M.translation
        pb.matrix = newM
        done += 1

    bpy.context.view_layer.update()
    print(f"выровнено костей: {done}, пропущено: {skipped}")

    bpy.ops.pose.select_all(action='SELECT')
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    print("T-поза применена как REST")

    # ---------- 2. переименование костей ----------
    renamed = 0
    for glb_name, fbx_name in glb_to_fbx.items():
        b = glb_arm.data.bones.get(glb_name)
        if b is None:
            continue
        # не переименовываем, если имя уже занято
        if glb_arm.data.bones.get(fbx_name) is not None and fbx_name != glb_name:
            continue
        b.name = fbx_name
        renamed += 1
    print(f"переименовано костей: {renamed}")

    # ---------- 3. переименование групп вершин ----------
    vg_done = 0
    for obj in [o for o in bpy.context.scene.objects if o.type == 'MESH']:
        for vg in obj.vertex_groups:
            if vg.name in glb_to_fbx:
                new_name = glb_to_fbx[vg.name]
                try:
                    vg.name = new_name
                    vg_done += 1
                except Exception:
                    pass
    print(f"переименовано групп вершин: {vg_done}")

    # ---------- 4. удаляем FBX-объекты ----------
    for o in fbx_objects:
        try:
            bpy.data.objects.remove(o, do_unlink=True)
        except Exception:
            pass
    print("FBX-объекты удалены")

    # ---------- 5. нормализация роста ----------
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    dg = bpy.context.evaluated_depsgraph_get()
    zmin, zmax = 1e9, -1e9
    for m in meshes:
        ev = m.evaluated_get(dg)
        me = ev.to_mesh()
        for v in me.vertices:
            w = m.matrix_world @ v.co
            zmin = min(zmin, w.z); zmax = max(zmax, w.z)
        ev.to_mesh_clear()

    h = zmax - zmin
    print(f"рост сейчас: {h:.3f}")
    if h > 0.01:
        s = TARGET_HEIGHT / h
        for o in bpy.context.scene.objects:
            if o.parent is None:
                o.scale = o.scale * s
                o.location = o.location * s
        bpy.context.view_layer.update()
        print(f"масштаб {s:.4f} -> {TARGET_HEIGHT}")

    # ---------- 6. текстуры ----------
    os.makedirs(TEX_DIR, exist_ok=True)
    for img in bpy.data.images:
        if not img.name or img.name == 'Render Result':
            continue
        path = os.path.join(TEX_DIR, img.name if '.' in img.name else img.name + '.png')
        try:
            if img.size[0] == 0 or img.size[1] == 0:
                continue
            img.filepath_raw = path
            img.file_format = 'PNG'
            img.save()
        except Exception as e:
            print("текстура не сохранена:", img.name, e)

    # ---------- 7. экспорт ----------
    meshes_all = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    total_verts = 0
    for m in meshes_all:
        total_verts += len(m.data.vertices)
    print(f"МЕШЕЙ: {len(meshes_all)}, ВЕРШИН: {total_verts}, " +
          f"костей: {len(glb_arm.data.bones)}")
    for m in meshes_all:
        print(f"  {m.name}: verts={len(m.data.vertices)} " +
              f"groups={len(m.vertex_groups)} mods={[md.type for md in m.modifiers]}")
    bpy.ops.object.select_all(action='DESELECT')
    for o in bpy.context.scene.objects:
        if o.type in {'ARMATURE', 'MESH'}:
            o.select_set(True)
    bpy.context.view_layer.objects.active = glb_arm

    print("экспорт...")
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=False,
        embed_textures=False,
        path_mode='RELATIVE',
        use_mesh_modifiers=False,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        bake_anim=False,
    )
    print("готово:", OUT_FBX, os.path.getsize(OUT_FBX) // (1024 * 1024), "МБ")


main()
