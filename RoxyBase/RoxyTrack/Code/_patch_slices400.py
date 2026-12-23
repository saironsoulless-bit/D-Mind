p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace("    slices = [_base + 50000, _base + 100000, _base + 150000, _base + 200000, _base + 300000]","    slices = [_base + 50000, _base + 100000, _base + 200000, _base + 300000, _base + 400000]")
open(p,"w",encoding="utf-8").write(s); print("slices 50/100/200/300/400k")
