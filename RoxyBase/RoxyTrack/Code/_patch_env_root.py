p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\track_env.py"
s=open(p,encoding="utf-8").read()

# 1) obs: добавить ref root pos/vel/quat на t+1 (13 dims)
old='''        ph = t / max(1, self.T - 1)
        return np.concatenate([q, qd, [height], quat, lv, av, ref, refl,
                               [ph, np.sin(2 * np.pi * ph), np.cos(2 * np.pi * ph)]]).astype(np.float32)'''
new='''        ph = t / max(1, self.T - 1)
        rp1, rv1, rq1 = self._ref_root(tl)
        return np.concatenate([q, qd, [height], quat, lv, av, ref, refl,
                               [ph, np.sin(2 * np.pi * ph), np.cos(2 * np.pi * ph)],
                               rp1, rv1, rq1]).astype(np.float32)

    def _ref_root(self, t):
        """root эталона на кадре t: pos(3), vel lin(3)+ang(3), quat wxyz(4)."""
        t = int(min(max(t, 0), self.T - 1))
        Q = self.Q
        pos = Q[t][0:3].copy()
        qw = Q[t][3:7].copy()
        t2 = min(t + 1, self.T - 1); t1 = max(t - 1, 0)
        if t2 > t1:
            dt = (t2 - t1) / 30.0
            vel = np.zeros(6)
            vel[0:3] = (Q[t2][0:3] - Q[t1][0:3]) / dt
            a = Q[t1][3:7]; b = Q[t2][3:7]
            cx, cy, cz, cw = -a[0], -a[1], -a[2], a[3]
            qx = b[3]*cx + b[0]*cw + b[1]*cz - b[2]*cy
            qy = b[3]*cy - b[0]*cz + b[1]*cw + b[2]*cx
            qz = b[3]*cz + b[0]*cy - b[1]*cx + b[2]*cw
            qww = b[3]*cw - b[0]*cx - b[1]*cy - b[2]*cz
            if qww < 0: qx, qy, qz, qww = -qx, -qy, -qz, -qww
            vn = (qx*qx + qy*qy + qz*qz) ** 0.5
            if vn > 1e-9:
                ang = 2 * np.arctan2(vn, qww)
                vel[3:6] = np.array([qx, qy, qz]) / vn * (ang / dt)
        else:
            vel = np.zeros(6)
        return pos.astype(np.float32), vel.astype(np.float32), qw.astype(np.float32)'''
assert old in s; s=s.replace(old,new)

# 2) obs_dim
s=s.replace("        self.obs_dim = 96 + 11 + 48 * (1 + lookahead) + 3","        self.obs_dim = 96 + 11 + 48 * (1 + lookahead) + 3 + 13")

# 3) init: root vel из эталона
s=s.replace('''        self.d.qpos[:] = self.Q[self.frame]
        self.d.qvel[:] = 0.0
        self.d.ctrl[:] = 0.0''','''        self.d.qpos[:] = self.Q[self.frame]
        self.d.qvel[:] = 0.0
        _rp, _rv, _rq = self._ref_root(self.frame)
        self.d.qvel[0:6] = _rv
        self.d.ctrl[:] = 0.0''')
open(p,"w",encoding="utf-8").write(s); print("env: obs+13, init root vel from ref")
