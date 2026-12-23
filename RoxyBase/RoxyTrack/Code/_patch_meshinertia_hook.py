p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\build_roxy_mjcf.py"
s=open(p,encoding="utf-8").read()
old="    def inertia(n):\n        m = float(rows[n][\"mass\"])"
new="""    _mi = {}
    try:
        _mi = json.load(open(os.path.join(HERE, "mesh_inertia_21.json"), encoding="utf-8"))["bones"]
    except Exception:
        _mi = {}

    def inertia(n):
        if n in _mi:
            mm = _mi[n]; I = np.array(mm["inertia"], float); c = np.array(mm["com"], float)
            return float(mm["mass"]), I, c
        m = float(rows[n]["mass"])"""
assert old in s; s=s.replace(old,new)
open(p,"w",encoding="utf-8").write(s); print("mesh inertia hooked")
