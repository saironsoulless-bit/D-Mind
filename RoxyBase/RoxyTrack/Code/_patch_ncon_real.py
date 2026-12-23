p=r"track_env.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''    def policy_ncon(self):
        ys = self._sole_heights(self.d)
        return int((ys < 0.005).sum())''',
'''    def policy_ncon(self):
        """Число РЕАЛЬНЫХ контактов (data.contact) капсул подошв с полом."""
        m = self.m; d = self.d
        if not hasattr(self, "_floor_id"):
            self._floor_id = m.geom("floor").id if m.geom("floor").id >= 0 else -1
        soles = set(self._sole); n = 0
        for i in range(d.ncon):
            c = d.contact[i]
            g1 = int(c.geom1); g2 = int(c.geom2)
            if (g1 in soles and g2 == self._floor_id) or (g2 in soles and g1 == self._floor_id):
                n += 1
        return n''')
# кэш ref_ncon тоже через контакты: FK эталона + forward даёт ncon
s=s.replace('''        ys = self._sole_heights(dr)
        dr.qpos[1] -= float(ys.min()); self.mj.mj_forward(m, dr)
        ys = self._sole_heights(dr)
        n = int((ys < 0.005).sum())''',
'''        ys = self._sole_heights(dr)
        dr.qpos[1] -= float(ys.min()); self.mj.mj_forward(m, dr)
        fid = m.geom("floor").id
        soles = set(self._sole); n = 0
        for i in range(dr.ncon):
            c = dr.contact[i]; g1 = int(c.geom1); g2 = int(c.geom2)
            if (g1 in soles and g2 == fid) or (g2 in soles and g1 == fid):
                n += 1''')
open(p,"w",encoding="utf-8").write(s); print("ncon via real contacts")
