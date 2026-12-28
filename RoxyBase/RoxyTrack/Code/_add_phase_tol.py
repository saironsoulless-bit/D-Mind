p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("HARD_STATUE = False   # terminate если root_disp за 2 c < 0.3 м («статуя»)","HARD_STATUE = False   # terminate если root_disp за 2 c < 0.3 м («статуя»)\nPHASE_TOL = 0.0       # окно допуска у границы фазы (±доля фазы), где допустим both (переход опоры)")
old="        hard_phase_fail = bool(HARD_PHASE and not match and self.steps > 15)   # grace 0.5 c: старт со стойки"
new="""        _in_tol = (ph < PHASE_TOL) or (ph > 1.0 - PHASE_TOL) or (abs(ph - 0.5) < PHASE_TOL)
        hard_phase_fail = bool(HARD_PHASE and not match and self.steps > 15 and not _in_tol)   # grace 0.5 c: старт со стойки"""
assert old in s; s=s.replace(old,new,1)
s=s.replace("    ap.add_argument('--hard_statue', type=int, default=0)","    ap.add_argument('--hard_statue', type=int, default=0)\n    ap.add_argument('--phase_tol', type=float, default=0.0)")
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL")
s=s.replace("    HARD_PHASE = bool(args.hard_phase); HARD_STATUE = bool(args.hard_statue)","    HARD_PHASE = bool(args.hard_phase); HARD_STATUE = bool(args.hard_statue); PHASE_TOL = args.phase_tol")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('phase_tol added')
