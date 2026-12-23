p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''            if hs[-1] < 0.30 or env.frame >= env.T - 1: break''',
'''            if hs[-1] < 0.60 or mp[-1] > 0.50 or env.frame >= env.T - 1: break''')
open(p,"w",encoding="utf-8").write(s); print("eval termination consistent")
