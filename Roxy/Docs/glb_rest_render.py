"""
РЕНДЕР GLB БЕЗ АНИМАЦИИ — проверка, что rest-поза на GLB это T.
Импорт в Blender (не Unity) даёт точные node-трансформы из файла.
"""
import bpy
import math
from mathutils import Vector

GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"
OUT = r"C:\SAIRON\Roxy\Docs\screens\GLB_rest.png"


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=GLB)

    arms = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE']
    print(f"арматур: {len(arms)}")
    if not arms:
        return
    arm = arms[0]
    print(f"костей: {len(arm.data.bones)}")

    # снимаем анимацию — оставляем rest
    for o in bpy.context.scene.objects:
        if o.animation_data:
            o.animation_data_clear()

    # данные костей в rest
    def bone_dir(name, child_hint):
        b = arm.data.bones.get(name)
        if b is None:
            return None, f"нет кости {name}"
        ch = arm.data.bones.get(child_hint)
        if ch is None:
            return None, f"нет дочерней {child_hint}"
        d = (ch.head_local - b.head_local).normalized()
        return d, ""

    def horiz_deg(name, child):
        d, err = bone_dir(name, child)
        if d is None:
            print(f"  {err}")
            return None
        return math.degrees(math.atan2(d.y, math.hypot(d.x, d.z)))

    print("=== REST-ПОЗА GLB ===")
    for label, a, b in [
        ("плечо L -> локоть L", "L_Shoulder_jnt_035_54", "L_Elbow_jnt_036_55"),
        ("плечо R -> локоть R", "R_Shoulder_jnt_051_79", "R_Elbow_jnt_052_80"),
    ]:
        v = horiz_deg(a, b)
        if v is not None:
            print(f"  {label,-24} {v:7.1f}°  "
                  f"{'OK — горизонтально (T)' if abs(v) < 15 else 'НЕ горизонтально'}")

    # ноги: направление бедро -> ступня
    for label, a, b in [
        ("бедро L -> ступня L", "L_UpperLeg_jnt_066_102", "L_Ankle_jnt_068_104"),
        ("бедро R -> ступня R", "R_UpperLeg_jnt_072_111", "R_Ankle_jnt_074_113"),
    ]:
        ba = arm.data.bones.get(a); bb = arm.data.bones.get(b)
        if ba and bb:
            d = (bb.head_local - ba.head_local).normalized()
            ang = math.degrees(math.atan2(math.hypot(d.x, d.z), -d.y))
            print(f"  {label,-24} {ang:7.1f}° от вертикали(вниз)")

    # --- рендер ---
    bpy.context.scene.render.engine = 'BLENDER_EEVEE'
    bpy.context.scene.render.resolution_x = 1000
    bpy.context.scene.render.resolution_y = 1100
    bpy.context.scene.render.film_transparent = False

    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.10, 0.11, 0.14, 1)
    bpy.context.scene.world = world

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 50
    cam = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam)
    bpy.context.scene.camera = cam
    cam.location = (0, -3.6, 1.0)
    cam.rotation_euler = (math.radians(88), 0, 0)

    light_data = bpy.data.lights.new("Sun", type='SUN')
    light_data.energy = 3.0
    light = bpy.data.objects.new("Sun", light_data)
    bpy.context.collection.objects.link(light)
    light.rotation_euler = (math.radians(50), math.radians(20), math.radians(30))

    bpy.context.scene.render.filepath = OUT
    bpy.ops.render.render(write_still=True)
    print(f"рендер: {OUT}")


main()
