import UnityPy, struct
p = r"C:\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data"
env = UnityPy.load(p)
for o in env.objects:
    if o.type.name=="MonoBehaviour" and o.assets_file.name=="level0":
        r=o.object_reader
        print("MB", o.path_id, "script", r.read_PPtr().as_dict() if hasattr(r,'read_PPtr') else '?', "size", o.byte_size)
        raw = o.get_raw_data()
        print(" len", len(raw), raw[:200])
        # print printable strings >=4
        import re
        ss=re.findall(rb'[\x20-\x7e]{4,}', raw)
        print(" strings", ss[:10])
