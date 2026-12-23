p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()

# --- Roll.step: различать terminated (ET) и truncated (таймаут/конец клипа)
s=s.replace('''        et = ((d > _link_thr) or (torso_up_y(quat) < self.tilt_thr)
              or (float(env.d.qpos[1]) < self.h_thr) or (c["e_pos"] > 0.8))
        done = et or env.frame >= env.T - 1 or self.steps >= self.max_steps''',
'''        et = ((d > _link_thr) or (torso_up_y(quat) < self.tilt_thr)
              or (float(env.d.qpos[1]) < self.h_thr) or (c["e_pos"] > 0.8))
        trunc = (not et) and (env.frame >= env.T - 1 or self.steps >= self.max_steps)
        done = et or trunc''')
s=s.replace('''        self.prev_a = np.asarray(a, float).copy()
        self.obs = env.obs()
        return self.obs, float(rew), done, c, d''',
'''        self.prev_a = np.asarray(a, float).copy()
        self.obs = env.obs()
        return self.obs, float(rew), et, trunc, c, d''')
# --- учёт длины ВСЕХ эпизодов
s=s.replace('''        self.ep_lens = []

    def start(self):''','''        self.ep_lens = []
        self.ep_terms = []
        self.steps = 0

    def start(self):
        if getattr(self, "steps", 0) > 0:
            self.ep_lens.append(self.steps); self.ep_terms.append(False)   # незавершённый (обрезан rollout)''')
open(p,"w",encoding="utf-8").write(s); print("Roll: term/trunc + ep_lens all")
