s=open('world_com.py',encoding='utf-8').read()
if 'def lateral_margin' not in s:
    s += '''

def support_margins(env, contact_th=0.01):
    """Запас мирового CoM до границ опорного полигона по осям: lateral (x) и fore-aft (z).
    ВАЖНО: в этой модели up = y (высота), горизонталь = (x, z); lateral = x, forward = z.
    Возвращает (lat, fwd, xi) или (None, None, None), если опорных точек < 2."""
    m = env.m
    ys = env._sole_heights(env.d)
    pts = []
    for i, g in enumerate(env._sole):
        if ys[i] < contact_th:
            c = env.d.geom_xpos[g]; R = env.d.geom_xmat[g].reshape(3, 3)
            ax = R[:, 2] * m.geom_size[g, 1]
            for sgn in (-1, 1):
                pts.append((c[0] + sgn * ax[0], c[2] + sgn * ax[2]))
    if len(pts) < 2:
        return None, None, None
    pts = np.asarray(pts); com = env.d.subtree_com[1]
    xmin, xmax = pts[:, 0].min(), pts[:, 0].max()
    zmin, zmax = pts[:, 1].min(), pts[:, 1].max()
    lat = float(min(com[0] - xmin, xmax - com[0]))
    fwd = float(min(com[2] - zmin, zmax - com[2]))
    return lat, fwd, float(com[0])


def lateral_margin(env):
    lat, fwd, xi = support_margins(env)
    return lat
'''
    open('world_com.py','w',encoding='utf-8').write(s)
    print('world_com: lateral_margin/support_margins added')

p='ppo_walkonly.py'; t=open(p,encoding='utf-8').read()
# import
t=t.replace('from world_com import support_margin, R_COM_SCALE, MARGIN0  # noqa: E402',
            'from world_com import support_margin, support_margins, R_COM_SCALE, MARGIN0  # noqa: E402',1)
# flags
t=t.replace('''    ap.add_argument("--no_ladder", type=int, default=0)''',
'''    ap.add_argument("--no_ladder", type=int, default=0)
    ap.add_argument("--w_lat", type=float, default=0.0)      # lateral CoM margin penalty weight (normalized by MARGIN0)
    ap.add_argument("--w_yaw", type=float, default=0.0)      # yaw-rate penalty weight (normalized by (0.5 rad/s)^2)
    ap.add_argument("--com_walk", type=float, default=-1.0)  # walk-mode com weight override (default: w["com"])
    ap.add_argument("--eval_prefix", type=str, default="ppo_walkonly")  # prefix for slices/log json''',1)
# roll init: store lat/yaw weights
t=t.replace('''        self.com_scale = R_COM_SCALE''','''        self.com_scale = R_COM_SCALE
        self.w_lat = 0.0; self.w_yaw = 0.0   # lateral balance (added in ppo_lat run)''',1)
# contrib keys
t=t.replace('''self.contrib = {"alive": [], "prog": [], "pose": [], "anchor": [], "contact": [], "other": [], "com": [], "flight": []}''',
'''self.contrib = {"alive": [], "prog": [], "pose": [], "anchor": [], "contact": [], "other": [], "com": [], "flight": [], "lat": [], "yaw": []}''',1)
old_ec='''"other": 0.0, "steps": 0, "com": 0.0, "flight": 0.0, "mode": "walk"}'''
new_ec='''"other": 0.0, "steps": 0, "com": 0.0, "flight": 0.0, "lat": 0.0, "yaw": 0.0, "mode": "walk"}'''
assert t.count(old_ec)==2, t.count(old_ec)
t=t.replace(old_ec,new_ec)
# in step: compute lateral margin + yaw penalty and add to reward
old='''        _com_t = w["com"] * c["r_com"]
        _contact_t = w["contact"] * c["r_contact"]
        _flight_t = -w["flight"] * c["flight_pen"]
        rew = (_pose_t + w["vel"] * c["r_v"] + w["ee"] * c["r_ee"] + _com_t
               + w["root"] * (c["r_root_pos"] + c["r_root_vel"]) + w["cp"] * c["r_cp"]
               + _contact_t + _flight_t + _alive_t + RDM.W_TILT * c["r_tilt"] + RDM.W_FOOT * c["r_foot"]
               - RDM.W_JERK * c["r_jerk"] + _anchor_t)'''
new='''        _com_t = w["com"] * c["r_com"]
        _contact_t = w["contact"] * c["r_contact"]
        _flight_t = -w["flight"] * c["flight_pen"]
        # ---- LATERAL BALANCE (приказ 12-25 23:40): латераль = ось x (up = y, forward = z)
        _lat_m, _fwd_m, _xi = support_margins(env)
        _lat_t = 0.0; _yaw_t = 0.0
        if self.w_lat > 0.0:
            if _lat_m is None:
                _lat_m = -0.5
            _lat_pen = max(0.0, -float(_lat_m)) / MARGIN0      # нормировано на запас рабочей стойки 0.0925 м
            _lat_t = -self.w_lat * _lat_pen
        if self.w_yaw > 0.0:
            _yaw_rate = float(env.d.qvel[4])                    # angular vel about up-axis y = yaw rate, rad/s
            _yaw_t = -self.w_yaw * (_yaw_rate / 0.5) ** 2
        rew = (_pose_t + w["vel"] * c["r_v"] + w["ee"] * c["r_ee"] + _com_t
               + w["root"] * (c["r_root_pos"] + c["r_root_vel"]) + w["cp"] * c["r_cp"]
               + _contact_t + _flight_t + _alive_t + RDM.W_TILT * c["r_tilt"] + RDM.W_FOOT * c["r_foot"]
               - RDM.W_JERK * c["r_jerk"] + _anchor_t + _lat_t + _yaw_t)'''
