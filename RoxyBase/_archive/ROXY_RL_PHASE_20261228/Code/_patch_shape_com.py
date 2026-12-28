p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
# imports
s=s.replace("from ppo_vel import foot_contacts, yaw_of, OBS_DIM  # noqa: E402","from ppo_vel import foot_contacts, yaw_of, OBS_DIM  # noqa: E402\nfrom world_com import support_margin  # noqa: E402")
# constants
s=s.replace("W_ALIVE, W_VEL, W_UP, W_GAIT, W_LIFT, W_DS = 0.5, 1.0, 0.6, 0.4, 0.6, 0.4","W_ALIVE, W_VEL, W_UP, W_GAIT, W_LIFT, W_DS = 0.5, 1.0, 0.6, 0.4, 0.6, 0.4\nW_COM = 0.0\nCOM_TARGET, COM_SIGMA = 0.02, 0.03\nEP_CAP = 150")
# reward
old="""        r_shuf = -(1.0 if (foot_h < SHUF_LIFT and vfwd > SHUF_V) else 0.0)
        tilt_pen = -2.0 * max(0.0, tilt - TILT_PEN)
        rew = (W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive
               + W_LIFT * r_lift * alive + W_DS * r_ds + W_SHUF * r_shuf + tilt_pen)
        term = (h < ET_H) or (tilt >= TILT_TERM)
        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= 150)"""
new="""        r_shuf = -(1.0 if (foot_h < SHUF_LIFT and vfwd > SHUF_V) else 0.0)
        tilt_pen = -2.0 * max(0.0, tilt - TILT_PEN)
        # мировой CoM margin (опорный полигон = концы подошвенных капсул в контакте): exp-таргет 0.02 σ 0.03
        cmargin = float(support_margin(env))
        r_com = float(np.exp(-((cmargin - COM_TARGET) / COM_SIGMA) ** 2)) if np.isfinite(cmargin) else 0.0
        rew = (W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive
               + W_LIFT * r_lift * alive + W_DS * r_ds + W_SHUF * r_shuf + tilt_pen + W_COM * r_com * alive)
        term = (h < ET_H) or (tilt >= TILT_TERM)
        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= EP_CAP)"""
assert old in s; s=s.replace(old,new,1)
s=s.replace("                         r_ds=r_ds, r_shuf=r_shuf, foot_h=foot_h, n_alt=self.n_alt, lonly=self.lonly, ronly=self.ronly, rew=rew,","                         r_ds=r_ds, r_shuf=r_shuf, r_com=r_com, cmargin=cmargin, foot_h=foot_h, n_alt=self.n_alt, lonly=self.lonly, ronly=self.ronly, rew=rew,")
# args
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP")
s=s.replace("    ap.add_argument('--lift_sigma', type=float, default=0.04)","    ap.add_argument('--lift_sigma', type=float, default=0.04)\n    ap.add_argument('--w_com', type=float, default=0.0)\n    ap.add_argument('--ep_cap', type=int, default=150)\n    ap.add_argument('--stand_clip', default='stand_work_clip.npz')")
s=s.replace("    W_SHUF = args.w_shuf; LIFT_TARGET = args.lift_target; LIFT_SIGMA = args.lift_sigma","    W_SHUF = args.w_shuf; LIFT_TARGET = args.lift_target; LIFT_SIGMA = args.lift_sigma\n    W_COM = args.w_com; EP_CAP = args.ep_cap")
# rows_stand uses stand_clip arg
s=s.replace("    rows_stand = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, 'stand_work_clip.npz'), 'dataset': 'SOMA'}]","    rows_stand = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, args.stand_clip), 'dataset': 'SOMA'}]")
# eval and logs
s=s.replace("            gc.append(bool(info['gait_cycle'])); nalt.append(info['n_alt']); lifts.append(float(np.max(lift)))","            gc.append(bool(info['gait_cycle'])); nalt.append(info['n_alt']); lifts.append(float(np.max(lift)))")
s=s.replace("                   r_ds=float(np.mean([x['r_ds'] for x in INF])), foot_h=float(np.mean([x['foot_h'] for x in INF])))","                   r_ds=float(np.mean([x['r_ds'] for x in INF])), foot_h=float(np.mean([x['foot_h'] for x in INF])),\n                   cmargin=float(np.mean([x.get('cmargin', 0.0) for x in INF])), r_com=float(np.mean([x.get('r_com', 0.0) for x in INF])))")
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('shaping patched: W_COM, EP_CAP, stand_clip arg')
