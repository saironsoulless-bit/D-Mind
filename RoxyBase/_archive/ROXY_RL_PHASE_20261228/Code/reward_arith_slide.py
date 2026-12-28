"""reward_arith_slide.py — приказ (13): арифметика reward с r_slide до PPO.

Reward 3g/3j + r_slide = −w·max(0, slide_v − 0.2), w = 0.8.
Сравниваем stage2e (настоящие шаги, slide .045), 3a final (стояние), 3j (slide .95), 3d ck301k.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import ppo_vel_shape as P

P.W_VEL = 1.0; P.W_UP = 0.6; P.W_GAIT = 1.0; P.W_LIFT = 1.5; P.W_DS = 0.4; P.W_SHUF = 0.25; P.W_COM = 0.5; P.W_ALIVE = 0.5
P.GAIT_MODE = 'phase'; P.PHASE_T = 1.0; P.V_TARGET = 0.3; P.LIFT_TARGET = 0.05; P.LIFT_SIGMA = 0.025; P.EP_CAP = 450
P.COM_MODE = 'onesided'; P.HEAD = 0.0; P.W_PROG = 0.4; P.W_LOCK = 0.6; P.W_YAW_RATE = 0.15; P.W_STALL = 0.25
P.W_SLIDE = 0.8; P.SLIDE_VTH = 0.2
TERMS = ('r_vel', 'r_up', 'r_gait', 'r_lift', 'r_ds', 'r_shuf', 'r_com', 'r_root_prog', 'r_lock', 'r_yaw_rate', 'r_stall', 'r_slide')


def load(ckf):
    from bc_train_fast import Policy
    ck = torch.load(os.path.join(P.BC, ckf), weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    pol.eval(); return pol


def main():
    from track_env import RoxyTrackEnv
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    rows = [{'clip_id': 'stand_work', 'npz': os.path.join(P.BC, 'stand_work_clip_15s.npz'), 'dataset': 'SOMA'}]
    res = {}
    for ckf in ('ppo_vel_shape_2e_ck200k.pt', 'ppo_vel_shape_3a.pt', 'ppo_vel_shape_3j.pt', 'ppo_vel_shape_3d_ck301k.pt', 'ppo_vel_shape_3j_ck301k.pt'):
        pol = load(ckf)
        roll = P.ShapedRoll(env, rows, np.random.default_rng(0)); ob = roll.reset(rows)
        acc = {k: 0.0 for k in TERMS}; tot = 0.0; n = 0; sv = []
        for k in range(450):
            with torch.no_grad():
                a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
            ob, rew, term, trunc, info = roll.step(np.clip(a, env.lo, env.hi)); n += 1; tot += rew
            for kk in acc: acc[kk] += info.get(kk, 0.0)
            sv.append(info.get('slide_v', 0.0))
            if term or trunc: break
        w = {'r_vel': P.W_VEL, 'r_up': P.W_UP, 'r_gait': P.W_GAIT, 'r_lift': P.W_LIFT, 'r_ds': P.W_DS, 'r_shuf': P.W_SHUF,
             'r_com': P.W_COM, 'r_root_prog': P.W_PROG, 'r_lock': P.W_LOCK, 'r_yaw_rate': P.W_YAW_RATE, 'r_stall': P.W_STALL,
             'r_slide': P.W_SLIDE}
        o = dict(surv=round(n / 30.0, 2), slide_mean=round(float(np.mean(sv)), 3), rew=round(tot / n, 4),
                 terms={k: round(w[k] * acc[k] / n, 3) for k in TERMS})
        res[ckf] = o
        print('%-30s surv %5.2f slide %.3f rew %.4f | %s' % (ckf, o['surv'], o['slide_mean'], o['rew'],
              ' '.join('%s %+.3f' % (k, v) for k, v in o['terms'].items())), flush=True)
    json.dump(res, open(os.path.join(P.BC, 'reward_arith_slide.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
