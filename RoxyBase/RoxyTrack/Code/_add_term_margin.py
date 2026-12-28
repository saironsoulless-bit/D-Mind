p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("W_COM = 0.0\nCOM_TARGET, COM_SIGMA = 0.02, 0.03","W_COM = 0.0\nCOM_TARGET, COM_SIGMA = 0.02, 0.03\nTERM_MARGIN = None   # hard terminate если cmargin < TERM_MARGIN (напр. -0.1)")
old="""        term = (h < ET_H) or (tilt >= TILT_TERM)
        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= EP_CAP)"""
new="""        term = (h < ET_H) or (tilt >= TILT_TERM)
        if TERM_MARGIN is not None and np.isfinite(cmargin) and cmargin < TERM_MARGIN:
            term = True
        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= EP_CAP)"""
assert old in s; s=s.replace(old,new,1)
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN")
s=s.replace("    ap.add_argument('--v_target', type=float, default=0.5)","    ap.add_argument('--v_target', type=float, default=0.5)\n    ap.add_argument('--term_margin', type=float, default=1.0)")
s=s.replace("    W_COM = args.w_com; EP_CAP = args.ep_cap; COM_MODE = args.com_mode; GAIT_MODE = args.gait_mode; PHASE_T = args.phase_T; V_TARGET = args.v_target","    W_COM = args.w_com; EP_CAP = args.ep_cap; COM_MODE = args.com_mode; GAIT_MODE = args.gait_mode; PHASE_T = args.phase_T; V_TARGET = args.v_target\n    TERM_MARGIN = None if args.term_margin > 0.5 else args.term_margin")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('term_margin arg added')
