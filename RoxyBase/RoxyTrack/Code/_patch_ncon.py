p=r"track_env.py"
s=open(p,encoding="utf-8").read()
if "def ref_ncon" not in s:
    s=s.replace('''    def model_state(self):''','''    def _sole_heights(self, d):
        m = self.m; ys = []
        for g in self._sole:
            c = d.geom_xpos[g]; R = d.geom_xmat[g].reshape(3, 3)
            ys.append(c[1] - (abs(R[1, 2]) * m.geom_size[g, 1] + m.geom_size[g, 0]))
        return np.asarray(ys)

    def ref_ncon(self, t):
        """Сколько подошвенных капсул референса в контакте (y<0.005) на кадре t (кэш)."""
        self._ensure_ref()
        t = int(min(max(t, 0), self.T - 1))
        if not hasattr(self, "_ncon_cache"):
            self._ncon_cache = {}
        if t in self._ncon_cache:
            return self._ncon_cache[t]
        dr = self._dref; m = self.m
        dr.qpos[:] = self.Q[t]; dr.qvel[:] = 0.0
        self.mj.mj_forward(m, dr)
        ys = self._sole_heights(dr)
        dr.qpos[1] -= float(ys.min()); self.mj.mj_forward(m, dr)
        ys = self._sole_heights(dr)
        n = int((ys < 0.005).sum())
        self._ncon_cache[t] = n
        return n

    def policy_ncon(self):
        ys = self._sole_heights(self.d)
        return int((ys < 0.005).sum())

    def model_state(self):''')
    s=s.replace('''        self.clip = d; self.Q = d["Q"]; self.A = d["A"]; self.T = d["T"]
        self._refcache = {}''','''        self.clip = d; self.Q = d["Q"]; self.A = d["A"]; self.T = d["T"]
        self._refcache = {}
        self._ncon_cache = {}''')
open(p,"w",encoding="utf-8").write(s); print("ref_ncon/policy_ncon added")
