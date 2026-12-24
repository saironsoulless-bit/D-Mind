import ast
src = open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\ppo_walk.py', encoding='utf-8').read()
s = src
s = s.replace('"""ppo_ramp.py — ramp tracking от zero-init политики + L2-якорь к rest.',
              '"""ppo_idle.py — idle-tracking (neutral_idle_loop_001/A073) + walking, микс 1:1, мировой CoM, warm start balance_work_baked.', 1)
assert 'from world_com import' not in s
s = s.replace('import reward_dm as RDM  # noqa: E402',
              'import reward_dm as RDM  # noqa: E402\nfrom world_com import support_margin, R_COM_SCALE, MARGIN0  # noqa: E402', 1)

old = 'class Roll:\n    def __init__(self, env, rows, rng, push=6.0, max_steps=150):\n        self.env = env; self.rows = rows; self.rng = rng\n        self.push = push; self.max_steps = max_steps\n'
new = ('class Roll:\n    def __init__(self, env, rows, rng, push=6.0, max_steps=150, p_idle=0.5, push_prob=0.03):\n'
       '        self.env = env; self.rows = rows; self.rng = rng\n'
       '        self.push = push; self.max_steps = max_steps\n'
       '        self.p_idle = float(p_idle); self.push_prob = float(push_prob); self.cur_mode = "walk"\n'
       '        self.idle_rows = [r for r in rows if r.get("mode") == "idle"]\n'
       '        self.walk_rows = [r for r in rows if r.get("mode") != "idle"]\n'
       '        self.com_scale = R_COM_SCALE\n')
assert old in s
s = s.replace(old, new, 1)

old = ('    def start(self):\n        env = self.env\n        r = self.rows[int(self.rng.integers(0, len(self.rows)))]\n'
       '        env._cache.clear(); env.set_clip(r["npz"])\n')
new = ('    def start(self, mode=None):\n        env = self.env\n'
       '        # mode: "idle" / "walk" (контроллер композиции по шагам); None -> случайно по p_idle\n'
       '        if mode is None:\n'
       '            mode = "idle" if (self.idle_rows and self.rng.random() < self.p_idle) else "walk"\n'
       '        if mode == "idle" and self.idle_rows:\n'
       '            pool = self.idle_rows; self.cur_mode = "idle"\n'
       '        else:\n'
       '            pool = self.walk_rows if self.walk_rows else self.rows; self.cur_mode = "walk"\n'
       '        r = pool[int(self.rng.integers(0, len(pool)))]\n'
       '        env._cache.clear(); env.set_clip(r["npz"])\n')
assert old in s
s = s.replace(old, new, 1)

old = '        if self.rng.random() < 0.03:\n            j = self.rng.uniform(-1, 1, 2) * self.push\n'
new = '        if self.cur_mode == "idle" and self.rng.random() < self.push_prob:\n            j = self.rng.uniform(-1, 1, 2) * self.push\n'
assert old in s
s = s.replace(old, new, 1)

old = '                           ncon_err=float(nc_p - nc_r), ncon_pol=nc_p, ncon_ref=nc_r)\n        w = self.w\n'
new = ('                           ncon_err=float(nc_p - nc_r), ncon_pol=nc_p, ncon_ref=nc_r)\n'
       '        # МИРОВОЙ CoM: запас CoM до опорного полигона (ремонт слепого root-relative r_com)\n'
       '        c["r_com"] = float(np.clip(support_margin(env) / self.com_scale, 0.0, 1.0))\n'
       '        w = self.w\n')
assert old in s
s = s.replace(old, new, 1)

old = '        _contact_t = w["contact"] * c["r_contact"] - w["flight"] * c["flight_pen"]\n'
new = ('        _com_t = w["com"] * c["r_com"]\n'
       '        _contact_t = w["contact"] * c["r_contact"]\n'
       '        _flight_t = -w["flight"] * c["flight_pen"]\n')
assert old in s
s = s.replace(old, new, 1)

