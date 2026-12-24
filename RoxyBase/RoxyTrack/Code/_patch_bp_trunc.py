p="balance_pretrain.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        done = h < 0.6 or up < 0.5 or self.steps >= self.max_steps
        self.obs = env.obs()
        return self.obs, float(rew), done''',
'''        term = (h < 0.6) or (up < 0.5)
        trunc = (not term) and (self.steps >= self.max_steps)
        self.obs = env.obs()
        return self.obs, float(rew), term, trunc''')
s=s.replace('''            nobs, rew, done = roll.step(a_np)''','''            nobs, rew, term, trunc = roll.step(a_np)''')
s=s.replace('''            RW.append(rew / (rs_var ** 0.5 + 1e-6)); TERM.append(done); VA.append(float(v))
            if done:
                ep_lens.append(roll.steps); roll.start()''',
'''            RW.append(rew / (rs_var ** 0.5 + 1e-6)); TERM.append(term); TRUNC.append(trunc); VA.append(float(v))
            if term or trunc:
                ep_lens.append(roll.steps); roll.start()''')
s=s.replace('''        OB = []; AC = []; LP = []; RW = []; TERM = []; VA = []''','''        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []''')
s=s.replace('''        LP = np.asarray(LP); RW = np.asarray(RW); TERM = np.asarray(TERM); VA = np.asarray(VA)''',
'''        LP = np.asarray(LP); RW = np.asarray(RW); TERM = np.asarray(TERM); TRUNC = np.asarray(TRUNC); VA = np.asarray(VA)''')
s=s.replace('''            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            if TERM[i]: nv = 0.0
            delta = RW[i] + 0.99 * nv - VA[i]
            gae = delta + 0.99 * 0.95 * (0.0 if TERM[i] else gae)''',
'''            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            if TERM[i]: nv = 0.0      # терминация (падение) — без bootstrap
            # truncated (таймаут 5 с) → bootstrap от V(s') остаётся
            delta = RW[i] + 0.99 * nv - VA[i]
            gae = delta + 0.99 * 0.95 * (0.0 if TERM[i] else gae)''')
open(p,"w",encoding="utf-8").write(s); print("term/trunc split in balance_pretrain")
