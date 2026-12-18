import pygltflib, json, numpy as np
g = pygltflib.GLTF2().load(r"C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb")
print("nodes", len(g.nodes), "skins", len(g.skins), "anims", len(g.animations), "meshes", len(g.meshes), "scenes", len(g.scenes))
for s in g.skins:
    print("skin joints", len(s.joints), "skeleton", s.skeleton)
print("scene roots", g.scenes[g.scene or 0].nodes[:20])
# print first animation and node names
a=g.animations[0]
print("anim0", a.name, "channels", len(a.channels), "samplers", len(a.samplers))
from collections import Counter
print(Counter(c.target.path for c in a.channels))
print("sample node names:", [ (i, n.name) for i,n in enumerate(g.nodes) if n.name in ("Armature","Root_jnt_03_8","Hips","GLTF_created_0_rootJoint")][:10])
for i,n in enumerate(g.nodes[:12]):
    print(i, n.name, 'children', n.children[:10] if n.children else None, 'mesh', n.mesh, 'skin', n.skin)
