p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\track_env.py"
s=open(p,encoding="utf-8").read()
old='''    def step(self, action):
        a = np.clip(np.asarray(action, dtype=np.float64).reshape(-1), self.lo, self.hi)
        for _ in range(self.n_substeps):
            q = self.d.qpos[self.qadr]
            qd = self.d.qvel[self.dadr]
            tau = self.kp * (a - q) - self.kd * qd
            self.d.ctrl[:] = np.clip(tau, -self.maxforce, self.maxforce)
            self.mj.mj_step(self.m, self.d)
        self.frame += 1'''
new='''    def step(self, action):
        # position-актуаторы MuJoCo: ctrl = целевой угол; сила kp*(ctrl-q)-kv*qd считается на КАЖДОМ
        # физическом подшаге внутри интегратора (implicit), поэтому здесь только задаём цель.
        a = np.clip(np.asarray(action, dtype=np.float64).reshape(-1), self.lo, self.hi)
        self.d.ctrl[:] = a
        for _ in range(self.n_substeps):
            self.mj.mj_step(self.m, self.d)
        self.frame += 1'''
assert old in s; s=s.replace(old,new)
s=s.replace("        self.kp = (self.inertia * wn * wn) if kp is None else kp\n        self.kd = (2.0 * zeta * self.inertia * wn) if kd is None else kd\n        self.maxforce = np.abs(self.m.actuator_ctrlrange[:, 1]).copy() * max_force_scale",
"        self.kp = (self.inertia * wn * wn) if kp is None else kp\n        self.kd = (2.0 * zeta * self.inertia * wn) if kd is None else kd\n        self.maxforce = np.abs(self.m.actuator_ctrlrange[:, 1]).copy() * max_force_scale\n        self.use_position_actuators = True")
open(p,"w",encoding="utf-8").write(s); print("env switched to position actuators")
