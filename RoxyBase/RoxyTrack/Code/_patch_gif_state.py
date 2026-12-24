p="gif_dual.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        ip = render(env, cam)
        ref_q = env.Q[t].copy()
        ir = render(env, cam, qpos=ref_q)
        # восстановить состояние policy (reference render менял d.qpos)
        env.mj.mj_forward(env.m, env.d)''',
'''        ip = render(env, cam)
        _save_qpos = env.d.qpos.copy(); _save_qvel = env.d.qvel.copy(); _save_time = float(env.d.time)
        ref_q = env.Q[t].copy()
        ir = render(env, cam, qpos=ref_q)
        # восстановить ПОЛНОЕ состояние policy
        env.d.qpos[:] = _save_qpos; env.d.qvel[:] = _save_qvel; env.d.time = _save_time
        env.mj.mj_forward(env.m, env.d)''')
open(p,"w",encoding="utf-8").write(s); print("state restore fixed")
