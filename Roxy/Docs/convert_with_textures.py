"""
КОНВЕРТАЦИЯ (шаг 2): выгружает текстуры из GLB отдельными PNG и
переэкспортирует FBX так, чтобы Unity их подхватила.

Причина: Blender умеет встраивать текстуры в FBX, но Unity НЕ извлекает
встроенные текстуры. Нужны отдельные файлы рядом с FBX — тогда Unity
свяжет их автоматически по именам.

Запуск:
  blender --background --factory-startup --python convert_with_textures.py
"""
import bpy
import os
import shutil

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
OUT_DIR = r"C:\SAIRON\Roxy\Model"
TEX_DIR = os.path.join(OUT_DIR, "Textures")
OUT_FBX = os.path.join(OUT_DIR, "Roxy_Game_Textured.fbx")


def main():
    print("=" * 70)
    print("КОНВЕРТАЦИЯ С ВЫНОСОМ ТЕКСТУР")
    print("=" * 70)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=GLB)

    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    arm = arms[0]
    print(f"арматура={arm.name} костей={len(arm.data.bones)} мешей={len(meshes)} " +
          f"анимаций={len(bpy.data.actions)}")

    os.makedirs(TEX_DIR, exist_ok=True)

    # ---------- 1. Выгружаем все изображения в PNG ----------
    saved = {}
    for i, img in enumerate(list(bpy.data.images)):
        if img.type != 'IMAGE' or img.size[0] == 0:
            continue

        # осмысленное имя: по материалу, который её использует
        use_name = None
        for m in bpy.data.materials:
            if not m.use_nodes:
                continue
            for n in m.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image == img:
                    use_name = m.name.replace('.', '_')
                    break
            if use_name:
                break

        base = use_name or img.name.replace('.', '_')
        fname = f"TEX_{base}_{i}.png"
        path = os.path.join(TEX_DIR, fname)

        try:
            img.filepath_raw = path
            img.file_format = 'PNG'
            img.save()
            saved[img.name] = path
            print(f"  сохранено: {fname}  {img.size[0]}x{img.size[1]}")
        except Exception as e:
            print(f"  ошибка сохранения {img.name}: {e}")

    print(f"выгружено текстур: {len(saved)}")

    # ---------- 2. Нормализация трансформаций ----------
    for o in [arm] + meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for m in meshes:
        ev = m.evaluated_get(dg)
        me = ev.to_mesh()
        if me:
            mw = ev.matrix_world
            step = max(1, len(me.vertices) // 2000)
            for i in range(0, len(me.vertices), step):
                pts.append(mw @ me.vertices[i].co)
        ev.to_mesh_clear()

    if pts:
        xs=[p.x for p in pts]; ys=[p.y for p in pts]; zs=[p.z for p in pts]
        h = max(zs)-min(zs)
        for o in [arm] + meshes:
            o.location.z -= min(zs)
            o.location.x -= (max(xs)+min(xs))*0.5
            o.location.y -= (max(ys)+min(ys))*0.5
        bpy.context.view_layer.update()
        print(f"габарит: X={max(xs)-min(xs):.3f} Y={max(ys)-min(ys):.3f} Z={h:.3f}")

    # ---------- 3. Пере-указываем текстуры на внешние файлы ----------
    for img in bpy.data.images:
        if img.name in saved:
            img.filepath = saved[img.name]
            img.source = 'FILE'
            img.filepath_raw = saved[img.name]

    # ---------- 4. Экспорт FBX с путями на внешние текстуры ----------
    bpy.ops.object.select_all(action='DESELECT')
    for o in [arm] + meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm

    print("\nэкспорт FBX...")
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        embed_textures=False,       # текстуры отдельными файлами
        path_mode='RELATIVE',       # относительные пути -> Unity найдёт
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

    size = os.path.getsize(OUT_FBX) / (1024*1024)
    print(f"[OK] FBX: {OUT_FBX} ({size:.1f} MB)")
    print(f"[OK] текстуры: {TEX_DIR}")


main()
