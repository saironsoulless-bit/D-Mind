p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("W_STALL = 0.0         # вес штрафа за топтание: vprog<0.1 после 2 c","W_STALL = 0.0         # вес штрафа за топтание: vprog<0.1 после 2 c\nHARD_PHASE = False    # жёсткая фаза (приказ 12 п.3): не тот контакт в фазе → terminate\nHARD_STATUE = False   # terminate если root_disp за 2 c < 0.3 м («статуя»)")
# hard phase: after phase computation add term flag
old="""        phase_corr = float(match)
        r_gait = (1.0 if single is not None else 0.0) if GAIT_MODE == 'single' else r_gait_sched"""
new="""        phase_corr = float(match)
        hard_phase_fail = bool(HARD_PHASE and not match)
        # «статуя»: если к 2 с root_disp < 0.3 м → terminate (структурно убивает стояние/дёрганье)
        statue_fail = bool(HARD_STATUE and self.steps == 60 and disp < 0.3)
        r_gait = (1.0 if single is not None else 0.0) if GAIT_MODE == 'single' else r_gait_sched"""
assert old in s; s=s.replace(old,new,1)
# disp must be defined before phase block: move disp computation earlier
old2="""        # === phase-based gait schedule (приказ 10): T=1 c, первая половина — опора L (R поднята), вторая — опора R ==="""
new2="""        _p0 = env.d.qpos[[0, 2]]
        disp_pre = float(np.linalg.norm(_p0 - self.pos0))
        # === phase-based gait schedule (приказ 10): T=1 c, первая половина — опора L (R поднята), вторая — опора R ==="""
assert old2 in s; s=s.replace(old2,new2,1)
s=s.replace("        statue_fail = bool(HARD_STATUE and self.steps == 60 and disp < 0.3)","        statue_fail = bool(HARD_STATUE and self.steps == 60 and disp_pre < 0.3)")
# add terminate
old3="""        term = (h < ET_H) or (tilt >= TILT_TERM)
        if TERM_MARGIN is not None and np.isfinite(cmargin) and cmargin < TERM_MARGIN:
            term = True"""
new3="""        term = (h < ET_H) or (tilt >= TILT_TERM) or hard_phase_fail or statue_fail
        if TERM_MARGIN is not None and np.isfinite(cmargin) and cmargin < TERM_MARGIN:
            term = True"""
assert old3 in s; s=s.replace(old3,new3,1)
# args
s=s.replace("    ap.add_argument('--w_stall', type=float, default=0.0)","    ap.add_argument('--w_stall', type=float, default=0.0)\n    ap.add_argument('--hard_phase', type=int, default=0)\n    ap.add_argument('--hard_statue', type=int, default=0)")
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE")
s=s.replace("    VEL_PROG = bool(args.vel_prog); W_PROG = args.w_prog; W_LOCK = args.w_lock; W_YAW_RATE = args.w_yaw_rate; W_STALL = args.w_stall","    VEL_PROG = bool(args.vel_prog); W_PROG = args.w_prog; W_LOCK = args.w_lock; W_YAW_RATE = args.w_yaw_rate; W_STALL = args.w_stall\n    HARD_PHASE = bool(args.hard_phase); HARD_STATUE = bool(args.hard_statue)")
# eval: add hard fail info? keep simple
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('hard_phase + hard_statue added')
