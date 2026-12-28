p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
i=s.find('    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH, SLIDE_TERM')
print('global includes SLIDE_TERM:', i>=0)
# check assignment
print('assignment present:', 'SLIDE_TERM = None if args.slide_term' in s)
if i<0:
    s=s.replace('    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH','    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH, SLIDE_TERM')
if 'SLIDE_TERM = None if args.slide_term' not in s:
    s=s.replace('    PHASE_TOL = args.phase_tol; W_SLIDE = args.w_slide; SLIDE_VTH = args.slide_vth','    PHASE_TOL = args.phase_tol; W_SLIDE = args.w_slide; SLIDE_VTH = args.slide_vth\n    SLIDE_TERM = None if args.slide_term < 0 else args.slide_term')
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('fixed')
