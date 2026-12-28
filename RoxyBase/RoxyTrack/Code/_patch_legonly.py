p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
s=s.replace("SOFT_TILT = 35.0\nSOFT_MARG = -0.15","SOFT_TILT = 35.0\nSOFT_MARG = -0.15\nLEG_ONLY = False   # Диагностика 1 (приказ 16): заморозить все актуаторы кроме hip/knee/ankle (14)")
s=s.replace("        self.cur_push = None; self.push_log = []","        self.cur_push = None; self.push_log = []\n        self.locked_ctrl = None")
# add method to compute lock + patch step input
old="""    def step(self, a):
        env = self.env
        if PUSH_ON"""
new="""    def _compute_lock(self):
        \"\"\"Значения ctrl для не-ножных актуаторов = поза стойки (из текущего qpos).\"\"\"
        m = self.env.m
        q = self.env.d.qpos
        c = np.zeros(m.nu, np.float64)
        for i in range(m.nu):
            j = int(m.actuator_trnid[i, 0])
            c[i] = q[m.jnt_qposadr[j]]
        return c

    def step(self, a):
        env = self.env
        if LEG_ONLY:
            if self.locked_ctrl is None:
                self.locked_ctrl = self._compute_lock()
            a = np.where(LEG_MASK, a, self.locked_ctrl)
        if PUSH_ON"""
assert old in s; s=s.replace(old,new,1)
# define LEG_MASK at module level after imports-ish: put near constants by computing from env-less: we need env to names. Use lazy function.
s=s.replace("DS_VTHRESH = 0.1\n","DS_VTHRESH = 0.1\nLEG_MASK = None  # заполняется в main (bootstrap) по именам актуаторов\n",1)
# args
s=s.replace("    ap.add_argument('--soft_marg', type=float, default=-0.15)","    ap.add_argument('--soft_marg', type=float, default=-0.15)\n    ap.add_argument('--leg_only', type=int, default=0)")
s=s.replace("    SOFT_TERM = bool(args.soft_term); PUSH_ON = bool(args.push); W_REC = args.w_rec","    SOFT_TERM = bool(args.soft_term); PUSH_ON = bool(args.push); W_REC = args.w_rec\n    globals()['LEG_ONLY'] = bool(args.leg_only)")
# bootstrap LEG_MASK after env creation
old2="""    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale"""
new2="""    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= args.reflex_scale; r.damper *= args.reflex_scale; r.vest_k *= args.reflex_scale
    if args.leg_only:
        names = [env.m.actuator(i).name for i in range(env.m.nu)]
        mask = np.array([('_leg_' in n or '_Knee_' in n or '_Foot_' in n) for n in names], dtype=bool)
        globals()['LEG_MASK'] = mask
        print('LEG-ONLY: %d/%d actuators active: %s' % (int(mask.sum()), len(names), [n for n, k in zip(names, mask) if k]), flush=True)"""
assert old2 in s; s=s.replace(old2,new2,1)
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('leg_only patch ok')
