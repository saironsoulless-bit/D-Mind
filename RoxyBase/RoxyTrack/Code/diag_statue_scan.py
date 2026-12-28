"""diag_statue_scan.py — поиск политики, которая стоит «как статуя» (без затухания)
и при этом 1:1 совпадает с референсом (MPJPE ~0).

Референс: stand_work_clip.npz (idle A073 f0 x150, статичный) — «1:1 к референсу» = неподвижная
поза A073 f0.

Сканируем чекпоинты: MPJPE, pitch/roll range, per-second std (транзиент!), root_disp, ncon.
"""
import sys, os, json, glob
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
STAND = os.path.join(BC, 'stand_work_clip.npz')


def pitch(env):
    h = env.d.xpos[env._bids[0]]; c = env.d.xpos[env._bids[2]]; v = c - h
    return float(np.degrees(np.arctan2(v[2], v[1]))), float(np.degrees(np.arctan2(v[0], v[1])))


def run_one(env, path, steps=150):
    pol, ck = load_pol(path)
    env._cache.clear(); env.set_clip(STAND); env.reset(frame=0)
    env._ensure_ref()
    ps = []; rs = []; mpj = []; rx = []; hh = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        p, r = pitch(env); ps.append(p); rs.append(r)
        ppos, _, _, _ = env.model_state(); rpos, _, _, _ = env.ref_state(min(env.frame, env.T - 1))
        mpj.append(float(np.linalg.norm(ppos - rpos, axis=1).mean()))
        rx.append(float(env.d.qpos[0:3].copy()[0]**2 + env.d.qpos[2]**2))
        hh.append(float(env.d.qpos[1]))
        if env.d.qpos[1] < 0.6:
            break
    ps = np.array(ps); rs = np.array(rs)
    n = len(ps)
    return dict(ckpt=os.path.basename(path), n=n, surv=round(n / 30.0, 2),
                mpjpe=round(float(np.mean(mpj)), 4),
                pitch_rng=round(float(np.ptp(ps)), 2), pitch_std=round(float(ps.std()), 3),
                roll_rng=round(float(np.ptp(rs)), 2),
                per_sec_std=[round(float(ps[i:i + 30].std()), 3) for i in range(0, min(n, 150), 30)],
                root_disp=round(float(np.sqrt(max(rx))), 4) if rx else None,
                hmin=round(float(min(hh)), 3))


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    env._ensure_ref()
    names = ['zero_work_baked.pt', 'balance_work_baked.pt', 'balance_work.pt', 'balance_work_ck51k.pt',
             'balance_work_ck102k.pt', 'balance_work_ck153k.pt', 'distill_policy.pt', 'gate_policy.pt',
             'gpol_policy.pt', 'ppo_idle.pt', 'ppo_idle_ck100k.pt', 'ppo_idle_ck200k.pt', 'ppo_idle_ck301k.pt',
             'ppo_idle_ck401k.pt', 'ppo_idle_ck501k.pt', 'ppo_ft.pt', 'ppo_ft_ck100k.pt', 'ppo_walkonly.pt',
             'ppo_vel_shape.pt', 'ppo_vel_shape_2e.pt', 'ppo_vel_shape_2e_ck200k.pt', 'ppo_adapt.pt',
             'ppo_walk.pt', 'ppo_ramp4.pt', 'bc_policy.pt', 'ppo_policy.pt']
    names = [n for n in names if os.path.exists(os.path.join(BC, n))]
    out = []
    for nm in names:
        try:
            res = run_one(env, os.path.join(BC, nm)); out.append(res)
            print('%-28s mpjpe %.3f pitch_rng %.2f per-sec %s' % (nm, res['mpjpe'], res['pitch_rng'], res['per_sec_std']))
        except Exception as e:
            print('ERR', nm, e)
    json.dump(out, open(os.path.join(BC, 'diag_statue_scan.json'), 'w'), indent=1)
    out2 = sorted(out, key=lambda r: (r['mpjpe'], r['pitch_rng']))
    print('--- best by mpjpe ---')
    for r in out2[:8]: print(r)


if __name__ == '__main__':
    main()
