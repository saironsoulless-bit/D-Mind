p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
s=s.replace('''        _com = env.d.subtree_com[1]; _vcom = env.d.cvel[1][3:6] if False else (env.d.subtree_com[1] - getattr(roll_prev_com, "v", env.d.subtree_com[1])) * 30.0 if False else np.zeros(3)
        try:
            _vcom = (env.d.subtree_com[1] - roll_prev_com.v) * 30.0
        except Exception:
            _vcom = np.zeros(3)
        roll_prev_com.v = env.d.subtree_com[1].copy()''',
'''        _com = env.d.subtree_com[1]
        if getattr(self, "_prev_com", None) is None:
            _vcom = np.zeros(3)
        else:
            _vcom = (_com - self._prev_com) * 30.0
        self._prev_com = _com.copy()''')
s=s.replace('''        try: roll_prev_com.v = env.d.subtree_com[1].copy()
        except Exception: pass''','''        try: self._prev_com = env.d.subtree_com[1].copy()
        except Exception: self._prev_com = None''')
s=s.replace('''    class _PC: pass
    roll_prev_com = _PC(); roll_prev_com.v = None
    class _RS: pass''','''    class _RS: pass''')
open(p,"w",encoding="utf-8").write(s); print("prev com -> Roll attr")
