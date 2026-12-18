import UnityPy, collections
p = r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env = UnityPy.load(p)
objs = list(env.objects)
for o in objs:
    if o.type.name.startswith("Unknown"):
        print("Unknown", o.type.name, o.assets_file.name, o.path_id, o.byte_size)
# MonoBehaviours
for o in objs:
    if o.type.name == "MonoBehaviour":
        try:
            d=o.read(check_read=False)
            print("MB", o.assets_file.name, o.path_id, [a for a in dir(d) if not a.startswith('_')][:60])
        except Exception as e: print("MB err", e)
