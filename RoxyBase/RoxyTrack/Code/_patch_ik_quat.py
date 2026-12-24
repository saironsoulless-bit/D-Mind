p="ik_gate_v3.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''            wq = np.asarray(d["world_quat"], float)''','''            wq_raw = np.asarray(d["world_quat"], float)
            wq = wq_raw[:, [3, 0, 1, 2]]   # npz world_quat = xyzw -> wxyz (MuJoCo xquat)''')
open(p,"w",encoding="utf-8").write(s); print("quat convention fixed")
