p='g1_ppo.py'; s=open(p,encoding='utf-8').read()
# reward weights via args: add args & use module-level override
s=s.replace("    ap.add_argument('--alpha', type=float, default=ALPHA)","    ap.add_argument('--alpha', type=float, default=ALPHA)\n    ap.add_argument('--w_alive', type=float, default=W_ALIVE)\n    ap.add_argument('--w_vel', type=float, default=W_VEL)\n    ap.add_argument('--w_up', type=float, default=W_UP)\n    ap.add_argument('--w_gait', type=float, default=W_GAIT)\n    ap.add_argument('--fall_pen', type=float, default=0.0)")
s=s.replace("    env = G1Env(alpha=args.alpha)\n    roll = G1Roll(env, rng); roll.reset()","    env = G1Env(alpha=args.alpha)\n    global W_ALIVE, W_VEL, W_UP, W_GAIT, FALL_PEN\n    W_ALIVE, W_VEL, W_UP, W_GAIT, FALL_PEN = args.w_alive, args.w_vel, args.w_up, args.w_gait, args.fall_pen\n    roll = G1Roll(env, rng); roll.reset()")
s=s.replace("        term = (h < ET_H) or (tilt >= ET_TILT)\n        trunc = (not term) and self.steps >= 150\n        self.obs = env.obs()","        term = (h < ET_H) or (tilt >= ET_TILT)\n        trunc = (not term) and self.steps >= 150\n        if term: rew -= FALL_PEN\n        self.obs = env.obs()")
s=s.replace("W_ALIVE, W_VEL, W_UP, W_GAIT = 0.5, 1.0, 0.3, 0.3","W_ALIVE, W_VEL, W_UP, W_GAIT = 0.5, 1.0, 0.3, 0.3\nFALL_PEN = 0.0")
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('patched reward args')
