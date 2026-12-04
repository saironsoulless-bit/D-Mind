"""
ПЕРЕНОС UV С МЕША GLB НА МЕШ T-Pose.fbx.
Геометрия, кости, веса не меняются — только UV-канал.
"""
import bpy
import os

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
FBX = r"C:\SAIRON\Roxy\Model\T-Pose.fbx"
OUT = r"C:\SAIRON\Roxy\Model\T-Pose_UV.fbx"
TEX = r"C:\SAIRON\Roxy\Model\Textures_uv"

bpy.ops.wm.read_factory_settings(use_empty=True)

# ---- GLB источник ----
bpy.ops.import_scene.gltf(filepath=GLB)
glb_meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
print(f"GLB мешей: {len(glb_meshes)}: {[m.name for m in glb_meshes]}")
for m in glb_meshes:
    print(f"  {m.name}: verts={len(m.data.vertices)} uv_layers={[l.name for l in m.data.uv_layers]}")

# объединяем меши GLB в один источник UV
bpy.ops.object.select_all(action='DESELECT')
for m in glb_meshes:
    m.select_set(True)
bpy.context.view_layer.objects.active = glb_meshes[0]
if len(glb_meshes) > 1:
    bpy.ops.object.join()
src = bpy.context.view_layer.objects.active
src.name = "UV_SOURCE"
print(f"источник UV: {src.name} verts={len(src.data.vertices)}")

# ---- FBX цель ----
before = set(o.name for o in bpy.context.scene.objects)
bpy.ops.import_scene.fbx(filepath=FBX)
new_objs = [o for o in bpy.context.scene.objects if o.name not in before]
target_meshes = [o for o in new_objs if o.type == 'MESH']
print(f"FBX мешей: {[m.name for m in target_meshes]}")
if not target_meshes:
    print("НЕТ ЦЕЛЕВОГО МЕША")
    raise SystemExit
tgt = target_meshes[0]
print(f"цель: {tgt.name} verts={len(tgt.data.vertices)} uv={[l.name for l in tgt.data.uv_layers]}")

# ---- Data Transfer: UV с источника на цель ----
mod = tgt.modifiers.new(name="UVDT", type='DATA_TRANSFER')
mod.object = src
mod.use_loop_data = True
mod.data_types_loops = {'UV'}
mod.loop_mapping = 'POLYINTERP_NEAREST'
mod.use_object_transform = True
mod.mix_factor = 1.0
mod.vertex_group = ''
mod.max_distance = 0.0

# применяем
bpy.context.view_layer.objects.active = tgt
bpy.ops.object.modifier_apply(modifier=mod.name)
print("UV перенесены")

# ---- сохраняем текстуры отдельными файлами ----
os.makedirs(TEX, exist_ok=True)
saved = 0
for img in bpy.data.images:
    if not img.name or img.name == 'Render Result':
        continue
    try:
        if img.size[0] == 0 or img.size[1] == 0:
            continue
        img.filepath_raw = os.path.join(TEX, img.name.replace('.', '_') + '.png')
        img.file_format = 'PNG'
        img.save()
        saved += 1
    except Exception as e:
        print("tex skip", img.name, e)
print(f"текстур сохранено: {saved}")

# ---- экспорт только цели ----
bpy.ops.object.select_all(action='DESELECT')
tgt.select_set(True)
# арматуру тоже берём
for o in new_objs:
    if o.type == 'ARMATURE':
        o.select_set(True)
        bpy.context.view_layer.objects.active = o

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
