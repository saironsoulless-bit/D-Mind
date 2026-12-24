p="classify_candidates.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        disp = float(np.linalg.norm(rp[-1] - rp[0]))''','''        disp = float(np.linalg.norm(rp[-1] - rp[0]))
        # оконная статистика (45 кадров = 1.5 с, как эпизод eval): случайные окна по клипу
        win = []
        if T > 46:
            for f0 in range(0, T - 45, 3):
                win.append(float(np.linalg.norm(rp[f0 + 45] - rp[f0])))
        win = np.array(win) if len(win) else np.array([disp])
        frac_win_disp = float((win >= 0.2).mean())
        frac_win_inpl = float((win < 0.2).mean())''')
s=s.replace('''                     "class": "inplace" if disp < 0.2 else "displacement",''',
'''                     "median_win45_disp": round(float(np.median(win)), 3),
                     "frac_win45_disp_ge_02": round(frac_win_disp, 2),
                     "frac_win45_disp_lt_02": round(frac_win_inpl, 2),
                     "class_full": "inplace" if disp < 0.2 else "displacement",
                     "class_win": ("displacement" if frac_win_disp >= 0.5 else "inplace"),''')
s=s.replace('''    cls = {"inplace": [r for r in rows if r["class"] == "inplace"],
           "displacement": [r for r in rows if r["class"] == "displacement"]}''',
'''    cls = {"inplace_win": [r for r in rows if r["class_win"] == "inplace"],
           "displacement_win": [r for r in rows if r["class_win"] == "displacement"]}''')
s=s.replace('''           "counts": {k: len(v) for k, v in cls.items()},''','''           "counts": {k: len(v) for k, v in cls.items()},
           "counts_full_clip": {"inplace": sum(1 for r in rows if r["class_full"] == "inplace"),
                                "displacement": sum(1 for r in rows if r["class_full"] == "displacement")},''')
s=s.replace('''            print("   %-11s %-58s disp %6.2f  v %5.2f  T %4d  margin>0 %.2f ncon2 %.2f ft %.3f" % (
                x["dataset"], x["clip_id"][-58:], x["ref_disp"], x["speed_mean"], x["T"],
                x["frac_margin_pos"], x["frac_ncon2"], x["foot_p95"]))''',
'''            print("   %-11s %-52s full %6.2f  medWin %5.2f  fracWin>=.2 %.2f  v %5.2f T %4d" % (
                x["dataset"], x["clip_id"][-52:], x["ref_disp"], x["median_win45_disp"],
                x["frac_win45_disp_ge_02"], x["speed_mean"], x["T"]))''')
open(p,"w",encoding="utf-8").write(s); print("window stats added")
