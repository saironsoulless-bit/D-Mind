p="ppo_ramp.py"
s=open(p,encoding="utf-8").read()
# адаптивный вес: отдельный множитель к pose
s=s.replace('''        w = self.w
        rew = (w["pose"] * c["r_pose"]''','''        w = self.w
        if getattr(self, "adaptive", False):
            _mg = env.ref_margin(t)
            _tau = self.tau; _wmin = self.w_min; _wmax = self.w_max
            _f = float(np.clip((_mg + _tau) / _tau, 0.0, 1.0))     # 0 при margin<=-tau, 1 при margin>=0
            _wt = _wmin + (_wmax - _wmin) * _f
        else:
            _wt = w["pose"]
        rew = (_wt * c["r_pose"]''')
s=s.replace('''        # ET: только падение/наклон/высота (link-distance не режем — трекинг ещё слабый)''',
'''        # ET: только падение/наклон/высота (link-distance не режем — трекинг ещё слабый)''')
s=s.replace('''        self.ep_lens = []; self.nc_p = []; self.nc_r = []''','''        self.ep_lens = []; self.nc_p = []; self.nc_r = []
        self.adaptive = False; self.tau = 0.10; self.w_min = 0.25; self.w_max = 0.65''')
# args
s=s.replace('ap.add_argument("--reflex_scale", type=float, default=0.3)',
'''ap.add_argument("--reflex_scale", type=float, default=0.3)
    ap.add_argument("--adaptive", type=int, default=1)
    ap.add_argument("--tau", type=float, default=0.10)
    ap.add_argument("--w_min", type=float, default=0.25)
    ap.add_argument("--w_max", type=float, default=0.65)''')
s=s.replace('''    roll = Roll(env, rows, rng)
    roll.start()''','''    roll = Roll(env, rows, rng)
    roll.adaptive = bool(args.adaptive)
    roll.tau = args.tau; roll.w_min = args.w_min; roll.w_max = args.w_max
    roll.start()''')
# лог w_track
s=s.replace('''               "rs_mean": float(rs["m"]), "rs_std": float(rs["v"])}''','''               "rs_mean": float(rs["m"]), "rs_std": float(rs["v"]),
               "w_track_mean": float(roll._wt_mean) if hasattr(roll, "_wt_mean") else None}''')
s=s.replace('''        self.nc_p.append(nc_p); self.nc_r.append(nc_r)''','''        self.nc_p.append(nc_p); self.nc_r.append(nc_r)
        self._wt_list.append(float(_wt) if getattr(self, "adaptive", False) else float(self.w["pose"]))''')
s=s.replace('''        self.ep_lens = []; self.nc_p = []; self.nc_r = []
        self.adaptive''','''        self.ep_lens = []; self.nc_p = []; self.nc_r = []; self._wt_list = []
        self.adaptive''')
s=s.replace('''        if it % 5 == 0:
            print("it %3d step %7d rew %.3f kl %.4f lr %.1e surv %.2f s | ncon %.2f/%.2f flight %.0f%% | pose %.2f anchor %.2f contact %.2f t %.0fs" % (''',
'''        roll._wt_mean = float(np.mean(roll._wt_list)) if roll._wt_list else None
        roll._wt_list.clear()
        if it % 5 == 0:
            print("it %3d step %7d rew %.3f kl %.4f lr %.1e surv %.2f s | ncon %.2f/%.2f flight %.0f%% | w_track %.2f anchor %.2f contact %.2f t %.0fs" % (
                it, gstep, rec["rew"], mkl, args.lr, rec["surv_s"] or -1,
                rec["ncon_pol"] or -1, rec["ncon_ref"] or -1, 100 * (rec["flight"] or 0),
                (rec.get("w_track_mean") or 0), roll.w["anchor"], roll.w["contact"], time.time() - t0), flush=True)
        if it % 5 == 0 and False:
            print("old it %3d step %7d rew %.3f kl %.4f lr %.1e surv %.2f s | ncon %.2f/%.2f flight %.0f%% | pose %.2f anchor %.2f contact %.2f t %.0fs" % (''')
open(p,"w",encoding="utf-8").write(s); print("adaptive weight wired")
