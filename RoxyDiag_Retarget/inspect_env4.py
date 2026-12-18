import UnityPy, json
p = r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env = UnityPy.load(p)
objs = {}
for o in env.objects:
    objs[(o.assets_file.name, o.path_id)] = o
print("files", sorted(set(k[0] for k in objs))[:10])
for o in env.objects:
    if o.type.name == "Animator":
        print("Animator in", o.assets_file.name, "path_id", o.path_id)
        d = o.read()
        print("ptr", d.m_GameObject, d.m_GameObject.file_id if hasattr(d.m_GameObject,'file_id') else None)
        try:
            g = d.m_GameObject.read()
            print("GO name", g.m_Name)
        except Exception as e: print("GO err", e)
# list GameObject names first 25
gos = [o.read().m_Name for o in env.objects if o.type.name=="GameObject"]
print("GO names", gos[:30], "... total", len(gos))
# transform sample
tobjs=[o for o in env.objects if o.type.name=="Transform"]
d=tobjs[0].read()
print("T attrs", [a for a in dir(d) if not a.startswith('_')][:80])
print("T", d.m_GameObject, d.m_Father, d.m_Children[:3] if d.m_Children else None)
