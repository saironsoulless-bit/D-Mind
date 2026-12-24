p="ik_gate_v3.py"
s=open(p,encoding="utf-8").read()
s=s.replace('wq = wq_raw[:, [3, 0, 1, 2]]   # npz world_quat = xyzw -> wxyz (MuJoCo xquat)','wq = wq_raw[:, :, [3, 0, 1, 2]]   # npz world_quat (T,21,4) = xyzw -> wxyz')
open(p,"w",encoding="utf-8").write(s); print("axis fixed")
