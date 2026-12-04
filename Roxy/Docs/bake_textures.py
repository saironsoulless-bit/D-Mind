"""
ЗАПЕКАНИЕ ТЕКСТУР: с поверхности GLB (у него есть текстуры) в UV-развёртку
меша T-Pose.fbx. Геометрия, кости и веса не меняются.

Результат — новые PNG, нарисованные под UV меша FBX.
"""
import bpy
import os
import mathutils

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
FBX = r"C:\SAIRON\Roxy\Model\T-Pose.fbx"
OUT_FBX = r"C:\SAIRON\Roxy\Model\T-Pose_Baked.fbx"
BAKE_DIR = r"C:\SAIRON\Roxy\Model\Textures_baked"
RES = 2048


def bounds(objs):
    xs = []; ys = []; zs = []
    dg = bpy.context.evaluated_depsgraph_get()
    for ob in objs:
        ev = ob.evaluated_get(dg)
        me = ev.to_mesh()
        if not me:
            continue
        mw = ev.matrix_world
        step = max(1, len(me.vertices) // 3000)
        for i in range(0, len(me.vertices), step):
            p = mw @ me.vertices[i].co
            xs.append(p.x); ys.append(p.y); zs.append(p.z)
        ev.to_mesh_clear()
    if not xs:
        return None
    return (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs))


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(BAKE_DIR, exist_ok=True)
    bpy.context.scene.render.engine = 'CYCLES'
    bpy.context.scene.cycles.device = 'CPU'
    bpy.context.scene.cycles.samples = 4

    # ---- GLB ----
    bpy.ops.import_scene.gltf(filepath=GLB)
    src_meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    print(f"GLB мешей: {len(src_meshes)}")

    # ---- FBX ----
    before = set(o.name for o in bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=FBX)
    new_objs = [o for o in bpy.context.scene.objects if o.name not in before]
    tgt_meshes = [o for o in new_objs if o.type == 'MESH']
    if not tgt_meshes:
        print("НЕТ ЦЕЛЕВОГО МЕША"); return
    tgt = tgt_meshes[0]
    print(f"цель: {tgt.name} verts={len(tgt.data.vertices)} mats={len(tgt.data.materials)}")

    # ---- выравнивание масштаба ----
    bS = bounds(src_meshes)
    bT = bounds([tgt])
    if bS and bT:
        hS = bS[5] - bS[4]
        hT = bT[5] - bT[4]
        print(f"рост GLB={hS:.3f} FBX={hT:.3f}")
        if hS > 1e-6:
            k = hT / hS
            for m in src_meshes:
                m.scale = [s * k for s in m.scale]
            bpy.context.view_layer.update()
            print(f"масштаб GLB x{k:.4f}")

    # центр по X/Y и низ по Z у цели — подгоняем источник
    bS = bounds(src_meshes)
    bT = bounds([tgt])
    if bS and bT:
        dx = (bT[0] + bT[1]) * 0.5 - (bS[0] + bS[1]) * 0.5
        dy = (bT[2] + bT[3]) * 0.5 - (bS[2] + bS[3]) * 0.5
        dz = bT[4] - bS[4]
        for m in src_meshes:
            m.location.x += dx
            m.location.y += dy
            m.location.z += dz
        bpy.context.view_layer.update()
        print(f"сдвиг GLB: {dx:.3f} {dy:.3f} {dz:.3f}")

    # ---- материалы цели: по одной картинке на слот ----
    mats = []
    for i in range(len(tgt.data.materials)):
        img = bpy.data.images.new(f"BAKE_{i}", RES, RES, alpha=False)
        mat = bpy.data.materials.new(f"BAKE_MAT_{i}")
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        tex.select = True
        nt.nodes.active = tex
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
        nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
        mats.append((mat, img))
    tgt.data.materials.clear()
    for mat, _ in mats:
        tgt.data.materials.append(mat)

    # ---- выделение: цель активна, источник выделен ----
    bpy.ops.object.select_all(action='DESELECT')
    for m in src_meshes:
        m.select_set(True)
    tgt.select_set(True)
    bpy.context.view_layer.objects.active = tgt

    print("запекание...")
    bpy.ops.object.bake(
        type='DIFFUSE',
        pass_filter={'COLOR'},
        use_selected_to_active=True,
        cage_extrusion=0.02,
        max_ray_distance=0.2,
        use_clear=True,
        margin=8,
    )
    print("запечено")

    # ---- сохраняем картинки ----
    saved = []
    for i, (mat, img) in enumerate(mats):
        path = os.path.join(BAKE_DIR, f"BAKE_{i}.png")
        img.filepath_raw = path
        img.file_format = 'PNG'
        img.save()
        saved.append(path)
        print("сохранено:", path)

    # ---- экспорт FBX с новыми материалами ----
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
