p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''            if prev is None: a_np = np.clip(a_raw, env.lo, env.hi)
            else: a_np = np.clip(np.clip(a_raw, prev - 0.25, prev + 0.25), env.lo, env.hi)''',
'''            a_np = np.clip(a_raw, env.lo, env.hi)   # только clamp в лимиты (rate-limit убран: он искажает IS-ratio)''')
open(p,"w",encoding="utf-8").write(s); print("rate limit removed from ppo_track2")
