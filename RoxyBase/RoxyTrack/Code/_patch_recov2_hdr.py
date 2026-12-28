p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("soft_term %s push %s w_rec %.2f tilt_pen %.0f' % (","soft_term %s push %s w_rec %.2f tilt_pen %.0f | soft_tilt %.0f soft_marg %.2f push %.0f-%.0f' % (")
s=s.replace("OBS_DIM, W_VEL, W_UP, W_ALIVE, W_GAIT, W_LIFT, W_DS, TILT_TERM, args.clip_mode, GAIT_MODE, PHASE_T, W_COM, COM_MODE, W_SLIDE, SLIDE_TERM, W_PROG, W_LOCK, SOFT_TERM, PUSH_ON, W_REC, TILT_PEN), flush=True)","OBS_DIM, W_VEL, W_UP, W_ALIVE, W_GAIT, W_LIFT, W_DS, TILT_TERM, args.clip_mode, GAIT_MODE, PHASE_T, W_COM, COM_MODE, W_SLIDE, SLIDE_TERM, W_PROG, W_LOCK, SOFT_TERM, PUSH_ON, W_REC, TILT_PEN, SOFT_TILT, SOFT_MARG, PUSH_LO, PUSH_HI), flush=True)")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('hdr ok')
