p=r"track_env.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''    def policy_ncon(self):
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
        return n''',
'''    def policy_ncon(self):
        """Число подошвенных капсул в пределах 5 мм от пола (высотный прокси; согласован с ref_ncon)."""
        ys = self._sole_heights(self.d)
        return int((ys < 0.005).sum())

    def sole_min_height(self):
        return float(self._sole_heights(self.d).min())''')
s=s.replace('''        fid = m.geom("floor").id
        soles = set(self._sole); n = 0
        for i in range(dr.ncon):
            c = dr.contact[i]; g1 = int(c.geom1); g2 = int(c.geom2)
            if (g1 in soles and g2 == fid) or (g2 in soles and g1 == fid):
                n += 1''',
'''        ys = self._sole_heights(dr)
        n = int((ys < 0.005).sum())''')
open(p,"w",encoding="utf-8").write(s); print("reverted to height proxy for both")
