p="eval_ramp.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''    prog_ok = bool(dx >= REF_FRAC * max(ref_dx, 1e-6)) if surv >= THRESH else False''',
'''    # guard: ratio при ref_disp<0.2 м раздут (in-place таргет); для гарда — абсолютный сдвиг >=0.1 м
    if surv >= THRESH:
        if ref_dx >= 0.2:
            prog_ok_guard = bool(dx >= REF_FRAC * ref_dx)
        else:
            prog_ok_guard = bool(dx >= 0.10)
    else:
        prog_ok_guard = False
    prog_ok = bool(dx >= REF_FRAC * max(ref_dx, 1e-6)) if surv >= THRESH else False''')
s=s.replace('''    return {"surv_s": round(surv, 2), "mpjpe": round(mpjpe, 3), "flight": round(float(np.mean(fl)), 3),''',
'''    return {"surv_s": round(surv, 2), "mpjpe": round(mpjpe, 3), "flight": round(float(np.mean(fl)), 3), "walk_ok_guard": bool(surv >= THRESH and mpjpe <= MPJPE_OK and prog_ok_guard and not frozen),''')
s=s.replace('''        frz = sum(1 for x in eps if x["frozen"]); ok = sum(1 for x in eps if x["walk_ok"])''',
'''        frz = sum(1 for x in eps if x["frozen"]); ok = sum(1 for x in eps if x["walk_ok"]); okg = sum(1 for x in eps if x["walk_ok_guard"])''')
s=s.replace('''                      "walking_survival": round(okc / max(tot, 1), 3),''','''                      "walking_survival": round(okc / max(tot, 1), 3),
                      "walking_survival_guard": round(okg / max(tot, 1), 3),''')
open(p,"w",encoding="utf-8").write(s); print("guard metric added")
