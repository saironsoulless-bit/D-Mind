"""gate_tune.py — тюнинг velocity gate (приказ 12-25 п.3): thr=.2/.4, плавный ramp по скорости.

g = clip(|ref_v_xz| / thr, 0, 1)  (линейный ramp 0..thr, затем 1)  — базовая форма
варианты плавности: smoothstep g^2*(3-2g), sqrt(g), tanh.
action = g·BC(obs) + (1-g)·q_rest_work.
Оценка: idle (n_ep=30) + walk (21 клип × 20 эп.), быстрая; лучшие потом подтверждаются полным 50.
"""
import sys, json, os, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy, eval_set, eval_stand_work
import eval_idle as EID

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC = os.path.join(ROOT, 'Data', 'bc')
env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
qw = np.load(os.path.join(BC, 'q_rest_work.npy')).astype(np.float32)
bc, _ = load_policy(os.path.join(BC, 'bc_policy.pt'))
cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']


class Gate:
    def __init__(self, pol, thr, shape='linear'):
        self.pol = pol; self.thr = thr; self.shape = shape

    def __call__(self, x):
        with torch.no_grad():
            o = x.numpy()[0]; v = o[209:212]; sp = float(np.linalg.norm(v[[0, 2]]))
            g = float(np.clip(sp / self.thr, 0.0, 1.0))
            if self.shape == 'smooth': g = g * g * (3 - 2 * g)
            elif self.shape == 'sqrt': g = g ** 0.5
            elif self.shape == 'tanh': g = float(np.tanh(sp / self.thr))
            a = self.pol(x)
            return g * a + (1.0 - g) * torch.as_tensor(qw)[None]


def ev(pol, name, n_ep_w=20, n_ep_i=30):
    idle = EID.eval_idle(env, pol, n_ep=n_ep_i)
    evw = eval_set(env, pol, cands, n_ep=n_ep_w); s = evw['summary']
    st = eval_stand_work(env, pol, n_ep=50)
    row = dict(name=name, thr=getattr(pol, 'thr', None), shape=getattr(pol, 'shape', None),
               idle_mpjpe=idle['mpjpe_mean'], idle_ok=idle['idle_track_ok'], idle_surv=idle['surv_mean'], idle_ncon=idle['ncon_mean'],
               WALKING=s['walking_survival'], gait=s['gait_cycle_frac'], surv=s['surv_mean'], mpjpe=s['mpjpe_mean'],
               flight=s['flight_mean'], frozen=s['frozen_episodes'], stand=st['surv_mean'], stand_frac=st['frac_ge_4s'])
    print('%-22s | idle mpjpe %.3f ok %.2f ncon %.2f | WALKING %.3f gait %.3f surv %.2f mpjpe %.3f flight %.3f frozen %d | STAND %.2f' % (
        name, row['idle_mpjpe'], row['idle_ok'], row['idle_ncon'], row['WALKING'], row['gait'], row['surv'], row['mpjpe'],
        row['flight'], row['frozen'], row['stand']), flush=True)
    return row


if __name__ == '__main__':
    rows = []
    # общий walk-комплект: 21×20 (быстрее), idle 30
    for thr in (0.2, 0.25, 0.3, 0.35, 0.4, 0.5):
        rows.append(ev(Gate(bc, thr, 'linear'), 'linear thr=%.2f' % thr))
    for thr in (0.2, 0.3, 0.4):
        rows.append(ev(Gate(bc, thr, 'smooth'), 'smooth thr=%.2f' % thr))
    rows.append(ev(Gate(bc, 0.3, 'sqrt'), 'sqrt thr=0.30'))
    rows.append(ev(Gate(bc, 0.3, 'tanh'), 'tanh thr=0.30'))
    # base distill-политика как источник walk (сравнение учителя)
    dist, _ = load_policy(os.path.join(BC, 'distill_policy.pt'))
    for thr in (0.2, 0.3, 0.4):
        rows.append(ev(Gate(dist, thr, 'linear'), 'distill linear thr=%.2f' % thr))
    json.dump(rows, open(os.path.join(BC, 'gate_tune.json'), 'w'), indent=1)
    best = sorted([r for r in rows if r['frozen'] == 0 and r['idle_mpjpe'] <= 0.02 and r['idle_ok'] >= 0.85], key=lambda r: -r['WALKING'])
    print('\nBEST (frozen 0, idle ok):')
    for b in best[:8]:
        print('  %-22s WALKING %.3f idle %.3f gait %.3f surv %.2f' % (b['name'], b['WALKING'], b['idle_mpjpe'], b['gait'], b['surv']))
