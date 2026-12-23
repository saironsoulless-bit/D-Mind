p=r"ppo_track2.py"
s=open(p,encoding="utf-8-sig").read()
# арг масштаба рефлексов
s=s.replace('ap.add_argument("--et_curriculum", type=int, default=0)   # 1 = 0.7 на 200k-400k, потом 0.5',
'ap.add_argument("--et_curriculum", type=int, default=0)\n    ap.add_argument("--reflex_scale", type=float, default=0.0)   # 0.30 = sweet spot')
# включение рефлексов после создания env
s=s.replace('''    env = RoxyTrackEnv()
    bad = bad_clip_ids()''','''    env = RoxyTrackEnv()
    if args.reflex_scale > 0:
        _r = env.ensure_reflex(True, True)
        _r.spring *= args.reflex_scale; _r.damper *= args.reflex_scale; _r.vest_k *= args.reflex_scale
        print("reflexes ON, scale %.2f (k_ref eff %.4f)" % (args.reflex_scale, args.reflex_scale * 0.08), flush=True)
    else:
        env.ensure_reflex(False, False)
    bad = bad_clip_ids()''')
# метрики контакта в Roll.step
s=s.replace('''        rew = RDM.total(c)''','''        rew = RDM.total(c)
        _nc_p = env.policy_ncon(); _nc_r = env.ref_ncon(t)
        self.nc_p.append(_nc_p); self.nc_r.append(_nc_r)''')
s=s.replace('''        self.stable_frames = None''','''        self.stable_frames = None
        self.nc_p = []; self.nc_r = []''')
s=s.replace('''        env._cache.clear(); env.set_clip(r["npz"]); self.stable_frames = None''',
'''        env._cache.clear(); env.set_clip(r["npz"]); self.stable_frames = None
        self.nc_p = []; self.nc_r = []''')
# лог
s=s.replace('''               "early_stops": es_hits,''','''               "early_stops": es_hits,
               "ncon_pol": float(np.mean(roll.nc_p)) if roll.nc_p else None,
               "ncon_ref": float(np.mean(roll.nc_r)) if roll.nc_r else None,
               "flight_pol": float(np.mean(np.array(roll.nc_p) == 0)) if roll.nc_p else None,
               "flight_ref": float(np.mean(np.array(roll.nc_r) == 0)) if roll.nc_r else None,''')
# печать метрик контакта
s=s.replace('''        if it % 5 == 0:
            print("it %3d step %6d rew %.4f±%.3f kl %.4f clip %.3f ent %.1f vl %.3f lr %.1e surv %.1f t %.0fs" % (''',
'''        if it % 5 == 0:
            print("  ncon pol %.2f ref %.2f | flight pol %.0f%% ref %.0f%%" % (
                rec["ncon_pol"] or -1, rec["ncon_ref"] or -1, 100 * (rec["flight_pol"] or 0), 100 * (rec["flight_ref"] or 0)), flush=True)
            print("it %3d step %6d rew %.4f±%.3f kl %.4f clip %.3f ent %.1f vl %.3f lr %.1e surv %.1f t %.0fs" % (''')
open(p,"w",encoding="utf-8").write(s); print("reflex scale + contact metrics wired")
