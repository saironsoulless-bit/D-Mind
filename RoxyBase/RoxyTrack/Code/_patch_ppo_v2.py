p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track.py"
s=open(p,encoding="utf-8").read()
# velocity in reward: model root vel vs ref root vel (численно из Q_ref соседних кадров)
old='''        c = RT.components(pos, rpos, quat, rquat, tilt,
                          np.array([fy[0] - rfy[0], fy[1] - rfy[1]]), action, prev_a,
                          alive=float(env.d.qpos[1]) >= 0.30)'''
new='''        # скорости корня: модель vs эталон (эталон — конечная разность Q_ref по кадрам, 30 Гц)
        mv = np.concatenate([env.d.qvel[0:3], env.d.qvel[3:6]])
        t2 = min(max(t + 1, 0), env.T - 1); t1 = max(t - 1, 0)
        if t2 > t1:
            dq = env.Q[t2] - env.Q[t1]
            rv = np.concatenate([(dq[0:3]) * 15.0, np.zeros(3)])
            wq1 = env.Q[t1][3:7]; wq2 = env.Q[t2][3:7]
            if np.dot(wq1, wq2) < 0: wq2 = -wq2
            dq_q = min(1.0, float(np.dot(wq1, wq2)))
            ang = 2 * np.arccos(np.clip(dq_q, -1, 1)) * 15.0
            rv[3:6] = 0.0
        else:
            rv = np.zeros(6)
        c = RT.components(pos, rpos, quat, rquat, tilt,
                          np.array([fy[0] - rfy[0], fy[1] - rfy[1]]), action, prev_a,
                          root_vel=mv, ref_root_vel=rv, alive=float(env.d.qpos[1]) >= 0.30)'''
assert old in s; s=s.replace(old,new)
# rate limit on targets
s=s.replace('            a_np = np.clip(a.numpy()[0], env.lo, env.hi)','            a_raw = a.numpy()[0]\n            prev = getattr(roll, "prev_action", None)\n            if prev is None:\n                a_np = np.clip(a_raw, env.lo, env.hi)\n            else:\n                a_np = np.clip(np.clip(a_raw, prev - 0.25, prev + 0.25), env.lo, env.hi)')
open(p,"w",encoding="utf-8").write(s); print("ppo patches: velocity + rate limit")
