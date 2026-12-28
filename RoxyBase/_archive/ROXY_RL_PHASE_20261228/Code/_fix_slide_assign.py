p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
old="    HARD_PHASE = bool(args.hard_phase); HARD_STATUE = bool(args.hard_statue); PHASE_TOL = args.phase_tol\n"
new="    HARD_PHASE = bool(args.hard_phase); HARD_STATUE = bool(args.hard_statue); PHASE_TOL = args.phase_tol\n    W_SLIDE = args.w_slide; SLIDE_VTH = args.slide_vth; SLIDE_TERM = None if args.slide_term < 0 else args.slide_term\n"
assert old in s; s=s.replace(old,new,1)
# header print include w_slide
old2="gait_mode %s T %.2f w_com %.2f com_mode %s' % (\n        OBS_DIM, W_VEL, W_UP, W_ALIVE, W_GAIT, W_LIFT, W_DS, TILT_TERM, args.clip_mode, GAIT_MODE, PHASE_T, W_COM, COM_MODE), flush=True)"
new2="gait_mode %s T %.2f w_com %.2f com_mode %s | w_slide %.2f slide_term %s w_prog %.2f w_lock %.2f' % (\n        OBS_DIM, W_VEL, W_UP, W_ALIVE, W_GAIT, W_LIFT, W_DS, TILT_TERM, args.clip_mode, GAIT_MODE, PHASE_T, W_COM, COM_MODE, W_SLIDE, SLIDE_TERM, W_PROG, W_LOCK), flush=True)"
assert old2 in s; s=s.replace(old2,new2,1)
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('assignments added')
