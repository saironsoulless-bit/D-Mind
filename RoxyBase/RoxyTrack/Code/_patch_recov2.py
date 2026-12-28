p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
# 1) push args
s=s.replace("    ap.add_argument('--w_rec', type=float, default=0.0)","    ap.add_argument('--w_rec', type=float, default=0.0)\n    ap.add_argument('--push_lo', type=float, default=5.0)\n    ap.add_argument('--push_hi', type=float, default=15.0)")
s=s.replace("    SOFT_TERM = bool(args.soft_term); PUSH_ON = bool(args.push); W_REC = args.w_rec","    SOFT_TERM = bool(args.soft_term); PUSH_ON = bool(args.push); W_REC = args.w_rec\n    globals()['PUSH_LO'] = args.push_lo; globals()['PUSH_HI'] = args.push_hi")
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH, SLIDE_TERM, SOFT_TERM, PUSH_ON, W_REC, TILT_PEN, TILT_PEN_W","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH, SLIDE_TERM, SOFT_TERM, PUSH_ON, W_REC, TILT_PEN, TILT_PEN_W, PUSH_LO, PUSH_HI, SOFT_TILT, SOFT_MARG")
# 2) r_recover only positive part (reward for decrease, no penalty for rise)
old="        r_recover = W_REC * (self.prev_tilt - float(tilt)) / 60.0 if W_REC != 0.0 else 0.0"
new="        r_recover = W_REC * max(0.0, self.prev_tilt - float(tilt)) / 60.0 if W_REC != 0.0 else 0.0"
assert old in s; s=s.replace(old,new,1)
# 3) args for soft tilt/margin
s=s.replace("    ap.add_argument('--push_lo', type=float, default=5.0)\n    ap.add_argument('--push_hi', type=float, default=15.0)","    ap.add_argument('--push_lo', type=float, default=5.0)\n    ap.add_argument('--push_hi', type=float, default=15.0)\n    ap.add_argument('--soft_tilt', type=float, default=35.0)\n    ap.add_argument('--soft_marg', type=float, default=-0.15)")
s=s.replace("    globals()['PUSH_LO'] = args.push_lo; globals()['PUSH_HI'] = args.push_hi","    globals()['PUSH_LO'] = args.push_lo; globals()['PUSH_HI'] = args.push_hi\n    globals()['SOFT_TILT'] = args.soft_tilt; globals()['SOFT_MARG'] = args.soft_marg")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('recovery v2 patch ok')
