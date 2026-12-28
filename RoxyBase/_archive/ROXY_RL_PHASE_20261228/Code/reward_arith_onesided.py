"""reward_arith_onesided.py — приказ (11) п.2: арифметическая проверка «стояние < ходьба» ДО PPO.

Для политик: phase-final (3a, стоит 14.97 с), 3a ck501k (ходит 2.77 с), 3a ck700k (4.23 с), stage2e ck200k (эталон первых шагов).
Считаем средний reward за эпизод в двух режимах: COM_MODE='pen' (bilateral, старый) и 'onesided' (−max(0,−margin)/scale).
Dump разложения по термам (weighted) для standing vs walking.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import ppo_vel_shape as P
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from bc_train_fast import Policy

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
# общие веса для phase-based 3a
P.W_VEL = 1.0; P.W_UP = 0.6; P.W_GAIT = 1.0; P.W_LIFT = 1.5; P.W_DS = 0.4; P.W_SHUF = 0.25; P.W_COM = 0.5
P.GAIT_MODE = 'phase'; P.PHASE_T = 1.0; P.V_TARGET = 0.3; P.LIFT_TARGET = 0.05; P.LIFT_SIGMA = 0.025
P.EP_CAP = 450; P.W_ALIVE = 0.5
TERMS = ('r_vel', 'r_up', 'r_gait', 'r_lift', 'r_ds', 'r_shuf', 'r_com')


def load(ckf):
    ck = torch.load(os.path.join(BC, ckf), weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if k != 'log_std'}, strict=False)
    pol.eval(); return pol


def run(env, pol, mode):
    P.COM_MODE = mode
    rows = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, 'stand_work_clip_15s.npz'), 'dataset': 'SOMA'}]
    roll = P.ShapedRoll(env, rows, np.random.default_rng(0))
    ob = roll.reset(rows)
    acc = {k: 0.0 for k in TERMS}; alive = 0.0; tot = 0.0; n = 0; vf = []
    for k in range(450):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, rew, term, trunc, info = roll.step(np.clip(a, env.lo, env.hi)); n += 1; tot += rew
        for kk in acc: acc[kk] += info[kk]
        alive += info['alive']; vf.append(info['vfwd'])
        if term or trunc: break
    w = {'r_vel': P.W_VEL, 'r_up': P.W_UP, 'r_gait': P.W_GAIT, 'r_lift': P.W_LIFT, 'r_ds': P.W_DS,
         'r_shuf': P.W_SHUF, 'r_com': P.W_COM}
    weighted = {k: round(w[k] * acc[k] / n, 4) for k in TERMS}
    return dict(surv=round(n / 30.0, 2), vfwd=round(float(np.mean(vf)), 3), rew=round(tot / n, 4),
                alive=round(alive / n, 3), terms=weighted)


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    res = {}
    for ckf in ('ppo_vel_shape_3a.pt', 'ppo_vel_shape_3a_ck501k.pt', 'ppo_vel_shape_3a_ck700k.pt',
                'ppo_vel_shape_2e_ck200k.pt', 'ppo_vel_shape_3a_ck401k.pt'):
        pol = load(ckf)
        for mode in ('pen', 'onesided'):
            o = run(env, pol, mode); res.setdefault(ckf, {})[mode] = o
            print('%-30s %-9s surv %5.2f vfwd %+.3f rew %.4f | %s' % (ckf, mode, o['surv'], o['vfwd'], o['rew'],
                  ' '.join('%s %+.3f' % (k, v) for k, v in o['terms'].items())), flush=True)
    json.dump(res, open(os.path.join(BC, 'reward_arith_onesided.json'), 'w'), indent=1)
    print('\n--- VERDICT ---')
    st = res['ppo_vel_shape_3a.pt']; wl = res['ppo_vel_shape_2e_ck200k.pt']
    print('standing (phase-final): pen %.4f -> onesided %.4f' % (st['pen']['rew'], st['onesided']['rew']))
    print('walking  (stage2e):     pen %.4f -> onesided %.4f' % (wl['pen']['rew'], wl['onesided']['rew']))
    print('walking beats standing after fix:', wl['onesided']['rew'] > st['onesided']['rew'])


if __name__ == '__main__':
    main()