assert old in t; t=t.replace(old,new,1)
# contib append + other
t=t.replace('''        self.contrib["com"].append(_com_t); self.contrib["flight"].append(_flight_t)
        self.contrib["other"].append(rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t)''',
'''        self.contrib["com"].append(_com_t); self.contrib["flight"].append(_flight_t)
        self.contrib["lat"].append(_lat_t); self.contrib["yaw"].append(_yaw_t)
        self.contrib["other"].append(rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t - _lat_t - _yaw_t)''',1)
t=t.replace('''        _ec["contact"] += _contact_t; _ec["other"] += (rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t); _ec["steps"] += 1
        _ec["com"] += _com_t; _ec["flight"] += _flight_t; _ec["mode"] = self.cur_mode''',
'''        _ec["contact"] += _contact_t; _ec["other"] += (rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t - _lat_t - _yaw_t); _ec["steps"] += 1
        _ec["com"] += _com_t; _ec["flight"] += _flight_t; _ec["lat"] += _lat_t; _ec["yaw"] += _yaw_t; _ec["mode"] = self.cur_mode''',1)
# set roll weights after roll.w_prog
t=t.replace('''    roll.w_prog = float(args.w_prog)
    roll.anchor_idle_only = bool(args.anchor_idle_only)''','''    roll.w_prog = float(args.w_prog)
    roll.w_lat = float(args.w_lat); roll.w_yaw = float(args.w_yaw)
    roll.anchor_idle_only = bool(args.anchor_idle_only)''',1)
# weights dict: com_walk override
old='''        roll.w = dict(pose=0.65, anchor=float(aw), contact=0.25, flight=0.20, root=0.15, vel=0.10,
                      ee=0.15, com=0.10, cp=0.08)'''
new='''        roll.w = dict(pose=0.65, anchor=float(aw), contact=0.25, flight=0.20, root=0.15, vel=0.10,
                      ee=0.15, com=(float(args.com_walk) if args.com_walk >= 0 else 0.10), cp=0.08)'''
assert old in t; t=t.replace(old,new,1)
# log keys: lat/yaw per-mode means
t=t.replace('''               "idle_flight": _mean_mode(("flight",), "idle"), "walk_flight": _mean_mode(("flight",), "walk"),''',
'''               "idle_flight": _mean_mode(("flight",), "idle"), "walk_flight": _mean_mode(("flight",), "walk"),
               "idle_lat": _mean_mode(("lat",), "idle"), "walk_lat": _mean_mode(("lat",), "walk"),
               "idle_yaw": _mean_mode(("yaw",), "idle"), "walk_yaw": _mean_mode(("yaw",), "walk"),''',1)
t=t.replace('''            print("   walk: alive %+.2f pose %+.2f anchor %+.2f contact %+.2f com %+.2f flight %+.2f (steps %.0f)" % (
                rec["walk_alive"] or 0, rec["walk_pose"] or 0, rec["walk_anchor"] or 0, rec["walk_contact"] or 0,
                rec["walk_com"] or 0, rec["walk_flight"] or 0, rec["walk_steps"] or 0), flush=True)''',
'''            print("   walk: alive %+.2f pose %+.2f anchor %+.2f contact %+.2f com %+.2f flight %+.2f lat %+.3f yaw %+.3f (steps %.0f)" % (
                rec["walk_alive"] or 0, rec["walk_pose"] or 0, rec["walk_anchor"] or 0, rec["walk_contact"] or 0,
                rec["walk_com"] or 0, rec["walk_flight"] or 0, rec.get("walk_lat") or 0, rec.get("walk_yaw") or 0,
                rec["walk_steps"] or 0), flush=True)''',1)
# eval_prefix for slices/log
t=t.replace('''json.dump(evlog, open(os.path.join(BC, "ppo_walkonly_slices.json"), "w"), indent=1)
            json.dump(logs, open(os.path.join(BC, "ppo_walkonly_log.json"), "w"), indent=1)''',
'''json.dump(evlog, open(os.path.join(BC, args.eval_prefix + "_slices.json"), "w"), indent=1)
            json.dump(logs, open(os.path.join(BC, args.eval_prefix + "_log.json"), "w"), indent=1)''',1)
t=t.replace('"note": "ppo_idle: idle-tracking (A073) + walk 21, mix 1:1, world-CoM, anchor_work, warm start balance_work_baked"',
            '"note": "ppo_walkonly/lat: walk 21, world-CoM, w_lat/w_yaw optional"',1)
open(p,'w',encoding='utf-8').write(t)
import ast; ast.parse(t); print('ppo_walkonly patched: w_lat/w_yaw/com_walk/eval_prefix')
