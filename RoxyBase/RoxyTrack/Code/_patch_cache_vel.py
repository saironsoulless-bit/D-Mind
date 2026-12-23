p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bc_cache.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''            env.d.qpos[:] = env.Q[int(f)]
            env.d.qvel[:] = 0.0''','''            env.d.qpos[:] = env.Q[int(f)]
            env.d.qvel[:] = 0.0
            # референсные скорости: root из _ref_root, суставы — конечная разность A
            _rp0, _rv0, _rq0 = env._ref_root(int(f))
            env.d.qvel[0:6] = _rv0
            f2 = min(int(f) + 1, T - 1); f1 = max(int(f) - 1, 0)
            if f2 > f1:
                env.d.qvel[env.dadr] = (env.A[f2] - env.A[f1]) / ((f2 - f1) / 30.0)''')
open(p,"w",encoding="utf-8").write(s); print("cache: ref velocities")
