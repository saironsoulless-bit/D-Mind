p='torque_env.py'; s=open(p,encoding='utf-8').read()
old='''    def step_tau(self, tau):
        """tau: момент в Нм (48,)."""
        self.d.ctrl[:] = np.clip(np.asarray(tau, dtype=np.float64).reshape(-1), -self.max_tau, self.max_tau)
        for _ in range(self.n_substeps):
            if getattr(self, '_reflex', None) is not None and self._reflex.enabled:
                self._reflex.apply(self.d)
            self.mj.mj_step(self.m, self.d)
        self.frame += 1
        self.ep_steps += 1
        done = self.frame >= self.T - 1
        return self.obs(), 0.0, bool(done), {}'''
new='''    def step_tau(self, tau, target=None):
        """Один контрольный шаг (1/30 с).

        tau    — момент политики (Нм, 48), прикладывается каждый подшаг.
        target — целевые углы: тогда на КАЖДОМ подшаге добавляется PD: kp*(target−q) − kv*qd
                 (это ровно поведение исходного position-актуатора, у которого PD внутри интегратора).
        Итог: τ = clip(tau + PD, ±max_tau). При tau=0 и target=gate_policy → эквивалент старого серво.
        """
        tau = np.asarray(tau, dtype=np.float64).reshape(-1)
        for _ in range(self.n_substeps):
            if target is not None:
                q = self.d.qpos[self.qadr]; qd = self.d.qvel[self.dadr]
                t = tau + self.kp_pd * (np.asarray(target) - q) - self.kd_pd * qd
            else:
                t = tau
            self.d.ctrl[:] = np.clip(t, -self.max_tau, self.max_tau)
            if getattr(self, '_reflex', None) is not None and self._reflex.enabled:
                self._reflex.apply(self.d)
            self.mj.mj_step(self.m, self.d)
        self.frame += 1
        self.ep_steps += 1
        done = self.frame >= self.T - 1
        return self.obs(), 0.0, bool(done), {}'''
assert old in s; s=s.replace(old,new,1); open(p,'w',encoding='utf-8').write(s); print('patched per-substep PD')
