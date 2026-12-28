p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
# constants
s=s.replace("PHASE_TOL = 0.0       # окно допуска у границы фазы (±доля фазы), где допустим both (переход опоры)","PHASE_TOL = 0.0       # окно допуска у границы фазы (±доля фазы), где допустим both (переход опоры)\nW_SLIDE = 0.0         # вес штрафа за скольжение стопы в контакте (приказ 13): −w·max(0, |v_foot_xz|−0.2)\nSLIDE_VTH = 0.2       # порог скорости (м/с), ниже — не штрафуется\nALT_MIN_FRAMES = 5    # фильтр flicker: single-support сегмент короче — не считается сменой опоры")
# reset: prev geom_xpos, sliding segments tracking
s=s.replace("        self.prev_disp = 0.0\n        return self.obs","        self.prev_disp = 0.0\n        self.prev_gpos = None\n        self.seg_label = None; self.seg_len = 0; self.n_alt_filt = 0; self.last_seg_done = None\n        return self.obs")
# in step: compute foot slide speeds after contacts
old="""        lc, rc = foot_contacts(env)
        single = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if lc and not rc: self.lonly += 1
        if rc and not lc: self.ronly += 1
        new_alt = False
        if single is not None:
            if self.last_single is not None and single != self.last_single:
                new_alt = True; self.n_alt += 1
            self.last_single = single"""
new="""        lc, rc = foot_contacts(env)
        single = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if lc and not rc: self.lonly += 1
        if rc and not lc: self.ronly += 1
        new_alt = False
        if single is not None:
            if self.last_single is not None and single != self.last_single:
                new_alt = True; self.n_alt += 1
            self.last_single = single
        # === SLIDE (приказ 13): скорость sole-геом в xz для стопы В КОНТАКТЕ ===
        gpos = env.d.geom_xpos.copy()
        fsL = fsR = 0.0
        if self.prev_gpos is not None:
            for gi in env._sole:
                nm = env.m.geom(gi).name
                dv = np.hypot(gpos[gi][0] - self.prev_gpos[gi][0], gpos[gi][2] - self.prev_gpos[gi][2]) / env.dt_ctrl
                if 'Left' in nm: fsL = max(fsL, dv)
                else: fsR = max(fsR, dv)
        self.prev_gpos = gpos
        slide_v = max(fsL if lc else 0.0, fsR if rc else 0.0)   # скорость стопы, которая в контакте
        r_slide = -(max(0.0, slide_v - SLIDE_VTH))
        # === ALT filtered: считаем смену опоры только если single-support держится > ALT_MIN_FRAMES кадров ===
        if single is not None:
            if single == self.seg_label: self.seg_len += 1
            else:
                if self.seg_label is not None and self.seg_len > ALT_MIN_FRAMES and self.last_seg_done is not None and self.last_seg_done != self.seg_label:
                    self.n_alt_filt += 1
                if self.seg_label is not None: self.last_seg_done = self.seg_label
                self.seg_label = single; self.seg_len = 1
        else:
            if self.seg_label is not None and self.seg_len > ALT_MIN_FRAMES: self.last_seg_done = self.seg_label
            self.seg_label = None; self.seg_len = 0"""
assert old in s; s=s.replace(old,new,1)
# reward add
old2="""               + W_HEAD * r_heading * alive + W_PROG * r_root_prog + W_LOCK * r_lock + W_YAW_RATE * r_yaw_rate
               + W_STALL * r_stall)"""
new2="""               + W_HEAD * r_heading * alive + W_PROG * r_root_prog + W_LOCK * r_lock + W_YAW_RATE * r_yaw_rate
               + W_STALL * r_stall + W_SLIDE * r_slide)"""
assert old2 in s; s=s.replace(old2,new2,1)
# last dict add
s=s.replace("                         r_lock=r_lock, r_yaw_rate=r_yaw_rate, r_stall=r_stall, yaw_rate=yaw_rate)","                         r_lock=r_lock, r_yaw_rate=r_yaw_rate, r_stall=r_stall, yaw_rate=yaw_rate,\n                         r_slide=r_slide, slide_v=slide_v, n_alt_filt=self.n_alt_filt)")
# args
s=s.replace("    ap.add_argument('--phase_tol', type=float, default=0.0)","    ap.add_argument('--phase_tol', type=float, default=0.0)\n    ap.add_argument('--w_slide', type=float, default=0.0)\n    ap.add_argument('--slide_vth', type=float, default=0.2)")
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH")
s=s.replace("    PHASE_TOL = args.phase_tol","    PHASE_TOL = args.phase_tol; W_SLIDE = args.w_slide; SLIDE_VTH = args.slide_vth")
# eval: add slide_mean & alt_filt
s=s.replace("        sv = []; vf = []; tl = []; gc = []; al = []; dist = []; lifts = []; fr = []; nalt = []; cms = []; pcs = []; vps = []; lks = []\n        for e in range(n_ep):\n            ob = roll.reset(rows)\n            vv = []; tt = []; ss = 0; lift = []","        sv = []; vf = []; tl = []; gc = []; al = []; dist = []; lifts = []; fr = []; nalt = []; cms = []; pcs = []; vps = []; lks = []; sls = []; naf = []\n        for e in range(n_ep):\n            ob = roll.reset(rows)\n            vv = []; tt = []; ss = 0; lift = []")
s=s.replace("                if term or trunc: break\n            sv.append(ss / 30.0);","                if term or trunc: break\n            sls.append(float(np.mean(sl_ep)) if sl_ep else 0.0); naf.append(roll.n_alt_filt)\n            sv.append(ss / 30.0);")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('slide patch stage1 ok')
