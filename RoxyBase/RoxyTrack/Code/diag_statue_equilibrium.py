"""diag_statue_equilibrium.py — «статуя без транзиента»: старт из установившегося состояния.

Идея: на статичном референсе (stand_work_clip_15s = A073 f0 ×450) политика после затухания
стоит неподвижно (per-sec std → .001). Транзиент в начале — потому что reset(frame=0) ставит
тело в позу референса с qvel=0 и граундингом (root h 0.8852) — это НЕ равновесие.

Берём финальное состояние после 15 с прогона (равновесие) и стартуем оттуда: если политика
действительно «статуя», сразу будет неподвижно, без затухающих колебаний.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz')


def pitch(env):
    h = env.d.xpos[env._bids[0]]; c = env.d.xpos[env._bids[2]]; v = c - h
    return float(np.degrees(np.arctan2(v[2], v[1])))


def settle(env, pol, steps=450):
    env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        if env.d.qpos[1] < 0.6:
            return None
    return env.d.qpos.copy(), env.d.qvel.copy(), pitch(env)


def from_state(env, pol, qpos, qvel, steps=150):
    """старт из заданного состояния: qpos/qvel, затем шаги той же политикой."""
    env.reset(frame=0)                 # чтобы T, frame, cache были выставлены
    env.d.qpos[:] = qpos; env.d.qvel[:] = qvel
    env.mj.mj_forward(env.m, env.d)
    ps = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        ps.append(pitch(env))
        if env.d.qpos[1] < 0.6:
            break
    ps = np.array(ps)
    ppos, _, _, _ = env.model_state(); rpos, _, _, _ = env.ref_state(min(env.frame, env.T - 1))
    mp = float(np.linalg.norm(ppos - rpos, axis=1).mean())
    return dict(n=len(ps), rng=round(float(np.ptp(ps)), 4), std=round(float(ps.std()), 5),
                per_sec=[round(float(ps[i:i + 30].std()), 5) for i in range(0, min(len(ps), 150), 30)],
                mpjpe=round(mp, 4), h=round(float(env.d.qpos[1]), 4))


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    env._ensure_ref()
    out = {}
    for nm in ('zero_work_baked.pt', 'distill_policy.pt', 'balance_work_baked.pt', 'gate_policy.pt'):
        pol, ck = load_pol(os.path.join(BC, nm))
        st = settle(env, pol)
        if st is None:
            print(nm, 'fell during settle'); continue
        qpos, qvel, p_end = st
        res = from_state(env, pol, qpos, qvel)
        out[nm] = res
        print('%-24s settle pitch %.3f -> from-state: n=%d rng %.4f std %.5f per-sec %s mpjpe %.4f' % (
            nm, p_end, res['n'], res['rng'], res['std'], res['per_sec'], res['mpjpe']), flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_statue_equilibrium.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
