p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bc_gate.py"
s=open(p,encoding="utf-8").read()
s=s.replace("    env.set_clip(npz)\n    env.reset(frame=frame0)","    env.set_clip(npz)\n    frame0 = min(frame0, max(0, env.T - 2))\n    env.reset(frame=frame0)")
open(p,"w",encoding="utf-8").write(s); print("clamp frame0")
