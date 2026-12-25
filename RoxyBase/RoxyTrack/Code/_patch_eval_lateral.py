p='eval_ramp.py'; s=open(p,encoding='utf-8').read()
# import support_margins lazily inside loop (avoid import cycle at top? world_com imports numpy only, safe)
old='''        _lc, _rc = _foot_contacts(env)
        lonly += 1 if (_lc and not _rc) else 0
        ronly += 1 if (_rc and not _lc) else 0
        if float(env.d.qpos[1]) < ET_H or torso_up_y(quat) < ET_TILT or mp[-1] > 0.8:
            break'''
new='''        _lc, _rc = _foot_contacts(env)
        lonly += 1 if (_lc and not _rc) else 0
        ronly += 1 if (_rc and not _lc) else 0
        try:
            from world_com import support_margins
            _lm, _fm, _ = support_margins(env)
            if _lm is not None:
                latm.append(float(_lm))
        except Exception:
            pass
        if float(env.d.qpos[1]) < ET_H or torso_up_y(quat) < ET_TILT or mp[-1] > 0.8:
            break'''
assert old in s; s=s.replace(old,new,1)
old='''    mp = []; fl = []; ncp = []; ncr = []
    lonly = 0; ronly = 0
    k = 0'''
new='''    mp = []; fl = []; ncp = []; ncr = []
    lonly = 0; ronly = 0; latm = []
    k = 0'''
assert old in s; s=s.replace(old,new,1)
old='''            "gait_cycle": bool(lonly >= 2 and ronly >= 2),
            "frames_lonly": lonly, "frames_ronly": ronly}'''
new='''            "gait_cycle": bool(lonly >= 2 and ronly >= 2),
            "frames_lonly": lonly, "frames_ronly": ronly,
            "lat_margin_mean": (round(float(np.mean(latm)), 4) if latm else None),
            "lat_margin_min": (round(float(np.min(latm)), 4) if latm else None),
            "lat_frac_pos": (round(float(np.mean(np.array(latm) > 0.0)), 3) if latm else None)}'''
assert old in s; s=s.replace(old,new,1)
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('eval_ramp: lateral metrics added to run_episode')
