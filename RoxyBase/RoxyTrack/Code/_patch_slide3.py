p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("ALT_MIN_FRAMES = 5    # фильтр flicker: single-support сегмент короче — не считается сменой опоры","ALT_MIN_FRAMES = 5    # фильтр flicker: single-support сегмент короче — не считается сменой опоры\nSLIDE_TERM = None     # hard foot-lock: terminate если slide_v > SLIDE_TERM в контакте")
old="""        term = (h < ET_H) or (tilt >= TILT_TERM) or hard_phase_fail or statue_fail"""
new="""        term = (h < ET_H) or (tilt >= TILT_TERM) or hard_phase_fail or statue_fail
        if SLIDE_TERM is not None and slide_v > SLIDE_TERM:
            term = True"""
assert old in s; s=s.replace(old,new,1)
s=s.replace("    ap.add_argument('--slide_vth', type=float, default=0.2)","    ap.add_argument('--slide_vth', type=float, default=0.2)\n    ap.add_argument('--slide_term', type=float, default=-1.0)")
s=s.replace("    PHASE_TOL = args.phase_tol; W_SLIDE = args.w_slide; SLIDE_VTH = args.slide_vth","    PHASE_TOL = args.phase_tol; W_SLIDE = args.w_slide; SLIDE_VTH = args.slide_vth\n    SLIDE_TERM = None if args.slide_term < 0 else args.slide_term")
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH, SLIDE_TERM")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('slide_term ok')
