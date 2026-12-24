p="eval_ramp.py"
s=open(p,encoding="utf-8").read()

# helper: per-foot contacts
if "def _foot_contacts" not in s:
    s=s.replace("def run_episode(", '''def _foot_contacts(env):
    """(left_in_contact, right_in_contact) по 6 подошвенным капсулам (высотный прокси <5 мм)."""
    ys = env._sole_heights(env.d)
    left = any(ys[i] < 0.005 for i, g in enumerate(env._sole) if "Left" in env.m.geom(g).name)
    right = any(ys[i] < 0.005 for i, g in enumerate(env._sole) if "Right" in env.m.geom(g).name)
    return bool(left), bool(right)


def run_episode(''')

# collect foot contacts in the loop
s=s.replace('''        fl.append(1.0 if (cp == 0 and cr > 0) else 0.0)
        if float(env.d.qpos[1]) < ET_H''','''        fl.append(1.0 if (cp == 0 and cr > 0) else 0.0)
        _lc, _rc = _foot_contacts(env)
        lonly += 1 if (_lc and not _rc) else 0
        ronly += 1 if (_rc and not _lc) else 0
        if float(env.d.qpos[1]) < ET_H''')
s=s.replace('''    mp = []; fl = []; ncp = []; ncr = []
    k = 0''','''    mp = []; fl = []; ncp = []; ncr = []
    lonly = 0; ronly = 0
    k = 0''')
s=s.replace('''            "frozen": frozen, "walk_ok": ok}''','''            "frozen": frozen, "walk_ok": ok,
            "gait_cycle": bool(lonly >= 2 and ronly >= 2),
            "frames_lonly": lonly, "frames_ronly": ronly}''')
# per-clip + summary gait fraction
s=s.replace('''        frz = sum(1 for x in eps if x["frozen"]); ok = sum(1 for x in eps if x["walk_ok"]); okg = sum(1 for x in eps if x["walk_ok_guard"])''',
'''        frz = sum(1 for x in eps if x["frozen"]); ok = sum(1 for x in eps if x["walk_ok"]); okg = sum(1 for x in eps if x["walk_ok_guard"])
        gait = sum(1 for x in eps if x.get("gait_cycle", False)); gait_tot += gait''')
s=s.replace('''        tot += n_ep; okc += ok; okg_tot += okg; frozen += [x for x in eps if x["frozen"]]''',
'''        tot += n_ep; okc += ok; okg_tot += okg; frozen += [x for x in eps if x["frozen"]]''')
s=s.replace('''    tot = 0; okc = 0; okg_tot = 0; frozen = []; sur = []; mps = []; fls = []; rf = []''',
'''    tot = 0; okc = 0; okg_tot = 0; gait_tot = 0; frozen = []; sur = []; mps = []; fls = []; rf = []''')
s=s.replace('''                                "frozen": frz, "walk_ok_frac": round(ok / n_ep, 2),
                                "walk_ok": int(ok), "n_ep": n_ep})''','''                                "frozen": frz, "walk_ok_frac": round(ok / n_ep, 2),
                                "walk_ok": int(ok), "n_ep": n_ep,
                                "gait_cycle_frac": round(gait / n_ep, 2),
                                "gait_cycle_all": sum(1 for x in eps if x.get("gait_cycle", False))})''')
s=s.replace('''                      "walking_survival_guard": round(okg_tot / max(tot, 1), 3),''',
'''                      "walking_survival_guard": round(okg_tot / max(tot, 1), 3),
                      "gait_cycle_frac": round(gait_tot / max(tot, 1), 3),
                      "gait_cycle_n": int(gait_tot),''')
open(p,"w",encoding="utf-8").write(s); print("gait metric patched")
