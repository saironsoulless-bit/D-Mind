import bpy, math

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=GLB)
for o in bpy.context.scene.objects:
    if o.animation_data: o.animation_data_clear()

bpy.context.scene.render.engine = 'BLENDER_EEVEE'
bpy.context.scene.render.resolution_x = 900
bpy.context.scene.render.resolution_y = 1000

world = bpy.data.worlds.new("W"); world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.10,0.11,0.14,1)
bpy.context.scene.world = world

light_data = bpy.data.lights.new("Sun", type='SUN'); light_data.energy = 3.0
light = bpy.data.objects.new("Sun", light_data)
bpy.context.collection.objects.link(light)
light.rotation_euler = (math.radians(50), math.radians(20), math.radians(30))

cam_data = bpy.data.cameras.new("Cam"); cam_data.lens = 50
cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
bpy.context.scene.camera = cam

views = {
  "GLB_side.png": ((3.8, 0, 1.0), (math.radians(88), 0, math.radians(90))),
  "GLB_back.png": ((0, 3.6, 1.0), (math.radians(88), 0, math.radians(180))),
}
for name, (loc, rot) in views.items():
    cam.location = loc
    cam.rotation_euler = rot
    bpy.context.scene.render.filepath = r"C:\SAIRON\Roxy\Docs\screens" + "\\" + name
    bpy.ops.render.render(write_still=True)
    print("saved", name)

# замер ног в правильных осях (Blender: Z вверх)
arm = [o for o in bpy.context.scene.objects if o.type=='ARMATURE'][0]
print("=== НОГИ ===")
for label, a, b in [
  ("L бедро->ступня","L_UpperLeg_jnt_066_102","L_Ankle_jnt_068_104"),
  ("R бедро->ступня","R_UpperLeg_jnt_072_111","R_Ankle_jnt_074_113"),
]:
    ba = arm.data.bones.get(a); bb = arm.data.bones.get(b)
    if ba and bb:
        d = (bb.head_local - ba.head_local).normalized()
        ang = math.degrees(math.atan2(math.hypot(d.x, d.y), -d.z))
        print(f"  {label}: {ang:.1f} deg from straight-down")
