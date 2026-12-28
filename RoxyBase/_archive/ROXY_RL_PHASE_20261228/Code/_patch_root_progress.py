p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
# --- constants
s=s.replace("W_HEAD = 0.0          # вес удержания курса: 0.5*(1+cos(yaw−yaw0))","W_HEAD = 0.0          # вес удержания курса: 0.5*(1+cos(yaw−yaw0))\nVEL_PROG = False      # True: r_vel = clip(1−|vproj(yaw0)−target|/target) вместо vfwd (текущий yaw)\nW_PROG = 0.0          # вес r_root_progress (potential: прирост root_disp вдоль yaw0)\nW_LOCK = 0.0          # вес r_heading yaw-lock: exp(−(dyaw/0.3)²)\nW_YAW_RATE = 0.0      # вес штрафа yaw-rate (rad/s)\nW_STALL = 0.0         # вес штрафа за топтание: vprog<0.1 после 2 c")
# --- reset: stores yaw0 already; add pos prev
s=s.replace("        self.yaw0 = yaw_of(env.d.qpos[3:7])\n        return self.obs","        self.yaw0 = yaw_of(env.d.qpos[3:7])\n        self.prev_disp = 0.0\n        return self.obs")
# --- step: vproj, yaw rate, lock, progress
old="""        r_vel = float(np.clip(1.0 - abs(vfwd - V_TARGET) / V_TARGET, 0.0, 1.0))
        r_up = float(np.clip(1.0 - tilt / 60.0, 0.0, 1.0))
        dyaw = float(np.arctan2(np.sin(yaw - self.yaw0), np.cos(yaw - self.yaw0)))
        r_heading = 0.5 * (1.0 + float(np.cos(dyaw)))   # 1 при исходном курсе, 0 при развороте на 180°"""
new="""        vprog = vx * float(np.sin(self.yaw0)) + vz * float(np.cos(self.yaw0))   # проекция на НАЧАЛЬНЫЙ курс
        r_vel = float(np.clip(1.0 - abs((vprog if VEL_PROG else vfwd) - V_TARGET) / V_TARGET, 0.0, 1.0))
        r_up = float(np.clip(1.0 - tilt / 60.0, 0.0, 1.0))
        dyaw = float(np.arctan2(np.sin(yaw - self.yaw0), np.cos(yaw - self.yaw0)))
        r_heading = 0.5 * (1.0 + float(np.cos(dyaw)))   # 1 при исходном курсе, 0 при развороте на 180°
        # --- root progress вдоль начального курса + yaw-lock + yaw-rate + штраф за топтание (приказ 12)
        _p = env.d.qpos[[0, 2]]
        disp = float(np.linalg.norm(_p - self.pos0))
        r_root_prog = float(np.clip((disp - self.prev_disp) / (0.5 * env.dt_ctrl), -1.0, 1.0))   # potential: прирост disp
        self.prev_disp = disp
        r_lock = float(np.exp(-(dyaw / 0.3) ** 2))
        yaw_rate = float(env.d.qvel[4])            # угловая скорость вокруг up=y
        r_yaw_rate = -yaw_rate * yaw_rate
        r_stall = -(1.0 if (self.steps > 60 and vprog < 0.1) else 0.0)"""
assert old in s; s=s.replace(old,new,1)
# --- reward
old2="""               + W_LIFT * r_lift * alive + W_DS * r_ds + W_SHUF * r_shuf + tilt_pen + W_COM * r_com * alive
               + W_HEAD * r_heading * alive)"""
new2="""               + W_LIFT * r_lift * alive + W_DS * r_ds + W_SHUF * r_shuf + tilt_pen + W_COM * r_com * alive
               + W_HEAD * r_heading * alive + W_PROG * r_root_prog + W_LOCK * r_lock + W_YAW_RATE * r_yaw_rate
               + W_STALL * r_stall)"""
assert old2 in s; s=s.replace(old2,new2,1)
# --- last
s=s.replace("                         dyaw=dyaw, r_heading=r_heading)","                         dyaw=dyaw, r_heading=r_heading, vprog=vprog, disp=disp, r_root_prog=r_root_prog,\n                         r_lock=r_lock, r_yaw_rate=r_yaw_rate, r_stall=r_stall, yaw_rate=yaw_rate)")
# --- args
s=s.replace("    ap.add_argument('--w_head', type=float, default=0.0)","    ap.add_argument('--w_head', type=float, default=0.0)\n    ap.add_argument('--vel_prog', type=int, default=0)\n    ap.add_argument('--w_prog', type=float, default=0.0)\n    ap.add_argument('--w_lock', type=float, default=0.0)\n    ap.add_argument('--w_yaw_rate', type=float, default=0.0)\n    ap.add_argument('--w_stall', type=float, default=0.0)")
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL")
s=s.replace("    W_HEAD = args.w_head","    W_HEAD = args.w_head\n    VEL_PROG = bool(args.vel_prog); W_PROG = args.w_prog; W_LOCK = args.w_lock; W_YAW_RATE = args.w_yaw_rate; W_STALL = args.w_stall")
# --- eval: add disp + vprog (heading-proj) etc
s=s.replace("                    cmargin_mean=round(float(np.mean(cms)) if cms else 0.0, 4), phase_corr=round(float(np.mean(pcs)) if pcs else 0.0, 3),","                    cmargin_mean=round(float(np.mean(cms)) if cms else 0.0, 4), phase_corr=round(float(np.mean(pcs)) if pcs else 0.0, 3),\n                    root_disp=round(float(np.linalg.norm(env.d.qpos[[0, 2]] - roll.pos0)), 3),\n                    vprog_mean=round(float(np.mean(vps)) if vps else 0.0, 3), lock_mean=round(float(np.mean(lks)) if lks else 0.0, 3),")
s=s.replace("        sv = []; vf = []; tl = []; gc = []; al = []; dist = []; lifts = []; fr = []; nalt = []; cms = []; pcs = []","        sv = []; vf = []; tl = []; gc = []; al = []; dist = []; lifts = []; fr = []; nalt = []; cms = []; pcs = []; vps = []; lks = []")
s=s.replace("                pcs.append(info.get('phase_corr', 0.0))","                pcs.append(info.get('phase_corr', 0.0)); vps.append(info.get('vprog', 0.0)); lks.append(info.get('r_lock', 0.0))")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('patched: vprog, r_root_prog, yaw-lock, yaw-rate, stall')
