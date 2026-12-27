p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
# constants
s=s.replace("W_COM = 0.0\nCOM_TARGET, COM_SIGMA = 0.02, 0.03","W_COM = 0.0\nCOM_TARGET, COM_SIGMA = 0.02, 0.03\nGAIT_MODE = 'single'   # 'single' (старый r_gait) | 'phase' (расписание по фазе T)\nPHASE_T = 1.0          # с, период расписания\nW_SCHED = 0.0          # вес r_gait_schedule в phase-режиме\nSCHED_MISMATCH = -0.5  # r при несовпадении контакта с фазой")
# step: insert phase computation before r_gait and gate old r_gait when phase mode
old="""        r_gait = 1.0 if single is not None else 0.0          # непрерывный: доля шаговых кадров
        r_lift = float(np.exp(-((foot_h - LIFT_TARGET) / LIFT_SIGMA) ** 2))"""
new="""        # === phase-based gait schedule (приказ 10): T=1 c, первая половина — опора L (R поднята), вторая — опора R ===
        ph = (self.steps / 30.0) % PHASE_T / PHASE_T
        phase_L = ph < 0.5
        match = (single == ('L' if phase_L else 'R'))
        r_gait_sched = 1.0 if match else SCHED_MISMATCH
        phase_corr = float(match)
        r_gait = (1.0 if single is not None else 0.0) if GAIT_MODE == 'single' else r_gait_sched
        r_lift = float(np.exp(-((foot_h - LIFT_TARGET) / LIFT_SIGMA) ** 2))"""
assert old in s; s=s.replace(old,new,1)
# reward weights: in phase mode use W_GAIT * r_gait_sched with W_GAIT = 1.0 (caller passes --w_gait 1.0); also add r_gait_sched into last
s=s.replace("                         gait_cycle=bool(self.lonly >= 2 and self.ronly >= 2), both=both, lc=lc, rc=rc)","                         gait_cycle=bool(self.lonly >= 2 and self.ronly >= 2), both=both, lc=lc, rc=rc,\n                         phase=ph, phase_L=phase_L, r_gait_sched=r_gait_sched, phase_corr=phase_corr)")
# args
s=s.replace("    ap.add_argument('--com_mode', default='exp')","    ap.add_argument('--com_mode', default='exp')\n    ap.add_argument('--gait_mode', default='single')\n    ap.add_argument('--phase_T', type=float, default=1.0)")
s=s.replace("    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE","    global W_UP, W_GAIT, W_LIFT, W_DS, W_VEL, W_SHUF, LIFT_TARGET, LIFT_SIGMA, W_COM, EP_CAP, COM_MODE, GAIT_MODE, PHASE_T")
s=s.replace("    W_COM = args.w_com; EP_CAP = args.ep_cap; COM_MODE = args.com_mode","    W_COM = args.w_com; EP_CAP = args.ep_cap; COM_MODE = args.com_mode; GAIT_MODE = args.gait_mode; PHASE_T = args.phase_T")
# eval: collect phase_corr, r_gait_sched
s=s.replace("                vv.append(info['vfwd']); tt.append(info['tilt']); lift.append(info['foot_h']); cms.append(info.get('cmargin', 0.0)); ss += 1","                vv.append(info['vfwd']); tt.append(info['tilt']); lift.append(info['foot_h']); cms.append(info.get('cmargin', 0.0)); ss += 1\n                pcs.append(info.get('phase_corr', 0.0))")
s=s.replace("        sv = []; vf = []; tl = []; gc = []; al = []; dist = []; lifts = []; fr = []; nalt = []; cms = []","        sv = []; vf = []; tl = []; gc = []; al = []; dist = []; lifts = []; fr = []; nalt = []; cms = []; pcs = []")
s=s.replace("                    cmargin_mean=round(float(np.mean(cms)) if cms else 0.0, 4),","                    cmargin_mean=round(float(np.mean(cms)) if cms else 0.0, 4), phase_corr=round(float(np.mean(pcs)) if pcs else 0.0, 3),")
# logs: add phase_corr
s=s.replace("                   cmargin=float(np.mean([x.get('cmargin', 0.0) for x in INF])), r_com=float(np.mean([x.get('r_com', 0.0) for x in INF])))","                   cmargin=float(np.mean([x.get('cmargin', 0.0) for x in INF])), r_com=float(np.mean([x.get('r_com', 0.0) for x in INF])),\n                   phase_corr=float(np.mean([x.get('phase_corr', 0.0) for x in INF])))")
# print header
s=s.replace("    print('SHAPED PPO: obs %d | W_VEL %.2f W_UP %.2f W_ALIVE %.2f W_GAIT %.2f W_LIFT %.2f W_DS %.2f | tilt_term %.0f | clip %s' % (","    print('SHAPED PPO: obs %d | W_VEL %.2f W_UP %.2f W_ALIVE %.2f W_GAIT %.2f W_LIFT %.2f W_DS %.2f | tilt_term %.0f | clip %s | gait_mode %s T %.2f w_com %.2f com_mode %s' % (")
s=s.replace("        OBS_DIM, W_VEL, W_UP, W_ALIVE, W_GAIT, W_LIFT, W_DS, TILT_TERM, args.clip_mode), flush=True)","        OBS_DIM, W_VEL, W_UP, W_ALIVE, W_GAIT, W_LIFT, W_DS, TILT_TERM, args.clip_mode, GAIT_MODE, PHASE_T, W_COM, COM_MODE), flush=True)")
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('phase schedule patched')
