p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
# capture point: com + v_com/omega0, omega0=sqrt(g/h_com)
s=s.replace('''        c = RDM.components(pos, rpos, quat, rquat, tilt,''',
'''        # capture point (ξ = com + v_com/ω0), ω0 = sqrt(g/h_com)
        _com = env.d.subtree_com[1]; _vcom = env.d.cvel[1][3:6] if False else (env.d.subtree_com[1] - getattr(roll_prev_com, "v", env.d.subtree_com[1])) * 30.0 if False else np.zeros(3)
        try:
            _vcom = (env.d.subtree_com[1] - roll_prev_com.v) * 30.0
        except Exception:
            _vcom = np.zeros(3)
        roll_prev_com.v = env.d.subtree_com[1].copy()
        _w0 = float(np.sqrt(9.81 / max(float(_com[1]), 0.2)))
        _xi = _com + _vcom / _w0
        _rcom = np.asarray(rpos).mean(0)
        _xi_ref = _rcom + np.asarray(rv[0:3]) / _w0
        c = RDM.components(pos, rpos, quat, rquat, tilt,''')
s=s.replace('''                           com_err=com_rel, joint_vel_err=jv_err, lam_reg=self.lam_reg)''',
'''                           com_err=com_rel, joint_vel_err=jv_err, lam_reg=self.lam_reg,
                           cp_err=(_xi - _xi_ref)[[0, 2]])''')
s=s.replace('''    class _RS: pass''','''    class _PC: pass
    roll_prev_com = _PC(); roll_prev_com.v = None
    class _RS: pass''')
# init prev com at episode start
s=s.replace('''        self.steps = 0; self.prev_a = None; self.obs = env.obs()''',
'''        self.steps = 0; self.prev_a = None; self.obs = env.obs()
        try: roll_prev_com.v = env.d.subtree_com[1].copy()
        except Exception: pass''')
open(p,"w",encoding="utf-8").write(s); print("cp wired into ppo_track2")
