p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("W_COM = 0.0\nCOM_TARGET, COM_SIGMA = 0.02, 0.03","W_COM = 0.0\nCOM_TARGET, COM_SIGMA = 0.02, 0.03\nCOM_MODE = 'exp'   # 'exp' | 'linear' (linear: clip(margin/COM_SCALE,0,1) — ненулевой градиент при margin<0)\nCOM_SCALE = 0.0925")
old="""        r_com = float(np.exp(-((cmargin - COM_TARGET) / COM_SIGMA) ** 2)) if np.isfinite(cmargin) else 0.0"""
new="""        if not np.isfinite(cmargin):
            r_com = 0.0
        elif COM_MODE == 'linear':
            r_com = float(np.clip(cmargin / COM_SCALE, 0.0, 1.0))
        else:
            r_com = float(np.exp(-((cmargin - COM_TARGET) / COM_SIGMA) ** 2))"""
assert old in s; s=s.replace(old,new,1)
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE")
s=s.replace("    ap.add_argument('--w_com', type=float, default=0.0)","    ap.add_argument('--w_com', type=float, default=0.0)\n    ap.add_argument('--com_mode', default='exp')")
s=s.replace("    W_COM = args.w_com; EP_CAP = args.ep_cap","    W_COM = args.w_com; EP_CAP = args.ep_cap; COM_MODE = args.com_mode")
# add cmargin to eval summary
s=s.replace("        return dict(surv_mean=round(float(np.mean(sv)), 2), vfwd_mean=round(float(np.mean(vf)), 3),\n                    tilt_mean=round(float(np.mean(tl)), 1), gait_cycle_frac=round(float(np.mean(gc)), 2),","        return dict(surv_mean=round(float(np.mean(sv)), 2), vfwd_mean=round(float(np.mean(vf)), 3),\n                    cmargin_mean=round(float(np.mean([x.get('cmargin', 0.0) for x in roll.last.get('_all', [])] or [0.0])), 4) if False else None,\n                    tilt_mean=round(float(np.mean(tl)), 1), gait_cycle_frac=round(float(np.mean(gc)), 2),")
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('linear com mode patched')
