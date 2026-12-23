p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\track_env.py"
s=open(p,encoding="utf-8").read()
add = '''

    # ---------- reference state (model-consistent, grounded) ----------
    def _ensure_ref(self):
        if getattr(self, "_dref", None) is None:
            self._dref = self.mj.MjData(self.m)
            self._bids = [self.m.body(n.replace(" ", "_")).id for n in self.r.names]
            self._refcache = {}

    def ref_state(self, t):
        """(pos(21,3), quat(21,4) wxyz, tilt_deg, foot_y(2)) — эталон в модели, с grounding."""
        self._ensure_ref()
        t = int(min(max(t, 0), self.T - 1))
        if t in self._refcache:
            return self._refcache[t]
        dr = self._dref; m = self.m
        dr.qpos[:] = self.Q[t]; dr.qvel[:] = 0.0
        self.mj.mj_forward(m, dr)
        # grounding: сдвиг вниз до касания подошвой пола
        ys = []
        for g in self._sole:
            c = dr.geom_xpos[g]; R = dr.geom_xmat[g].reshape(3, 3)
            ys.append(c[1] - (abs(R[1, 2]) * m.geom_size[g, 1] + m.geom_size[g, 0]))
        dr.qpos[1] -= float(min(ys))
        self.mj.mj_forward(m, dr)
        pos = dr.xpos[self._bids].copy(); quat = dr.xquat[self._bids].copy()
        ch = pos[self.r.names.index("Chest")] - pos[self.r.names.index("Hips")]
        tilt = float(np.degrees(np.arccos(np.clip(ch[1] / max(np.linalg.norm(ch), 1e-9), -1, 1))))
        fy = np.array([pos[self.r.names.index("Left Foot"), 1], pos[self.r.names.index("Right Foot"), 1]])
        out = (pos, quat, tilt, fy)
        self._refcache[t] = out
        return out

    def model_state(self):
        self._ensure_ref()
        pos = self.d.xpos[self._bids].copy(); quat = self.d.xquat[self._bids].copy()
        ch = pos[self.r.names.index("Chest")] - pos[self.r.names.index("Hips")]
        tilt = float(np.degrees(np.arccos(np.clip(ch[1] / max(np.linalg.norm(ch), 1e-9), -1, 1))))
        fy = np.array([pos[self.r.names.index("Left Foot"), 1], pos[self.r.names.index("Right Foot"), 1]])
        return pos, quat, tilt, fy
'''
# insert before "if __name__"
i=s.index('if __name__ == "__main__":')
s=s[:i]+add+"\n\n"+s[i:]
# clear refcache on set_clip
s=s.replace("        self.clip = d; self.Q = d[\"Q\"]; self.A = d[\"A\"]; self.T = d[\"T\"]","        self.clip = d; self.Q = d[\"Q\"]; self.A = d[\"A\"]; self.T = d[\"T\"]\n        self._refcache = {}")
open(p,"w",encoding="utf-8").write(s); print("env ref_state added")
