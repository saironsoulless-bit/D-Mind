p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
# constant
s=s.replace("W_COM = 0.0\nCOM_TARGET, COM_SIGMA = 0.02, 0.03","W_COM = 0.0\nW_HEAD = 0.0          # вес удержания курса: 0.5*(1+cos(yaw−yaw0))\nCOM_TARGET, COM_SIGMA = 0.02, 0.03")
# reset: store yaw0
s=s.replace("        self.steps = 0; self.last_single = None; self.n_alt = 0; self.lonly = 0; self.ronly = 0\n        self.obs = env.obs().astype(np.float32)\n        self.pos0 = env.d.qpos[[0, 2]].copy()\n        return self.obs","        self.steps = 0; self.last_single = None; self.n_alt = 0; self.lonly = 0; self.ronly = 0\n        self.obs = env.obs().astype(np.float32)\n        self.pos0 = env.d.qpos[[0, 2]].copy()\n        self.yaw0 = yaw_of(env.d.qpos[3:7])\n        return self.obs")
# step: compute heading reward after yaw
old="""        r_vel = float(np.clip(1.0 - abs(vfwd - V_TARGET) / V_TARGET, 0.0, 1.0))
        r_up = float(np.clip(1.0 - tilt / 60.0, 0.0, 1.0))"""
new="""        r_vel = float(np.clip(1.0 - abs(vfwd - V_TARGET) / V_TARGET, 0.0, 1.0))
        r_up = float(np.clip(1.0 - tilt / 60.0, 0.0, 1.0))
        dyaw = float(np.arctan2(np.sin(yaw - self.yaw0), np.cos(yaw - self.yaw0)))
        r_heading = 0.5 * (1.0 + float(np.cos(dyaw)))   # 1 при исходном курсе, 0 при развороте на 180°"""
assert old in s; s=s.replace(old,new,1)
# reward add
old2="""        rew = (W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive
               + W_LIFT * r_lift * alive + W_DS * r_ds + W_SHUF * r_shuf + tilt_pen + W_COM * r_com * alive)"""
new2="""        rew = (W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive
               + W_LIFT * r_lift * alive + W_DS * r_ds + W_SHUF * r_shuf + tilt_pen + W_COM * r_com * alive
               + W_HEAD * r_heading * alive)"""
assert old2 in s; s=s.replace(old2,new2,1)
# last dict
s=s.replace("                         phase=ph, phase_L=phase_L, r_gait_sched=r_gait_sched, phase_corr=phase_corr)","                         phase=ph, phase_L=phase_L, r_gait_sched=r_gait_sched, phase_corr=phase_corr,\n                         dyaw=dyaw, r_heading=r_heading)")
# args
s=s.replace("    ap.add_argument('--term_margin', type=float, default=1.0)","    ap.add_argument('--term_margin', type=float, default=1.0)\n    ap.add_argument('--w_head', type=float, default=0.0)")
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD")
s=s.replace("    TERM_MARGIN = None if args.term_margin > 0.5 else args.term_margin","    TERM_MARGIN = None if args.term_margin > 0.5 else args.term_margin\n    W_HEAD = args.w_head")
# log/eval: add r_heading
s=s.replace("                   phase_corr=float(np.mean([x.get('phase_corr', 0.0) for x in INF])))","                   phase_corr=float(np.mean([x.get('phase_corr', 0.0) for x in INF])), r_heading=float(np.mean([x.get('r_heading', 0.0) for x in INF])))")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('heading term added')
