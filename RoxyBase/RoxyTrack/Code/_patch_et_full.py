p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()

# ET thresholds as attributes
s=s.replace('''        self.link_thr = 0.5
        self.ep_lens = []''','''        self.link_thr = 0.5
        self.h_thr = 0.60
        self.tilt_thr = 0.80
        self.ep_lens = []''')
s=s.replace('''        et = (d > _link_thr) or (torso_up_y(quat) < 0.8) or (float(env.d.qpos[1]) < 0.6) or (c["e_pos"] > 0.8)''',
'''        et = ((d > _link_thr) or (torso_up_y(quat) < self.tilt_thr)
              or (float(env.d.qpos[1]) < self.h_thr) or (c["e_pos"] > 0.8))''')

# RSI: предпочитать стабильные кадры (малая скорость корня эталона)
s=s.replace('''        f0 = int(self.rng.integers(0, max(1, env.T - 2)))   # RSI: случайный старт''',
'''        # RSI: 70% стартов — из «стабильных» кадров (малая скорость корня эталона), 30% — любые
        if self.stable_frames is None:
            env_local = env
            speeds = []
            for fr in range(0, max(2, env_local.T - 1), 3):
                p1, v1, q1 = env_local._ref_root(fr)
                speeds.append((float(np.linalg.norm(v1[0:3])), fr))
            speeds.sort()
            self.stable_frames = [fr for _, fr in speeds[:max(20, len(speeds) // 3)]]
        if self.rng.random() < 0.7 and self.stable_frames:
            f0 = int(self.stable_frames[int(self.rng.integers(0, len(self.stable_frames)))])
        else:
            f0 = int(self.rng.integers(0, max(1, env.T - 2)))''')
s=s.replace('''        self.max_steps = max_steps; self.lam_reg = lam_reg''','''        self.max_steps = max_steps; self.lam_reg = lam_reg
        self.stable_frames = None''')
s=s.replace('''        env._cache.clear(); env.set_clip(r["npz"])''','''        env._cache.clear(); env.set_clip(r["npz"]); self.stable_frames = None''')

# curriculum schedule for h/tilt: мягкие пороги 200k..600k
s=s.replace('''        if args.et_curriculum:
            roll.link_thr = args.et_link_hi if (200000 <= gstep < 400000) else args.et_link_lo
        else:
            roll.link_thr = args.et_link''',
'''        if args.et_curriculum:
            _soft = 200000 <= gstep < 600000
            roll.link_thr = args.et_link_hi if _soft else args.et_link_lo
            roll.h_thr = 0.45 if _soft else 0.60
            roll.tilt_thr = 0.60 if _soft else 0.80
        else:
            roll.link_thr = args.et_link''')
open(p,"w",encoding="utf-8").write(s); print("ET curriculum (h/tilt/link) + stable-frame RSI")
