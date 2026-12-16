"""
Конвертация talking_roxy.glb -> FBX с ПОЛНЫМ запеканием анимаций.
bake_anim_use_all_bones=True — чтобы хвост, волосы, лицо не потерялись.
"""
import bpy
import os

GLB = r"C:\SAIRON\Roxy\Model\source\talking_roxy.glb"
OUT = r"C:\SAIRON\Roxy\Model\talking_roxy.fbx"
TEX = r"C:\SAIRON\Roxy\Model\Textures_talk"

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=GLB)

arms = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE']
print(f"арматур: {len(arms)}, костей: {len(arms[0].data.bones) if arms else 0}")
print(f"действий (actions): {len(bpy.data.actions)}")

os.makedirs(TEX, exist_ok=True)
for img in bpy.data.images:
    if not img.name or img.name == 'Render Result':
        continue
    try:
        if img.size[0] == 0:
            continue
        img.filepath_raw = os.path.join(TEX, img.name if '.' in img.name else img.name + '.png')
        img.file_format = 'PNG'
        img.save()
    except Exception as e:
        print("tex skip", img.name, e)

bpy.ops.object.select_all(action='SELECT')
print("экспорт...")
bpy.ops.export_scene.fbx(
    filepath=OUT,
    use_selection=False,
    embed_textures=False,
    path_mode='RELATIVE',
    use_mesh_modifiers=False,
    mesh_smooth_type='FACE',
    add_leaf_bones=False,
    primary_bone_axis='Y',
    secondary_bone_axis='X',
    bake_anim=True,
    bake_anim_use_all_bones=True,
    bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=True,
    bake_anim_force_startend_keying=True,
    bake_anim_step=1.0,
)
print("готово:", OUT, os.path.getsize(OUT) // (1024*1024), "МБ")
