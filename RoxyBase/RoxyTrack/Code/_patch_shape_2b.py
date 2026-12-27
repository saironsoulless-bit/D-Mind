p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
# add shuffle penalty to roll reward
old="""        r_lift = float(np.exp(-((foot_h - LIFT_TARGET) / LIFT_SIGMA) ** 2))
        both = lc and rc
        r_ds = -(1.0 if (both and vfwd > DS_VTHRESH) else 0.0)
        tilt_pen = -2.0 * max(0.0, tilt - TILT_PEN)
        rew = (W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive
               + W_LIFT * r_lift * alive + W_DS * r_ds + tilt_pen)"""
new="""        r_lift = float(np.exp(-((foot_h - LIFT_TARGET) / LIFT_SIGMA) ** 2))
        both = lc and rc
        r_ds = -(1.0 if (both and vfwd > DS_VTHRESH) else 0.0)
        r_shuf = -(1.0 if (foot_h < SHUF_LIFT and vfwd > SHUF_V) else 0.0)
        tilt_pen = -2.0 * max(0.0, tilt - TILT_PEN)
        rew = (W_ALIVE * alive + W_VEL * r_vel * alive + W_UP * r_up * alive + W_GAIT * r_gait * alive
               + W_LIFT * r_lift * alive + W_DS * r_ds + W_SHUF * r_shuf + tilt_pen)"""
assert old in s; s=s.replace(old,new,1)
s=s.replace("LIFT_TARGET, LIFT_SIGMA = 0.07, 0.04","LIFT_TARGET, LIFT_SIGMA = 0.07, 0.04\nSHUF_LIFT, SHUF_V, W_SHUF = 0.015, 0.05, 0.0")
s=s.replace("        self.last = dict(h=h, tilt=tilt, vfwd=vfwd, alive=alive, r_vel=r_vel, r_up=r_up, r_gait=r_gait, r_lift=r_lift,\n                         r_ds=r_ds, foot_h=foot_h,","        self.last = dict(h=h, tilt=tilt, vfwd=vfwd, alive=alive, r_vel=r_vel, r_up=r_up, r_gait=r_gait, r_lift=r_lift,\n                         r_ds=r_ds, r_shuf=r_shuf, foot_h=foot_h,")
s=s.replace("    ap.add_argument('--w_vel', type=float, default=W_VEL)","    ap.add_argument('--w_vel', type=float, default=W_VEL)\n    ap.add_argument('--w_shuf', type=float, default=0.0)\n    ap.add_argument('--lift_target', type=float, default=0.07)\n    ap.add_argument('--lift_sigma', type=float, default=0.04)")
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL\n    ap = argparse.ArgumentParser()","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA\n    ap = argparse.ArgumentParser()")
s=s.replace("    W_UP, W_GAIT, W_LIFT, W_DS, W_VEL = args.w_up, args.w_gait, args.w_lift, args.w_ds, args.w_vel","    W_UP, W_GAIT, W_LIFT, W_DS, W_VEL = args.w_up, args.w_gait, args.w_lift, args.w_ds, args.w_vel\n    W_SHUF = args.w_shuf; LIFT_TARGET = args.lift_target; LIFT_SIGMA = args.lift_sigma")
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('patched shaping with shuffle penalty & lift target/sigma args')
