p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\mesh_inertia.py"
s=open(p,encoding="utf-8").read()
s=s.replace("    stride = ds // max(1, nv)\n    v = np.frombuffer(raw[:nv * stride], dtype=np.float32).reshape(nv, stride)[:, :3].astype(np.float64)",
"    nf = ds // 4 // max(1, nv)   # floats per vertex\n    v = np.frombuffer(raw[:nv * nf * 4], dtype=np.float32).reshape(nv, nf)[:, :3].astype(np.float64)")
open(p,"w",encoding="utf-8").write(s); print("stride fix")
