"""diag_statue_archive_scan.py — скан чекпоинтов из архива (3a..3p, recovery, scaleg1, sweep)
на статичной стойке (stand_work_clip_15s, референс = один кадр × 450) на «статую».

Критерий «статуя»: малый общий pitch range И отсутствие затухающего транзиента
(per-sec std не падает монотонно), MPJPE мал (1:1 к референсу = фиксированная поза).
"""
import sys, os, json, glob
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol

ROOT = os.path.dirname(HERE)
ARCH = os.path.join(os.path.dirname(ROOT), '_archive', 'ROXY_RL_PHASE_20261228')
BC = os.path.join(ARCH, 'Data', 'bc')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz') if os.path.exists(os.path.join(BC, 'stand_work_clip_15s.npz')) else None


def pitch(env):
    h = env.d.xpos[env._bids[0]]; c = env.d.xpos[env._bids[2]]; v = c - h
    return float(np.degrees(np.arctan2(v[2], v[1])))


def run_one(env, path, steps=450):
    pol, ck = load_pol(path)
    env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
    ps = []; mp = []; hh = []
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        ps.append(pitch(env)); hh.append(float(env.d.qpos[1]))
        ppos, _, _, _ = env.model_state(); rpos, _, _, _ = env.ref_state(min(env.frame, env.T - 1))
        mp.append(float(np.linalg.norm(ppos - rpos, axis=1).mean()))
        if env.d.qpos[1] < 0.6:
            break
    ps = np.array(ps); n = len(ps)
    nr = max(1, n // 8)
    return dict(ckpt=os.path.basename(path), n=n, surv=round(n / 30.0, 2), mpjpe=round(float(np.mean(mp)), 4),
                pitch_rng=round(float(np.ptp(ps)), 2), std=round(float(ps.std()), 3),
                per_sec=[round(float(ps[i:i + 30].std()), 3) for i in range(0, min(n, 90), 30)],
                tail_rng=round(float(np.ptp(ps[-max(1, n // 4):])), 3),
                hmin=round(float(min(hh)), 3))


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    env._ensure_ref()
    files = sorted(glob.glob(os.path.join(BC, '*.pt')))
    # исключаем smoke/test
    files = [f for f in files if 'smoke' not in os.path.basename(f).lower()]
    out = []; fh = open(os.path.join(ROOT, 'Data', 'bc', 'diag_statue_archive_scan.jsonl'), 'w')
    print('checkpoints', len(files), 'clip', CLIP)
    for i, f in enumerate(files):
        try:
            res = run_one(env, f); out.append(res)
            line = json.dumps(res, ensure_ascii=False); fh.write(line + '\n'); fh.flush()
            if i % 10 == 0:
                print(i, res['ckpt'], 'n', res['n'], 'mpjpe', res['mpjpe'], 'rng', res['pitch_rng'], 'tail', res['tail_rng'])
        except Exception as e:
            print('ERR', os.path.basename(f), str(e)[:120])
    fh.close()
    full = [r for r in out if r['n'] >= 300]
    full.sort(key=lambda r: (r['tail_rng'], r['pitch_rng']))
    print('--- least tail sway (full 15 s) ---')
    for r in full[:15]:
        print('%-34s n%3d mpjpe %.3f rng %.2f std %.2f tail %.3f per-sec %s' % (
            r['ckpt'], r['n'], r['mpjpe'], r['pitch_rng'], r['std'], r['tail_rng'], r['per_sec']))


if __name__ == '__main__':
    main()
