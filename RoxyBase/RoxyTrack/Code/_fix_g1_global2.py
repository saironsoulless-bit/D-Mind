p='g1_ppo.py'; s=open(p,encoding='utf-8').read()
s=s.replace("    global W_ALIVE, W_VEL, W_UP, W_GAIT, FALL_PEN\n    W_ALIVE, W_VEL, W_UP, W_GAIT, FALL_PEN = args.w_alive, args.w_vel, args.w_up, args.w_gait, args.fall_pen\n","    W_ALIVE, W_VEL, W_UP, W_GAIT, FALL_PEN = args.w_alive, args.w_vel, args.w_up, args.w_gait, args.fall_pen\n")
s=s.replace("def main():\n    ap = argparse.ArgumentParser()","def main():\n    global W_ALIVE, W_VEL, W_UP, W_GAIT, FALL_PEN\n    ap = argparse.ArgumentParser()")
open(p,'w',encoding='utf-8').write(s); print('global at top')
