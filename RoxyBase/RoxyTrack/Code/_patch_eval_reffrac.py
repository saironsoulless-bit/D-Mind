p="eval_ramp.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''    frozen = bool(surv > 1.5 and dx < 0.05 * max(ref_dx, 1e-6) and dx < 0.05 * max(ref_full, 1e-6))
    prog_ok = bool(dx >= REF_FRAC * max(ref_dx, 1e-6))''',
'''    frozen = bool(surv > 1.5 and dx < 0.05 * max(ref_dx, 1e-6) and dx < 0.05 * max(ref_full, 1e-6))
    # прогресс имеет смысл только для эпизодов, доживших до порога; иначе ref_disp ~0 -> деление взрывается
    prog_ok = bool(dx >= REF_FRAC * max(ref_dx, 1e-6)) if surv >= THRESH else False''')
s=s.replace('''            "root_disp": round(dx, 3), "ref_disp": round(ref_dx, 3),
            "ref_frac": round(dx / max(ref_dx, 1e-6), 3), "frozen": frozen, "walk_ok": ok}''',
'''            "root_disp": round(dx, 3), "ref_disp": round(ref_dx, 3),
            "ref_frac": (round(dx / max(ref_dx, 1e-6), 3) if surv >= THRESH else None),
            "frozen": frozen, "walk_ok": ok}''')
s=s.replace('''        sur += list(surv); mps += list(mp); fls += [x["flight"] for x in eps]; rf += [x["ref_frac"] for x in eps]''',
'''        sur += list(surv); mps += list(mp); fls += [x["flight"] for x in eps]
        rf += [x["ref_frac"] for x in eps if x["ref_frac"] is not None]''')
s=s.replace('''                      "ref_frac_mean": round(float(np.mean(rf)), 2)}''','''                      "ref_frac_mean": (round(float(np.mean(rf)), 2) if rf else None), "ref_frac_n": len(rf)}''')
open(p,"w",encoding="utf-8").write(s); print("eval_ramp ref_frac fixed")
