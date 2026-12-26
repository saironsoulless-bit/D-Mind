p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL\n    W_UP, W_GAIT, W_LIFT, W_DS, W_VEL = args.w_up, args.w_gait, args.w_lift, args.w_ds, args.w_vel\n","    W_UP, W_GAIT, W_LIFT, W_DS, W_VEL = args.w_up, args.w_gait, args.w_lift, args.w_ds, args.w_vel\n")
s=s.replace("def main():\n    ap = argparse.ArgumentParser()","def main():\n    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL\n    ap = argparse.ArgumentParser()")
open(p,'w',encoding='utf-8').write(s); print('global fixed')
