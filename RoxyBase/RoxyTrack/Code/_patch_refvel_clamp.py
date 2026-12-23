p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\track_env.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''            vel[0:3] = (Q[t2][0:3] - Q[t1][0:3]) / dt''','''            vel[0:3] = np.clip((Q[t2][0:3] - Q[t1][0:3]) / dt, -10.0, 10.0)''')
s=s.replace('''                vel[3:6] = np.array([qx, qy, qz]) / vn * (ang / dt)''','''                vel[3:6] = np.clip(np.array([qx, qy, qz]) / vn * (ang / dt), -20.0, 20.0)''')
open(p,"w",encoding="utf-8").write(s); print("ref root vel clamped")
