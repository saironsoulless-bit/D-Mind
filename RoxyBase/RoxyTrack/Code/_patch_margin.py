p=r"track_env.py"
s=open(p,encoding="utf-8").read()
if "def ref_margin" not in s:
    s=s.replace('''    def model_state(self):''','''    def ref_margin(self, t):
        """Горизонтальный запас CoM референса до границы опоры (м). <0 = CoM вне опоры."""
        self._ensure_ref()
        if not hasattr(self, "_margin_cache"):
            self._margin_cache = {}
        t = int(min(max(t, 0), self.T - 1))
        if t in self._margin_cache:
            return self._margin_cache[t]
        dr = self._dref; m = self.m
        dr.qpos[:] = self.Q[t]; dr.qvel[:] = 0.0
        self.mj.mj_forward(m, dr)
        ys = self._sole_heights(dr); dr.qpos[1] -= float(ys.min()); self.mj.mj_forward(m, dr)
        ys = self._sole_heights(dr); pts = []
        for i, g in enumerate(self._sole):
            if ys[i] < 0.01:
                c = dr.geom_xpos[g]; pts.append((c[0], c[2]))
        if not pts:
            val = -0.5
        else:
            pts = np.asarray(pts); com = dr.subtree_com[1]
            dx = min(com[0] - pts[:, 0].min(), pts[:, 0].max() - com[0])
            dz = min(com[2] - pts[:, 1].min(), pts[:, 1].max() - com[2])
            val = float(min(dx, dz))
        self._margin_cache[t] = val
        return val

    def model_state(self):''')
    s=s.replace('''        self._refcache = {}
        self._ncon_cache = {}''','''        self._refcache = {}
        self._ncon_cache = {}
        self._margin_cache = {}''')
open(p,"w",encoding="utf-8").write(s); print("ref_margin added")
