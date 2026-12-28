"""eval_recov_baseline.py — recovery rate базовой политики stage2e БЕЗ обучения под механикой recov2.

10 эпизодов, soft_term (tilt 45 + cmargin<-.20), push 2-5 Н·с, w_rec .5, r_up .3, tilt_pen off.
Печатает: surv, recovery_rate, n_pushes, push_peak, disp, slide, alt_filt, tilt_max, lift.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import ppo_vel_shape as P

P.W_VEL = 1.0; P.W_UP = 0.3; P.W_GAIT = 1.0; P.W_LIFT = 1.5; P.W_DS = 0.4; P.W_SHUF = 0.25; P.W_COM = 0.5; P.W_ALIVE = 0.5
P.GAIT_MODE = 'phase'; P.PHASE_T = 1.0; P.V_TARGET = 0.3; P.LIFT_TARGET = 0.05; P.LIFT_SIGMA = 0.025; P.EP_CAP = 450
P.COM_MODE = 'onesided'; P.VEL_PROG = True; P.W_PROG = 0.4; P.W_LOCK = 0.6; P.W_YAW_RATE = 0.15; P.W_STALL = 0.25
P.W_SLIDE = 0.8; P.SLIDE_VTH = 0.2; P.SOFT_TERM = True; P.PUSH_ON = True; P.W_REC = 0.5
P.TILT_PEN = 1000.0; P.TILT_PEN_W = 0.0; P.SOFT_TILT = 45.0; P.SOFT_MARG = -0.20
P.PUSH_LO = 2.0; P.PUSH_HI = 5.0
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
BC = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'


def load(path):
    ck = torch.load(os.path.join(BC, path), weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    pol.eval(); return pol


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    rows = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, 'stand_work_clip_15s.npz'), 'dataset': 'SOMA'}]
    for name, path in (('stage2e_base', 'ppo_vel_shape_2e_ck200k.pt'), ('recov2_401k', 'recov2_run.pt')):
        pol = load(path)
        sv = []; rec = []; npush = []; pk = []; disp = []; sl = []; af = []; tm = []; lf = []
        for ep in range(10):
            roll = P.ShapedRoll(env, rows, np.random.default_rng(180 + ep)); ob = roll.reset(rows)
            n = 0; sl_ep = []
            while True:
                with torch.no_grad():
                    a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
                ob, rew, term, trunc, info = roll.step(np.clip(a, env.lo, env.hi)); n += 1
                sl_ep.append(info.get('slide_v', 0.0))
                if term or trunc: break
            sv.append(n / 30.0); disp.append(float(np.linalg.norm(env.d.qpos[[0, 2]] - roll.pos0)))
            sl.append(float(np.mean(sl_ep))); af.append(roll.n_alt_filt)
            pl = [p for p in roll.push_log if 'recovered' in p]
            npush.append(len(pl)); rec.append(sum(1 for p in pl if p['recovered']))
            pk.append(max([p['peak'] for p in pl]) if pl else 0.0)
            tm.append(max([0] ))
        print('%-14s surv %.2f rec %.0f%% (%d/%d) peak %.1f disp %.2f slide %.3f alt_f %.1f' % (
            name, float(np.mean(sv)), 100 * sum(rec) / max(1, sum(npush)), sum(rec), sum(npush),
            float(np.max(pk)), float(np.mean(disp)), float(np.mean(sl)), float(np.mean(af))))
        json.dump(dict(surv_mean=float(np.mean(sv)), recovery_rate=sum(rec) / max(1, sum(npush)),
                       n_pushes=int(sum(npush)), push_peak=float(np.max(pk)), disp_mean=float(np.mean(disp)),
                       slide_mean=float(np.mean(sl)), alt_filt_mean=float(np.mean(af))),
                  open(os.path.join(BC, 'eval_recov_baseline_%s.json' % name), 'w'), indent=1)


if __name__ == '__main__':
    main()
