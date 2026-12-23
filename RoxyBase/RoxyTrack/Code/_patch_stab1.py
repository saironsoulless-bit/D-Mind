p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\make_position_actuators.py"
s=open(p,encoding="utf-8").read()
s=s.replace("WN = 200.0","WN = 100.0")
open(p,"w",encoding="utf-8").write(s)
q=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\track_env.py"
t=open(q,encoding="utf-8").read()
t=t.replace("        self.n_substeps = 8","        self.n_substeps = 16")
open(q,"w",encoding="utf-8").write(t)
print("wn=100, substeps=16 (dt=0.00208)")
