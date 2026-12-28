"""diag_recovery_fail.py — приказ (14): почему recovery_rate 0% на 400k.

Меряем на recovery_run_ck401k:
  - post-push survival (кадры от толчка до term), peak tilt, время до term;
  - был ли tilt хоть раз убывающим после пика (сработал ли r_recover);
  - вклады: сумма r_recover vs tilt_pen vs r_com за эпизод;
  - окно 25→35° (сколько кадров).
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import ppo_vel_shape as P

P.W_VEL = 1.0; P.W_UP = 0.6; P.W_GAIT = 1.0; P.W_LIFT = 1.5; P.W_DS = 0.4; P.W_SHUF = 0.25; P.W_COM = 0.5; P.W_ALIVE = 0.5
P.GAIT_MODE = 'phase'; P.PHASE_T = 1.0; P.V_TARGET = 0.3; P.LIFT_TARGET = 0.05; P.LIFT_SIGMA = 0.025; P.EP_CAP = 450
P.COM_MODE = 'onesided'; P.VEL_PROG = True; P.W_PROG = 0.4; P.W_LOCK = 0.6; P.W_YAW_RATE = 0.15; P.W_STALL = 0.25
P.W_SLIDE = 0.8; P.SLIDE_VTH = 0.2; P.SOFT_TERM = True; P.PUSH_ON = True; P.W_REC = 0.4
P.TILT_PEN = 20.0; P.TILT_PEN_W = 2.0
from track_env import RoxyTrackEnv
from bc_train_fast import Policy

BC = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'


def load(path):
    ck = torch.load(os.path.join(BC, path), weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    pol.eval(); return pol


def run(env, rows, pol, seed, n_ep=6):
    outs = []
    for ep in range(n_ep):
        roll = P.ShapedRoll(env, rows, np.random.default_rng(seed + ep)); ob = roll.reset(rows)
        tilts = []; rrec = []; tpen = []; alive = []
        n = 0; push_at = None
        while True:
            with torch.no_grad():
                a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
            ob, rew, term, trunc, info = roll.step(np.clip(a, env.lo, env.hi)); n += 1
            tilts.append(float(info['tilt'])); rrec.append(float(info['r_recover'])); alive.append(float(info['alive']))
            tpen.append(-P.TILT_PEN_W * max(0.0, float(info['tilt']) - P.TILT_PEN))
            if push_at is None and roll.cur_push is not None:
                push_at = n
            if term or trunc: break
        # post-push analysis
        if push_at is not None:
            post = tilts[push_at:]
            peak = max(post); peak_i = int(np.argmax(post))
            # did tilt ever go down after the peak? (recovery attempts)
            dec = post[peak_i:] if peak_i < len(post) else []
            n_dec = sum(1 for i in range(1, len(dec)) if dec[i] < dec[i-1] - 0.2)
            outs.append(dict(ep=ep, surv=round(n / 30, 2), push_at_frame=push_at, post_push_frames=len(post),
                             peak=round(peak, 1), t_to_term_after_push=round(len(post) / 30, 2),
                             decreasing_frames_after_peak=n_dec,
                             sum_r_recover=round(sum(rrec[push_at:]), 3),
                             sum_tilt_pen=round(sum(tpen[push_at:]), 2),
                             n_frames_tilt_25_35=sum(1 for t in post if 25 <= t < 35)))
        else:
            outs.append(dict(ep=ep, surv=round(n / 30, 2), push_at_frame=None))
    return outs


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    rows = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, 'stand_work_clip_15s.npz'), 'dataset': 'SOMA'}]
    res = {}
    for name, path in (('recovery_401k', 'recovery_run_ck401k.pt'), ('stage2e_base', 'ppo_vel_shape_2e_ck200k.pt')):
        pol = load(path); o = run(env, rows, pol, 0)
        res[name] = o
        print('==', name)
        for d in o:
            print('  ', d)
        pp = [d['post_push_frames'] for d in o if d.get('post_push_frames')]
        if pp: print('   post-push frames median %.1f  (%.2f s)' % (float(np.median(pp)), float(np.median(pp)) / 30))
        print('   sum_r_recover mean %.4f | sum_tilt_pen mean %.2f' % (
            float(np.mean([d.get('sum_r_recover', 0) for d in o])), float(np.mean([d.get('sum_tilt_pen', 0) for d in o]))))
    json.dump(res, open(os.path.join(BC, 'diag_recovery_fail.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
