p=r"reward_dm.py"
s=open(p,encoding="utf-8").read()
# глобальный множитель curt: помещаем параметр в total() через ключ в c
s=s.replace('''def total(c):
    reg = float(c.get("lam_reg", 1.0)) * (W_TILT * c["r_tilt"] + W_FOOT * c["r_foot"] - W_JERK * c["r_jerk"])
    track = (W_POSE * c["r_pose"] + W_VEL * c["r_v"] + W_EE * c["r_ee"] + W_COM * c["r_com"]
             + 0.15 * c.get("r_root_pos", 0.0) + 0.15 * c.get("r_root_vel", 0.0)
             + W_CP * c.get("r_cp", 0.0) + W_CONTACT * c.get("r_contact", 0.0)
             - W_FLIGHT * c.get("flight_pen", 0.0))
    return track + W_ALIVE * c["r_alive"] + reg''',
'''def total(c, w_pose=None, w_contact=None, w_flight=None):
    """Веса можно переопределить (куррикулум contact-приоритета)."""
    wp = W_POSE if w_pose is None else w_pose
    wc = W_CONTACT if w_contact is None else w_contact
    wf = W_FLIGHT if w_flight is None else w_flight
    reg = float(c.get("lam_reg", 1.0)) * (W_TILT * c["r_tilt"] + W_FOOT * c["r_foot"] - W_JERK * c["r_jerk"])
    track = (wp * c["r_pose"] + W_VEL * c["r_v"] + W_EE * c["r_ee"] + W_COM * c["r_com"]
             + 0.15 * c.get("r_root_pos", 0.0) + 0.15 * c.get("r_root_vel", 0.0)
             + W_CP * c.get("r_cp", 0.0) + wc * c.get("r_contact", 0.0)
             - wf * c.get("flight_pen", 0.0))
    return track + W_ALIVE * c["r_alive"] + reg''')
open(p,"w",encoding="utf-8").write(s)

q=r"ppo_track2.py"
t=open(q,encoding="utf-8-sig").read()
t=t.replace('''        rew = RDM.total(c)''','''        # curriculum contact-приоритет: первые 200k..400k рана — pose .35 / contact .45 / flight .45
        _cur = getattr(self, "contact_curriculum", None)
        if _cur:
            _w = _cur
        else:
            _w = {}
        rew = RDM.total(c, w_pose=_w.get("pose"), w_contact=_w.get("contact"), w_flight=_w.get("flight"))''')
t=t.replace('''        if args.et_curriculum:
            _cur0 = start_iter * args.rollout''','''        if args.contact_curriculum:
            _rel = gstep - start_iter * args.rollout
            if 200000 <= _rel < 400000:
                roll.contact_curriculum = {"pose": 0.35, "contact": 0.45, "flight": 0.45}
            else:
                roll.contact_curriculum = None
        if args.et_curriculum:
            _cur0 = start_iter * args.rollout''')
t=t.replace('ap.add_argument("--reflex_scale", type=float, default=0.0)   # 0.30 = sweet spot',
'ap.add_argument("--reflex_scale", type=float, default=0.0)   # 0.30 = sweet spot\n    ap.add_argument("--contact_curriculum", type=int, default=0)')
t=t.replace('''        self.nc_p = []; self.nc_r = []''','''        self.nc_p = []; self.nc_r = []
        self.contact_curriculum = None''')
open(q,"w",encoding="utf-8").write(t); print("contact curriculum wired (200-400k) + weights override")
