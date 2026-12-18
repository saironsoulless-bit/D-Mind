import UnityPy, json, struct
p = r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env = UnityPy.load(p)
objs = list(env.objects)
ac = [o for o in objs if o.type.name == "AnimatorController"][0].read()
print("m_AnimationClips", len(ac.m_AnimationClips))
print([x.path_id for x in ac.m_AnimationClips][:10])
# animation clips list
clip_objs = [o for o in objs if o.type.name == "AnimationClip"]
print("clip objects", len(clip_objs))
names = []
for o in clip_objs:
    d = o.read()
    names.append((d.m_Name, o.path_id))
print("first clips", names[:10])
print("names sample", [n for n,_ in names if n.startswith('R_')])
# try raw dump of first clip
o = clip_objs[0]
print("clip path", o.path_id)
d = o.read()
print("attrs", [a for a in dir(d) if not a.startswith('_')][:120])
