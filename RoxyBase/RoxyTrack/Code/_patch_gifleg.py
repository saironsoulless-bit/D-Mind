p='eval_long_gif.py'; s=open(p,encoding='utf-8').read()
old="""    pol, ck = load_pol(ckpt)
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)"""
new="""    pol, ck = load_pol(ckpt)
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)
    _mat = env.m
    _legmask = None
    if os.environ.get('LEG_ONLY', '0') == '1':
        _names = [_mat.actuator(i).name for i in range(_mat.nu)]
        _legmask = np.array([('_leg_' in n or '_Knee_' in n or '_Foot_' in n) for n in _names], dtype=bool)
        _locked = np.array([env.d.qpos[_mat.jnt_qposadr[int(_mat.actuator_trnid[i, 0])]] for i in range(_mat.nu)], dtype=np.float64)"""
assert old in s; s=s.replace(old,new,1)
old2="""        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))"""
new2="""        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        if _legmask is not None:
            a = np.where(_legmask, a, _locked)
        env.step(np.clip(a, env.lo, env.hi))"""
assert old2 in s; s=s.replace(old2,new2,1)
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('leg mask in gif eval ok')
