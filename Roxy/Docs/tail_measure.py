"""
ЗАМЕР ХВОСТА В BLENDER: длина геометрии против длины костей.
Нужно понять, что короче — меш или скелет.
"""
import bpy
import mathutils

FBX = r"C:\SAIRON\Roxy\Model\T-Pose.fbx"
GLB = r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb"


def report(label, arm, meshes):
    print(f"\n=== {label} ===")
    tail_bones = [b for b in arm.data.bones if "tail" in b.name.lower()]
    print(f"костей хвоста: {len(tail_bones)}")
    for b in sorted(tail_bones, key=lambda x: x.name):
        h = arm.matrix_world @ b.head_local
        t = arm.matrix_world @ b.tail_local
        print(f"  {b.name,-30} head=({h.x:.3f},{h.y:.3f},{h.z:.3f}) "
              f"tail=({t.x:.3f},{t.y:.3f},{t.z:.3f}) len={b.length:.3f}")

    # вершины, привязанные к хвосту
    tail_group_ids = set()
    for vg in meshes[0].vertex_groups if meshes else []:
        if "tail" in vg.name.lower():
            tail_group_ids.add(vg.index)
    print(f"групп вершин хвоста: {len(tail_group_ids)}")

    pts = []
    for m in meshes:
        for v in m.data.vertices:
            for g in v.groups:
                if g.group in tail_group_ids and g.weight > 0.1:
                    pts.append(m.matrix_world @ v.co)
                    break
    if pts:
        xs = [p.x for p in pts]; ys = [p.y for p in pts]; zs = [p.z for p in pts]
        print(f"вершин хвоста: {len(pts)}")
        print(f"  X: {min(xs):.3f} .. {max(xs):.3f}  ({max(xs)-min(xs):.3f})")
        print(f"  Y: {min(ys):.3f} .. {max(ys):.3f}  ({max(ys)-min(ys):.3f})")
        print(f"  Z: {min(zs):.3f} .. {max(zs):.3f}  ({max(zs)-min(zs):.3f})")
    else:
        print("вершин хвоста не найдено по весам")


def load(path, fbx=True):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if fbx:
        bpy.ops.import_scene.fbx(filepath=path)
    else:
        bpy.ops.import_scene.gltf(filepath=path)
    arms = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    return (arms[0] if arms else None), meshes


print("=" * 70)
print("ЗАМЕР ХВОСТА")
print("=" * 70)

a1, m1 = load(FBX, True)
if a1:
    report("T-Pose.fbx", a1, m1)

a2, m2 = load(GLB, False)
if a2:
    report("GLB (оригинал)", a2, m2)
