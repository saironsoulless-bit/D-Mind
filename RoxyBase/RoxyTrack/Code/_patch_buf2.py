p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()

# --- цикл сбора: terminated/truncated раздельно + running mean/std reward
s=s.replace('''        OB = []; AC = []; LP = []; RW = []; DN = []; VA = []
        ep_km = []''','''        OB = []; AC = []; LP = []; RW = []; TERM = []; TRUNC = []; VA = []
        ep_km = []''')
s=s.replace('''            nobs, rew, done, comps, dlink = roll.step(a_np)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew); DN.append(done); VA.append(float(v))
            if done:
                ep_km.append((roll.steps, comps["e_pos"], dlink))
                roll.start()''',
'''            nobs, rew, term, trunc, comps, dlink = roll.step(a_np)
            # running-нормализация reward (накопительное среднее/дисперсия, без сдвига знака)
            _n = getattr(self_rs, "n", 0) + 1
            if _n == 1:
                self_rs.mean = rew; self_rs.var = 1.0
            else:
                _d = rew - self_rs.mean
                self_rs.mean += _d / _n
                self_rs.var = (1 - 1.0 / _n) * self_rs.var + _d * (rew - self_rs.mean)
            self_rs.n = _n
            rew_n = rew / (self_rs.var ** 0.5 + 1e-6)
            OB.append(ob.numpy()[0]); AC.append(a_np.copy()); LP.append(float(lp)); RW.append(rew_n)
            TERM.append(term); TRUNC.append(trunc); VA.append(float(v))
            if term or trunc:
                ep_km.append((roll.steps, comps["e_pos"], dlink, term))
                roll.start()''')
# --- GAE с разделением terminated/truncated
s=s.replace('''        adv = np.zeros(args.rollout); gae = 0.0
        for i in reversed(range(args.rollout)):
            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            if DN[i]: nv = 0.0
            delta = RW[i] + args.gamma * nv - VA[i]
            gae = delta + args.gamma * args.lam * (0.0 if DN[i] else gae)
            adv[i] = gae''',
'''        adv = np.zeros(args.rollout); gae = 0.0
        for i in reversed(range(args.rollout)):
            nv = last_v if i == args.rollout - 1 else VA[i + 1]
            if TERM[i]:
                nv = 0.0                      # терминация: ценности нет
            # truncated → bootstrap от V(s') (nv остаётся)
            delta = RW[i] + args.gamma * nv - VA[i]
            gae = delta + args.gamma * args.lam * (0.0 if TERM[i] else gae)
            adv[i] = gae''')
open(p,"w",encoding="utf-8").write(s); print("GAE term/trunc + reward running norm")
