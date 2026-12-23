p=r"track_env.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        self.d.ctrl[:] = a
        for _ in range(self.n_substeps):
            self.mj.mj_step(self.m, self.d)
        self.frame += 1''','''        self.d.ctrl[:] = a
        for _ in range(self.n_substeps):
            if getattr(self, "_reflex", None) is not None and self._reflex.enabled:
                self._reflex.apply(self.d)
            self.mj.mj_step(self.m, self.d)
        self.frame += 1''')
# create reflex attribute lazily
s=s.replace('''    def step(self, action):''','''    def ensure_reflex(self, enabled=False, vest=True):
        if getattr(self, "_reflex", None) is None:
            from reflex_mj import Reflexes
            self._reflex = Reflexes(self)
        self._reflex.enabled = bool(enabled)
        self._reflex.vest_on = bool(vest)
        return self._reflex

    def step(self, action):''')
open(p,"w",encoding="utf-8").write(s); print("reflex hook in step")
