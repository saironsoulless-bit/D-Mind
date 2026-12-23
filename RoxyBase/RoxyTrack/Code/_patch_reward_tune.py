p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\reward_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace("W_TRACK = 0.65","W_TRACK = 0.55").replace("W_ALIVE = 0.02","W_ALIVE = 0.05").replace("SIGMA_POS = 0.15","SIGMA_POS = 0.20")
open(p,"w",encoding="utf-8").write(s); print("reward: w_track 0.55, w_alive 0.05, sigma_pos 0.20")
