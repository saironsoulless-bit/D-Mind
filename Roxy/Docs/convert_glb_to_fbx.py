"""
КОНВЕРТАЦИЯ: игровой GLB Roxy -> FBX со встроенными текстурами.

Что делает:
  1. Импортирует GLB (137 костей, 3 меша, 122 анимации, текстуры внутри)
  2. Применяет трансформации (убирает 0.01-масштаб от Sketchfab)
  3. Экспортирует FBX с ВСТРОЕННЫМИ текстурами и всеми анимациями

Результат: один самодостаточный FBX, который Unity импортирует
с родными текстурами и всеми костями — без ретаргета и без подмены мешей.

Запуск:
  blender --background --factory-startup --python convert_glb_to_fbx.py
"""
import bpy
import os
import math
from mathutils import Matrix

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
OUT_FBX = r"C:\SAIRON\Roxy\Model\Roxy_Game_Textured.fbx"
OUT_BLEND = r"C:\SAIRON\Roxy\Model\Roxy_Game_Textured.blend"


def main():
    print("=" * 70)
    print("КОНВЕРТАЦИЯ GLB -> FBX")
    print("=" * 70)

    # ---------- импорт ----------
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=GLB)

    objs = list(bpy.data.objects)
    arms = [o for o in objs if o.type == 'ARMATURE']
    meshes = [o for o in objs if o.type == 'MESH']
    print(f"импортировано: объектов={len(objs)} арматур={len(arms)} мешей={len(meshes)}")
    print(f"анимаций: {len(bpy.data.actions)}")
    print(f"материалов: {len(bpy.data.materials)}  изображений: {len(bpy.data.images)}")

    if not arms:
        print("ОШИБКА: нет арматуры")
        return

    arm = arms[0]
    print(f"арматура: {arm.name}, костей={len(arm.data.bones)}")

    # ---------- нормализация трансформаций ----------
    # Убираем служебные пустышки Sketchfab, оставляем арматуру + меши
    bpy.ops.object.select_all(action='DESELECT')

    # Применяем масштаб/поворот ко всем объектам, у которых есть родитель-пустышка
    for o in objs:
        if o.type == 'EMPTY':
            continue

    # Проще: применяем трансформации к арматуре и мешам
    for o in [arm] + meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    # Проверяем итоговый размер
    import mathutils
    dg = bpy.context.evaluated_depsgraph_get()
    allpts = []
    for m in meshes:
        ev = m.evaluated_get(dg)
        me = ev.to_mesh()
        if me:
            mw = ev.matrix_world
            step = max(1, len(me.vertices) // 2000)
            for i in range(0, len(me.vertices), step):
                allpts.append(mw @ me.vertices[i].co)
        ev.to_mesh_clear()

    if allpts:
        xs = [p.x for p in allpts]; ys = [p.y for p in allpts]; zs = [p.z for p in allpts]
        print(f"габарит меша: X={max(xs)-min(xs):.3f} Y={max(ys)-min(ys):.3f} Z={max(zs)-min(zs):.3f}")

        # ставим на пол и в центр
        height = max(zs) - min(zs)
        if height > 0.001:
            objs_to_move = [arm] + meshes
            for o in objs_to_move:
                o.location.z -= min(zs)
                o.location.x -= (max(xs) + min(xs)) * 0.5
                o.location.y -= (max(ys) + min(ys)) * 0.5
            bpy.context.view_layer.update()
            print(f"выставлено на пол, высота={height:.3f}")

    # ---------- текстуры: убеждаемся, что упакованы ----------
    packed = 0
    for img in bpy.data.images:
        if img.source == 'FILE' and not img.packed_file:
            try:
                img.pack()
                packed += 1
            except Exception as e:
                print(f"  не упакован {img.name}: {e}")
    print(f"упаковано изображений: {packed} / {len(bpy.data.images)}")

    # ---------- проверка материалов ----------
    for m in bpy.data.materials:
        if not m.use_nodes:
            continue
        tex_nodes = [n for n in m.node_tree.nodes if n.type == 'TEX_IMAGE']
        imgs = [n.image.name if n.image else "None" for n in tex_nodes]
        print(f"  материал '{m.name}': текстурных нод={len(tex_nodes)} -> {imgs[:3]}")

    # ---------- экспорт FBX ----------
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)

    bpy.ops.object.select_all(action='DESELECT')
    for o in [arm] + meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm

    print("\nэкспорт FBX с анимациями и встроенными текстурами...")
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        embed_textures=True,          # текстуры внутрь FBX
        path_mode='COPY',
        use_mesh_modifiers=False,
        mesh_smooth_type='FACE',
        use_tspace=False,
        use_custom_props=False,
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        use_armature_deform_only=False,
        bake_anim=True,               # все анимации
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
    print(f"[OK] FBX сохранён: {OUT_FBX} ({size:.1f} MB)")

    # ---------- сохраняем .blend для отладки ----------
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    print(f"[OK] blend сохранён: {OUT_BLEND}")


main()
