p="ppo_walk.py"
s=open(p,encoding="utf-8").read()

# anchor form "work": load q_rest_work
s=s.replace('''        self.q_rest = env.m.qpos0[env.qadr].copy()
        self.half_range = np.maximum((env.hi - env.lo) / 2.0, 1e-6)
        self.anchor_form = "rest"   # "rest" = вариант (б); "action" = старая форма a^2''',
'''        self.q_rest = env.m.qpos0[env.qadr].copy()
        self.q_rest_work = np.load(os.path.join(BC, "q_rest_work.npy"))
        self.half_range = np.maximum((env.hi - env.lo) / 2.0, 1e-6)
        self.anchor_form = "work"   # "work" = рабочая стойка (idle A073 f0); "rest" = qpos0 (старое); "action" = a^2
        # маска групп суставов для наблюдения за anchor (не меняет reward)
        self._jnames = [j["name"] for j in env.r.joints]
        def _gid(n):
            nl = n.lower()
            if any(k in nl for k in ("leg", "knee", "foot", "toe")): return "legs"
            if any(k in nl for k in ("spine", "chest", "neck", "head")): return "torso"
            return "arms"
        self._grp = [ _gid(n) for n in self._jnames ]''')

s=s.replace('''        if self.anchor_form == "rest":
            # anchor (b): наказание за позу, отличную от rest (qpos0), нормированное на полуширину лимитов
            _aq = (env.d.qpos[env.qadr] - self.q_rest) / self.half_range
            _anchor_t = -w["anchor"] * float(np.mean(_aq ** 2))
        else:
            _anchor_t = -w["anchor"] * float(np.mean(np.asarray(a) ** 2))''',
'''        if self.anchor_form in ("rest", "work"):
            _qref = self.q_rest_work if self.anchor_form == "work" else self.q_rest
            _aq = (env.d.qpos[env.qadr] - _qref) / self.half_range
            _anchor_t = -w["anchor"] * float(np.mean(_aq ** 2))
            # наблюдение: вклад anchor по группам суставов (legs / torso / arms)
            _sq = _aq ** 2
            _ga = {"legs": 0.0, "torso": 0.0, "arms": 0.0}
            for _i, _g in enumerate(self._grp):
                _ga[_g] += float(_sq[_i])
            self.gr_anchor.setdefault("legs", []).append(-w["anchor"] * _ga["legs"] / len(_sq))
            self.gr_anchor.setdefault("torso", []).append(-w["anchor"] * _ga["torso"] / len(_sq))
            self.gr_anchor.setdefault("arms", []).append(-w["anchor"] * _ga["arms"] / len(_sq))
        else:
            _anchor_t = -w["anchor"] * float(np.mean(np.asarray(a) ** 2))''')

# add gr_anchor storage
s=s.replace('''        self.contrib = {"alive": [], "prog": [], "pose": [], "anchor": [], "contact": [], "other": []}''',
'''        self.contrib = {"alive": [], "prog": [], "pose": [], "anchor": [], "contact": [], "other": []}
        self.gr_anchor = {"legs": [], "torso": [], "arms": []}''')

# args anchor_form default work
s=s.replace('''    ap.add_argument("--anchor_form", type=str, default="rest")   # "rest" = вариант (б) / "action" = старая a^2''',
'''    ap.add_argument("--anchor_form", type=str, default="work")   # "work" = рабочая стойка; "rest" = qpos0; "action" = a^2''')

# log group anchor (rolling 2048) in rec
s=s.replace('''               "ep_other": float(np.mean([e["other"] for e in ep_contrib_log])) if ep_contrib_log else None,''',
'''               "ep_other": float(np.mean([e["other"] for e in ep_contrib_log])) if ep_contrib_log else None,
               "gr_anchor_legs": float(np.mean(roll.gr_anchor["legs"][-2048:])) if roll.gr_anchor["legs"] else None,
               "gr_anchor_torso": float(np.mean(roll.gr_anchor["torso"][-2048:])) if roll.gr_anchor["torso"] else None,
               "gr_anchor_arms": float(np.mean(roll.gr_anchor["arms"][-2048:])) if roll.gr_anchor["arms"] else None,''')
open(p,"w",encoding="utf-8").write(s); print("anchor work form + group observation added")
