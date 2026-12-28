p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
# --- constants
s=s.replace("SLIDE_TERM = None     # hard foot-lock: terminate если slide_v > SLIDE_TERM в контакте","SLIDE_TERM = None     # hard foot-lock: terminate если slide_v > SLIDE_TERM в контакте\n# === RECOVERY (приказ 14): мягкая терминация + толчки + potential r_recover ===\nSOFT_TERM = False     # True: term если (tilt>=35 и cmargin<-0.15) или h<0.6 (даём время выправиться 25-35°)\nPUSH_ON = False       # True: случайные толчки 5-15 Н·с на торс, каждые 1-2 с, с первого шага\nPUSH_LO, PUSH_HI = 5.0, 15.0\nW_REC = 0.0           # potential-based: w·(tilt_prev−tilt_curr)/60 (градусы), награда за уменьшение наклона\nMASS_C = 96.74\nSOFT_TILT = 35.0\nSOFT_MARG = -0.15")
# --- reset: prev_tilt, push schedule, push_log
s=s.replace("        self.seg_label = None; self.seg_len = 0; self.n_alt_filt = 0; self.last_seg_done = None\n        return self.obs",
"        self.seg_label = None; self.seg_len = 0; self.n_alt_filt = 0; self.last_seg_done = None\n        self.prev_tilt = float(env.model_state()[2])\n        self.cur_push = None; self.push_log = []\n        self.push_at = (float(rng.uniform(0.8, 1.4)) * 30.0) if PUSH_ON else None\n        return self.obs")
# --- push application at beginning of step
old="""    def step(self, a):
        env = self.env
        env.step(np.clip(a, env.lo, env.hi)); self.steps += 1"""
new="""    def step(self, a):
        env = self.env
        if PUSH_ON and self.push_at is not None and self.steps >= self.push_at:
            J = float(self.rng.uniform(PUSH_LO, PUSH_HI)); az = float(self.rng.uniform(0.0, 2.0 * np.pi))
            env.d.qvel[0] += J * np.cos(az) / MASS_C; env.d.qvel[2] += J * np.sin(az) / MASS_C
            self.cur_push = dict(t=round(self.steps / 30.0, 2), amp=round(J, 2), az=round(float(np.degrees(az)), 0),
                                 tilt_before=round(self.prev_tilt, 1), peak=round(self.prev_tilt, 1), t0=self.steps)
            self.push_at = self.steps + float(self.rng.uniform(1.0, 2.0)) * 30.0
        env.step(np.clip(a, env.lo, env.hi)); self.steps += 1"""
assert old in s; s=s.replace(old,new,1)
# --- alive under soft term, r_recover
old2="""        alive = 1.0 if (h >= ET_H and tilt < TILT_TERM) else 0.0"""
new2="""        alive = 1.0 if (h >= ET_H and (tilt < TILT_TERM or SOFT_TERM)) else 0.0
        r_recover = W_REC * (self.prev_tilt - float(tilt)) / 60.0 if W_REC != 0.0 else 0.0"""
assert old2 in s; s=s.replace(old2,new2,1)
# --- reward add r_recover
s=s.replace("               + W_STALL * r_stall + W_SLIDE * r_slide)","               + W_STALL * r_stall + W_SLIDE * r_slide + r_recover)")
# --- termination
old3="""        term = (h < ET_H) or (tilt >= TILT_TERM) or hard_phase_fail or statue_fail"""
new3="""        if SOFT_TERM:
            # мягкая терминация (приказ 14): обрываем только при реальном падении
            term = (h < ET_H) or (tilt >= SOFT_TILT and (not np.isfinite(cmargin) or cmargin < SOFT_MARG)) or hard_phase_fail or statue_fail
        else:
            term = (h < ET_H) or (tilt >= TILT_TERM) or hard_phase_fail or statue_fail"""
assert old3 in s; s=s.replace(old3,new3,1)
# --- push outcome bookkeeping + prev_tilt update, insert after trunc line
old4="""        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= EP_CAP)
        self.obs = env.obs().astype(np.float32)"""
new4="""        trunc = (not term) and (env.frame >= env.T - 1 or self.steps >= EP_CAP)
        if self.cur_push is not None:
            cp = self.cur_push
            if float(tilt) > cp['peak']: cp['peak'] = round(float(tilt), 1)
            if self.steps - cp['t0'] >= 60:
                cp['recovered'] = bool((not term) and float(tilt) < 25.0 and h >= ET_H); cp['tilt_after'] = round(float(tilt), 1)
                self.push_log.append(cp); self.cur_push = None
            elif term:
                cp['recovered'] = False; cp['tilt_after'] = round(float(tilt), 1); self.push_log.append(cp); self.cur_push = None
        self.prev_tilt = float(tilt)
        self.obs = env.obs().astype(np.float32)"""
assert old4 in s; s=s.replace(old4,new4,1)
# --- last dict add fields
s=s.replace("                         r_slide=r_slide, slide_v=slide_v, n_alt_filt=self.n_alt_filt)","                         r_slide=r_slide, slide_v=slide_v, n_alt_filt=self.n_alt_filt, r_recover=r_recover,\n                         push=(self.cur_push['amp'] if self.cur_push is not None else 0.0))")
# --- args
s=s.replace("    ap.add_argument('--slide_term', type=float, default=-1.0)","    ap.add_argument('--slide_term', type=float, default=-1.0)\n    ap.add_argument('--soft_term', type=int, default=0)\n    ap.add_argument('--push', type=int, default=0)\n    ap.add_argument('--w_rec', type=float, default=0.0)")
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH, SLIDE_TERM","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T, V_TARGET, TERM_MARGIN, W_HEAD, VEL_PROG, W_PROG, W_LOCK, W_YAW_RATE, W_STALL, HARD_PHASE, HARD_STATUE, PHASE_TOL, W_SLIDE, SLIDE_VTH, SLIDE_TERM, SOFT_TERM, PUSH_ON, W_REC")
s=s.replace("    W_SLIDE = args.w_slide; SLIDE_VTH = args.slide_vth; SLIDE_TERM = None if args.slide_term < 0 else args.slide_term","    W_SLIDE = args.w_slide; SLIDE_VTH = args.slide_vth; SLIDE_TERM = None if args.slide_term < 0 else args.slide_term\n    SOFT_TERM = bool(args.soft_term); PUSH_ON = bool(args.push); W_REC = args.w_rec")
open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('recovery core patched')
