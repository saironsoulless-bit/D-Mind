import UnityPy, json, sys
p = r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env = UnityPy.load(p)
objs = list(env.objects)
def pt(o):
    try:
        return o.read()
    except Exception as e:
        return "ERR: %s" % e
for o in objs:
    if o.type.name in ("Animator", "SkinnedMeshRenderer", "AnimatorController"):
        print("==", o.type.name, o.path_id)
        d = pt(o)
        if isinstance(d, str): print(d); continue
        if o.type.name == "Animator":
            for a in ("m_Avatar","m_Controller","m_ApplyRootMotion","m_CullingMode","m_Enabled","m_UpdateMode"):
                print(a, getattr(d, a, None))
            print("go", d.m_GameObject.path_id if d.m_GameObject else None)
        elif o.type.name == "SkinnedMeshRenderer":
            for a in ("m_Mesh","m_Bones","m_Materials","m_Enabled"):
                v = getattr(d,a,None)
                if a=="m_Bones": print(a, len(v), [b.path_id for b in v][:10])
                else: print(a, v)
        elif o.type.name == "AnimatorController":
            c = d
            print("name", c.m_Name)
            print("dir", dir(c))
