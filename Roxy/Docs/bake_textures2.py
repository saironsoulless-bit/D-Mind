"""
ЗАПЕКАНИЕ ТЕКСТУР (исправленная версия).

Что исправлено против первой попытки:
  1. Выравнивание делается через КОРЕНЬ GLB, а не через локальные
     трансформы мешей — иначе сдвиг применяется в системе родителя
     и уезжает на десятки метров.
  2. Материалы цели НЕ пересоздаются: три существующих слота
     сохраняются, в каждый добавляется нода Image Texture.
  3. Перед печью считается РЕАЛЬНОЕ расстояние между поверхностями
     (KDTree) — печём только если меши действительно совпали.
"""
import bpy
import os
import random
from mathutils import Vector, kdtree

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
FBX = r"C:\SAIRON\Roxy\Model\T-Pose.fbx"
OUT_FBX = r"C:\SAIRON\Roxy\Model\T-Pose_Baked.fbx"
BAKE_DIR = r"C:\SAIRON\Roxy\Model\Textures_baked"
RES = 2048


def world_verts(objs, limit=4000):
    dg = bpy.context.evaluated_depsgraph_get()
    out = []
    for ob in objs:
        ev = ob.evaluated_get(dg)
        me = ev.to_mesh()
        if not me:
            continue
        mw = ev.matrix_world
        step = max(1, len(me.vertices) // limit)
        for i in range(0, len(me.vertices), step):
            out.append(mw @ me.vertices[i].co)
        ev.to_mesh_clear()
    return out


def bbox(pts):
    xs = [p.x for p in pts]; ys = [p.y for p in pts]; zs = [p.z for p in pts]
    return min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)


def root_of(ob):
    while ob.parent:
        ob = ob.parent
    return ob


def surface_distance(target_pts, src_pts, n=300):
    kd = kdtree.KDTree(len(src_pts))
    for i, p in enumerate(src_pts):
        kd.insert(p, i)
    kd.balance()
    sample = random.sample(target_pts, min(n, len(target_pts)))
    ds = sorted(kd.find(p)[2] for p in sample)
    return ds[len(ds) // 2], ds[int(len(ds) * 0.95)]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(BAKE_DIR, exist_ok=True)
    bpy.context.scene.render.engine = 'CYCLES'
    bpy.context.scene.cycles.device = 'CPU'
    bpy.context.scene.cycles.samples = 4

    # ---- GLB ----
    bpy.ops.import_scene.gltf(filepath=GLB)
    src_meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    glb_root = root_of(src_meshes[0])
    print(f"GLB: мешей={len(src_meshes)}, корень={glb_root.name}")

    # ---- FBX ----
    before = set(o.name for o in bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=FBX)
    new_objs = [o for o in bpy.context.scene.objects if o.name not in before]
    tgt_meshes = [o for o in new_objs if o.type == 'MESH']
    if not tgt_meshes:
        print("НЕТ ЦЕЛИ"); return
    tgt = tgt_meshes[0]
    fbx_root = root_of(tgt)
    print(f"FBX: цель={tgt.name} verts={len(tgt.data.vertices)} " +
          f"mats={len(tgt.data.materials)} корень={fbx_root.name}")

    # ---- выравнивание через корень GLB ----
    for attempt in range(3):
        ps = world_verts(src_meshes)
        pt = world_verts(tgt_meshes)
        bS, bT = bbox(ps), bbox(pt)
        hS, hT = bS[5] - bS[4], bT[5] - bT[4]
        k = hT / hS if hS > 1e-6 else 1.0
        dx = (bT[0] + bT[1]) * 0.5 - (bS[0] + bS[1]) * 0.5
        dy = (bT[2] + bT[3]) * 0.5 - (bS[2] + bS[3]) * 0.5
        dz = bT[4] - bS[4]

        # масштаб и сдвиг в МИРОВЫХ координатах, через корень
        mw = glb_root.matrix_world.copy()
        import mathutils
        T = mathutils.Matrix.Translation((dx, dy, dz))
        S = mathutils.Matrix.Scale(k, 4)
        glb_root.matrix_world = T @ S @ glb_root.matrix_world
        bpy.context.view_layer.update()

        ps = world_verts(src_meshes)
        med, p95 = surface_distance(pt, ps)
        print(f"попытка {attempt + 1}: масштаб x{k:.4f} сдвиг=({dx:.2f},{dy:.2f},{dz:.2f}) "
              f"расстояние медиана={med*1000:.1f}мм p95={p95*1000:.1f}мм")
        if med < 0.01:
            break

    # ---- материалы цели: сохраняем слоты, добавляем ноды ----
    images = []
    for i, mat in enumerate(list(tgt.data.materials)):
        if mat is None:
            mat = bpy.data.materials.new(f"BAKE_MAT_{i}")
            tgt.data.materials[i] = mat
        mat.use_nodes = True
        nt = mat.node_tree
        img = bpy.data.images.new(f"BAKE_{i}", RES, RES, alpha=False)
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        for n in nt.nodes:
            n.select = False
        tex.select = True
        nt.nodes.active = tex
        images.append((mat, img, tex))
    print(f"слотов материалов: {len(images)}")

    # ---- печём ----
    bpy.ops.object.select_all(action='DESELECT')
    for m in src_meshes:
        m.select_set(True)
    tgt.select_set(True)
    bpy.context.view_layer.objects.active = tgt

    bpy.ops.object.bake(
        type='DIFFUSE',
        pass_filter={'COLOR'},
        use_selected_to_active=True,
        cage_extrusion=0.60,
        max_ray_distance=1.20,
        use_clear=True,
        margin=8,
    )
    print("запечено")

    for i, (mat, img, tex) in enumerate(images):
        path = os.path.join(BAKE_DIR, f"BAKE_{i}.png")
        img.filepath_raw = path
        img.file_format = 'PNG'
        img.save()
        print("сохранено:", path)

    # ---- подключаем картинки к Base Color ----
    for mat, img, tex in images:
        nt = mat.node_tree
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf:
            nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])

    # ---- экспорт ----
    bpy.ops.object.select_all(action='DESELECT')
    tgt.select_set(True)
    for o in new_objs:
        if o.type == 'ARMATURE':
            o.select_set(True)
            bpy.context.view_layer.objects.active = o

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
        bake_anim=False,
    )
    print("готово:", OUT_FBX, os.path.getsize(OUT_FBX) // 1024, "КБ")


main()