# rew: separate com and flight terms
old = '        rew = (_pose_t + w["vel"] * c["r_v"] + w["ee"] * c["r_ee"] + w["com"] * c["r_com"]\n'
assert old in s
s = s.replace(old, '        rew = (_pose_t + w["vel"] * c["r_v"] + w["ee"] * c["r_ee"] + _com_t\n', 1)
old = '               + _contact_t + _alive_t + RDM.W_TILT * c["r_tilt"] + RDM.W_FOOT * c["r_foot"]\n'
assert old in s
s = s.replace(old, '               + _contact_t + _flight_t + _alive_t + RDM.W_TILT * c["r_tilt"] + RDM.W_FOOT * c["r_foot"]\n', 1)

# ep_contrib keys (2 places)
oldk = '"other": 0.0, "steps": 0}'
newk = '"other": 0.0, "steps": 0, "com": 0.0, "flight": 0.0, "mode": "walk"}'
assert s.count(oldk) == 2, s.count(oldk)
s = s.replace(oldk, newk)

old = '        self.contrib["anchor"].append(_anchor_t); self.contrib["contact"].append(_contact_t)\n'
new = '        self.contrib["anchor"].append(_anchor_t); self.contrib["contact"].append(_contact_t)\n        self.contrib["com"].append(_com_t); self.contrib["flight"].append(_flight_t)\n'
assert old in s
s = s.replace(old, new, 1)
old = '        self.contrib["other"].append(rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t)\n'
new = '        self.contrib["other"].append(rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t)\n'
assert old in s
s = s.replace(old, new, 1)

old = '        _ec["contact"] += _contact_t; _ec["other"] += (rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t); _ec["steps"] += 1\n'
new = '        _ec["contact"] += _contact_t; _ec["other"] += (rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t); _ec["steps"] += 1\n'
assert old in s
s = s.replace(old, new, 1)
old = '        _ec["contact"] += _contact_t; _ec["other"] += (rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t); _ec["steps"] += 1\n'
if old in s:
    pass
# add com/flight accumulation after ep_contrib lines
old = '        _ec["contact"] += _contact_t; _ec["other"] += (rew - _alive_t - _F - _pose_t - _anchor_t - _contact_t - _flight_t - _com_t); _ec["steps"] += 1\n'
assert old in s
s = s.replace(old, old + '        _ec["com"] += _com_t; _ec["flight"] += _flight_t; _ec["mode"] = self.cur_mode\n', 1)

old = '        self.contrib = {"alive": [], "prog": [], "pose": [], "anchor": [], "contact": [], "other": []}\n'
new = '        self.contrib = {"alive": [], "prog": [], "pose": [], "anchor": [], "contact": [], "other": [], "com": [], "flight": []}\n'
assert old in s
s = s.replace(old, new, 1)

# start(): mark mode in ep_contrib
old = '        self.ep_contrib = {"alive": 0.0, "prog": 0.0, "pose": 0.0, "anchor": 0.0, "contact": 0.0, "other": 0.0, "steps": 0, "com": 0.0, "flight": 0.0, "mode": "walk"}\n        return self.obs\n'
if old in s:
    s = s.replace(old, old.replace('return self.obs', 'self.ep_contrib["mode"] = self.cur_mode\n        return self.obs'), 1)
else:
    # find the start() ep_contrib line ending with return
    import re
    m = re.search(r'        self\.ep_contrib = \{[^\n]*\}\n        return self\.obs\n', s)
    assert m, 'start ep_contrib not found'
    s = s[:m.start()] + s[m.start():m.end()].replace('        return self.obs\n', '        self.ep_contrib["mode"] = self.cur_mode\n        return self.obs\n') + s[m.end():]

idx = s.index('def main():')
head = s[:idx]
ast.parse(head + '\ndef main():\n    pass\n')
open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\_ppo_idle_head.py', 'w', encoding='utf-8').write(head)
print("head ok, len", len(head))
