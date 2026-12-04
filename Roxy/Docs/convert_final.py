"""
КОНВЕРТАЦИЯ GLB -> FBX с выносом текстур (исправленная).

Ключевые исправления:
  * явная нормализация масштаба: приводим рост к 1.75 м и применяем к корню
  * правильные пути изображений: filepath задаётся ДО save(), иначе Blender
    оставляет packed-копию и FBX ссылается в пустоту

Запуск:
  blender --background --factory-startup --python convert_final.py
"""
import bpy
import os
import math
from mathutils import Vector

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
OUT_DIR = r"C:\SAIRON\Roxy\Model"
TEX_DIR = os.path.join(OUT_DIR, "Textures")
OUT_FBX = os.path.join(OUT_DIR, "Roxy_Game_Textured.fbx")
TARGET_HEIGHT = 1.75


def mesh_world_points(meshes, limit_per_mesh=3000):
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for m in meshes:
        ev = m.evaluated_get(dg)
        me = ev.to_mesh()
        if me and len(me.vertices):
            mw = ev.matrix_world
            step = max(1, len(me.vertices) // limit_per_mesh)
            for i in range(0, len(me.vertices), step):
                pts.append(mw @ me.vertices[i].co)
        ev.to_mesh_clear()
    return pts


def bounds(pts):
    xs = [p.x for p in pts]; ys = [p.y for p in pts]; zs = [p.z for p in pts]
    return (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs))


def main():
    print("=" * 70)
    print("ФИНАЛЬНАЯ КОНВЕРТАЦИЯ GLB -> FBX")
    print("=" * 70)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=GLB)

    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    arm = arms[0]
    print(f"костей={len(arm.data.bones)} мешей={len(meshes)} анимаций={len(bpy.data.actions)}")

    os.makedirs(TEX_DIR, exist_ok=True)

    # ---------- 1. Выгружаем текстуры: СНАЧАЛА путь, ПОТОМ save ----------
    saved = {}
    for i, img in enumerate(list(bpy.data.images)):
        if img.type != 'IMAGE' or img.size[0] == 0:
            continue

        owner = None
        for m in bpy.data.materials:
            if not m.use_nodes:
                continue
            for n in m.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image == img:
                    owner = m.name.replace('.', '_')
                    break
            if owner:
                break

        base = owner or img.name.replace('.', '_')
        fname = f"TEX_{base}_{i}.png"
        path = os.path.join(TEX_DIR, fname)

        # критично: сначала распаковываем и задаём путь
        if img.packed_file:
            try:
                img.unpack(method='WRITE_LOCAL')
            except Exception:
                pass

        img.filepath = path
        img.filepath_raw = path
        img.file_format = 'PNG'
        img.source = 'FILE'

        try:
            img.save()
            saved[img.name] = path
            print(f"  {fname}  {img.size[0]}x{img.size[1]}")
        except Exception as e:
            print(f"  ОШИБКА {img.name}: {e}")

    print(f"выгружено: {len(saved)} текстур")

    # ---------- 2. Нормализация масштаба и положения ----------
    pts = mesh_world_points(meshes)
    if not pts:
        print("нет вершин"); return

    x0, x1, y0, y1, z0, z1 = bounds(pts)
    height = z1 - z0
    print(f"до нормализации: height={height:.3f} X={x1-x0:.3f} Y={y1-y0:.3f}")

    # родители-пустышки несут масштаб 0.01 — сбрасываем их
    roots = [o for o in bpy.data.objects if o.parent is None]
    for r in roots:
        r.scale = (1, 1, 1)
        r.location = (0, 0, 0)
    bpy.context.view_layer.update()

    pts = mesh_world_points(meshes)
    x0, x1, y0, y1, z0, z1 = bounds(pts)
    height = z1 - z0
    s = TARGET_HEIGHT / height if height > 1e-6 else 1.0
    print(f"после сброса родителей: height={height:.3f}, коэф={s:.5f}")

    # масштабируем корень и применяем
    for r in roots:
        r.scale = (s, s, s)
    bpy.context.view_layer.update()

    pts = mesh_world_points(meshes)
    x0, x1, y0, y1, z0, z1 = bounds(pts)

    # ставим ступни на пол, центр по X/Y
    for r in roots:
        r.location.x -= (x0 + x1) * 0.5
        r.location.y -= (y0 + y1) * 0.5
        r.location.z -= z0
    bpy.context.view_layer.update()

    pts = mesh_world_points(meshes)
    x0, x1, y0, y1, z0, z1 = bounds(pts)
    print(f"после нормализации: height={z1-z0:.3f} X={x1-x0:.3f} Y={y1-y0:.3f} " +
          f"minZ={z0:.4f}")

    # ---------- 2.5 ФИКС BIND-ПОЗЫ ----------
    # Bind-поза модели сломана (присед вместо T). Ставим скелет в T-позу
    # из кадра 0 клипа ROXY_00006_Anim и ПРИМЕНЯЕМ её как новую rest-позу.
    # Это меняет bind-матрицы меша — модель начнёт стоять в T.
    try:
        arm.data.pose_position = 'POSE'
        tpose = None
        for act in bpy.data.actions:
            if 'ROXY_00006' in act.name:
                tpose = act
                break
        if tpose is not None:
            if arm.animation_data is None:
                arm.animation_data_create()
            arm.animation_data.action = tpose
            fr = int(tpose.frame_range[0])
            bpy.context.scene.frame_set(fr)
            bpy.context.view_layer.update()
            print(f"T-поза взята из {tpose.name}, кадр {fr}")

            bpy.context.view_layer.objects.active = arm
            bpy.ops.object.mode_set(mode='POSE')
            bpy.ops.pose.select_all(action='SELECT')
            bpy.ops.pose.armature_apply(selected=False)
            bpy.ops.object.mode_set(mode='OBJECT')
            print("T-поза применена как rest")
        else:
            print("клип ROXY_00006 не найден")
    except Exception as e:
        print("ошибка фикса bind-позы:", e)

    # ---------- 3. Экспорт ----------
    bpy.ops.object.select_all(action='DESELECT')
    for o in bpy.data.objects:
        if o.type in {'ARMATURE', 'MESH'}:
            o.select_set(True)
    bpy.context.view_layer.objects.active = arm

    print("\nэкспорт...")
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
        bake_anim_simplify_factor=0.0,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
    )

    size = os.path.getsize(OUT_FBX) / (1024 * 1024)
    print(f"[OK] {OUT_FBX} ({size:.1f} MB)")

    # ---------- 4. Проверка ----------
    print("\nпроверка материалов:")
    for m in bpy.data.materials:
        if not m.use_nodes:
            continue
        for n in m.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image:
                print(f"  {m.name} <- {os.path.basename(n.image.filepath)} "
                      f"exists={os.path.exists(bpy.path.abspath(n.image.filepath))}")


main()
