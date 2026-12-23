p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\reward_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace("SIGMA_POS = 0.10","SIGMA_POS = 0.15")
s=s.replace("sigma_pos = 0.10 м","sigma_pos = 0.15 м")
open(p,"w",encoding="utf-8").write(s); print("sigma_pos=0.15")
