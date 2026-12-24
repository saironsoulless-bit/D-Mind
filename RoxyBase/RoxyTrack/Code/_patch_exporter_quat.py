p="export_player_data.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        bones[n] = {"parent": skel[n].get("parent"), "rest": skel[n].get("worldPos"),
                    "wq": skel[n].get("worldQuat")}''',
'''        _q = skel[n].get("worldQuat")
        if _q is not None:
            _q = [float(_q[3]), float(_q[0]), float(_q[1]), float(_q[2])]   # xyzw (Unity) -> wxyz
        bones[n] = {"parent": skel[n].get("parent"), "rest": skel[n].get("worldPos"), "wq": _q}''')
open(p,"w",encoding="utf-8").write(s); print("skel quat xyzw->wxyz")
