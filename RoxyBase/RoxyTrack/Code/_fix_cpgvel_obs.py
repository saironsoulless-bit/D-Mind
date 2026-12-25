p='ppo_cpg_vel.py'; s=open(p,encoding='utf-8').read()
s=s.replace('OBS_DIM = 110\nFIRST107 = 107','OBS_DIM = 222      # env.obs() 219 (контракт gate_policy сохранён) + tilt_rad + sin/cos фазы CPG\nFIRST107 = 219')
old="""def obs_vel(env, cpg):
    q = env.d.qpos[env.qadr]; qd = env.d.qvel[env.dadr]
    h = float(env.d.qpos[1]); quat = env.d.qpos[3:7]; lv = env.d.qvel[0:3]; av = env.d.qvel[3:6]
    _, _, tilt, _ = env.model_state()
    s, c = cpg.c.phase_sin_cos
    return np.concatenate([q, qd, [h], quat, lv, av, [np.radians(tilt)], [s], [c]]).astype(np.float32)"""
new="""def obs_vel(env, cpg):
    \"\"\"obs = env.obs() (219, тот же контракт, что gate_policy) + tilt_rad + sin/cos фазы CPG.\"\"\"
    base = env.obs().astype(np.float32)
    _, _, tilt, _ = env.model_state()
    s, c = cpg.c.phase_sin_cos
    return np.concatenate([base, [np.radians(tilt), s, c]]).astype(np.float32)"""
assert old in s; s=s.replace(old,new,1)
# init: copy all FIRST107 (=219) dims now; net[0].weight cols beyond 219 zero
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('obs contract -> 222 (219 + tilt + sin/cos)')
