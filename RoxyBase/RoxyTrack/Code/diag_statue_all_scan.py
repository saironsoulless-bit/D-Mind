"""diag_statue_all_scan.py — быстрый скан ВСЕХ чекпоинтов на статичной стойке (stand_work_clip,
референс = один кадр A073 f0 × 150) в поиске «статуи без затухания»:
  - pitch (hips→chest) range за 150 шагов и per-sec std;
  - MPJPE к статичному референсу (1:1 к референсу);
  - если упал раньше — отсекаем.
"""
import sys, os, json, glob, time
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
STAND = os.path.join(BC, 'stand_work_clip.npz')
OUT = os.path.join(BC, 'diag_statue_all_scan.jsonl')


def pitch(env):
    h = env.d.xpos[env._bids[0]]; c = env.d.xpos[env._bids[2]]; v = c - h
    return float(np.degrees(np.arctan2(v[2], v[1])))


def run_one(env, path):
    pol, ck = load_pol(path)
    env._cache.clear(); env.set_clip(STAND); env.reset(frame=0)
    ps = []; mp = []
    for k in range(150):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        ps.append(pitch(env))
        ppos, _, _, _ = env.model_state(); rpos, _, _, _ = env.ref_state(min(env.frame, env.T - 1))
        mp.append(float(np.linalg.norm(ppos - rpos, axis=1).mean()))
        if env.d.qpos[1] < 0.6:
            break
    ps = np.array(ps); n = len(ps)
    return dict(ckpt=os.path.basename(path), n=n, mpjpe=round(float(np.mean(mp)), 4),
                pitch_rng=round(float(np.ptp(ps)), 2), std=round(float(ps.std()), 3),
                per_sec=[round(float(ps[i:i + 30].std()), 3) for i in range(0, min(n, 150), 30)])


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    env._ensure_ref()
    files = sorted(f for f in glob.glob(os.path.join(BC, '*.pt'))
                   if 'smoke' not in os.path.basename(f).lower() and 'test' not in os.path.basename(f).lower())
    print('files', len(files), flush=True)
    fh = open(OUT, 'w'); t0 = time.time()
    for i, f in enumerate(files):
        try:
            res = run_one(env, f)
            fh.write(json.dumps(res, ensure_ascii=False) + '\n'); fh.flush()
            if i % 20 == 0:
                print(i, res['ckpt'], res['n'], res['mpjpe'], res['pitch_rng'], '%.0fs' % (time.time() - t0), flush=True)
        except Exception as e:
            pass
    fh.close()
    rows = [json.loads(l) for l in open(OUT, encoding='utf-8')]
    full = [r for r in rows if r['n'] >= 100]
    full.sort(key=lambda r: (r['std'], r['pitch_rng']))
    print('--- top 20 still ---')
    for r in full[:20]:
        print('%-34s n%3d mpjpe %.3f rng %.2f std %.3f per-sec %s' % (r['ckpt'], r['n'], r['mpjpe'], r['pitch_rng'], r['std'], r['per_sec']))


if __name__ == '__main__':
    main()
