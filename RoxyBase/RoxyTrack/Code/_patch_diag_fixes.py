p=r"reward_dm.py"
s=open(p,encoding="utf-8").read()
s=s.replace("W_ALIVE = 0.02","W_ALIVE = 0.08").replace("W_TILT = 0.05","W_TILT = 0.12")
open(p,"w",encoding="utf-8").write(s)
q=r"ppo_track2.py"
t=open(q,encoding="utf-8-sig").read()
# CoM root-relative
t=t.replace('''        com = env.d.subtree_com[1]; rcom = env.ref_state(t)[0].mean(0)''',
'''        com = env.d.subtree_com[1]; rcom = env.ref_state(t)[0].mean(0)
        # CoM в root-relative (иначе терм вырождается: измеряет дрейф рута, а не баланс)
        com_rel = (com - env.d.qpos[0:3]) - (rcom - rp1)''')
t=t.replace('''com_err=com - rcom''','''com_err=com_rel''')
# ET-куррикулум: tilt 1.0->0.8, h 0.50->0.60, link 0.7->0.5 за первые 200k
t=t.replace('''        if args.et_curriculum:
            _soft = 200000 <= gstep < 600000
            roll.link_thr = args.et_link_hi if _soft else args.et_link_lo
            roll.h_thr = 0.45 if _soft else 0.60
            roll.tilt_thr = 0.60 if _soft else 0.80
        else:
            roll.link_thr = args.et_link''',
'''        if args.et_curriculum:
            _a = min(1.0, gstep / 200000.0)          # 0..1 за первые 200k
            roll.tilt_thr = 1.0 + (0.80 - 1.0) * _a  # 1.0 -> 0.8 (строже)
            roll.h_thr = 0.50 + (0.60 - 0.50) * _a   # 0.50 -> 0.60 (мягче)
            roll.link_thr = 0.70 + (0.50 - 0.70) * _a
        else:
            roll.link_thr = args.et_link''')
open(q,"w",encoding="utf-8").write(t); print("fixes: CoM root-relative, alive .08, tilt .12, ET curriculum")
