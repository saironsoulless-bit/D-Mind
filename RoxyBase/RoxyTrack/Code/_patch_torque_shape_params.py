p='ppo_torque_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("    args = ap.parse_args()\n    torch.manual_seed(args.seed); np.random.seed(args.seed)","""    args = ap.parse_args()
    global W_LIFT, LIFT_TARGET, LIFT_SIGMA, W_SHUF, W_UP, W_GAIT, W_DS, W_VEL, W_ALIVE
    W_LIFT = 1.5; LIFT_TARGET = 0.05; LIFT_SIGMA = 0.025; W_SHUF = 0.25
    W_UP = 0.6; W_GAIT = 0.4; W_DS = 0.4; W_VEL = 1.0; W_ALIVE = 0.5
    torch.manual_seed(args.seed); np.random.seed(args.seed)""")
s=s.replace("    print('TORQUE-SHAPE: XML %s, substeps %d, max_tau hip %.0f' % (torque_env.TORQUE_XML, args.substeps, env.max_tau[32]), flush=True)","    print('TORQUE-SHAPE: XML %s, gains %s, substeps %d, max_tau hip %.0f' % (env.torque_xml, env.gains_xml, args.substeps, env.max_tau[32]), flush=True)\n    print('   kp hip %.0f (порог 5°)' % env.kp_pd[32], flush=True)")
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('params patched')
