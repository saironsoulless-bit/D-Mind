p="export_player_data.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''def build_bones(skel, names):
    bones = {}
    pos = {}
    for n in names:
        if n not in skel:
            continue
        bones[n] = {"parent": skel[n].get("parent"), "rest": skel[n].get("worldPos")}
    return bones''',
'''def build_bones(skel, names):
    """Экспортирует parent + LOCAL смещение (в системе родителя), обрезая иерархию к Hips."""
    bones = {}
    for n in names:
        if n not in skel:
            continue
        bones[n] = {"parent": skel[n].get("parent"), "rest": skel[n].get("worldPos"),
                    "wq": skel[n].get("worldQuat")}
    out = {}
    hips_rest = np.array(bones["Hips"]["rest"], float)
    for n in names:
        if n not in bones:
            continue
        b = bones[n]; p = b["parent"]
        if n == "Hips":
            parent = None; local = [0.0, 0.0, 0.0]
        elif p not in bones or p == "Armature":
            parent = "Hips"; local = (np.array(b["rest"], float) - hips_rest).tolist()
        else:
            pq = qconj(np.array(bones[p].get("wq", [0, 0, 0, 1]), float))
            local = qrot(pq, np.array(b["rest"], float) - np.array(bones[p]["rest"], float)).tolist()
            parent = p
        out[n] = {"parent": parent, "local": [round(float(v), 6) for v in local]}
    return out''')
# добавить qconj/qrot используются выше — они уже есть в файле? qmul есть, qrot есть. добавить qconj
if "def qconj(" not in s:
    s=s.replace("def qmul(a, b):","def qconj(q):\n    return np.array([-q[0], -q[1], -q[2], q[3]])\n\n\ndef qmul(a, b):")
s=s.replace('    bones = build_bones(skel, names)','    bones = build_bones(skel, names)\n    print("bones exported:", len(bones), "Hips local", bones["Hips"]["local"])')
open(p,"w",encoding="utf-8").write(s); print("exporter fixed: parent+local")
