p="ppo_ramp.py"
s=open(p,encoding="utf-8").read()
# переместить вычисление _wt до использования
s=s.replace('''        self.nc_p.append(nc_p); self.nc_r.append(nc_r)
        self._wt_list.append(float(_wt) if getattr(self, "adaptive", False) else float(self.w["pose"]))''',
'''        self.nc_p.append(nc_p); self.nc_r.append(nc_r)''')
s=s.replace('''        w = self.w
        if getattr(self, "adaptive", False):''','''        w = self.w
        if getattr(self, "adaptive", False):''')
s=s.replace('''        else:
            _wt = w["pose"]
        rew = (_wt * c["r_pose"]''','''        else:
            _wt = w["pose"]
        self._wt_list.append(float(_wt))
        rew = (_wt * c["r_pose"]''')
open(p,"w",encoding="utf-8").write(s); print("wt order fixed")
