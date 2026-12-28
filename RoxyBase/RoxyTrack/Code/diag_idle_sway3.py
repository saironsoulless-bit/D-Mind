"""diag_idle_sway3.py — откуда качание в idle: политика, референс или PD/рефлекс?

Сравниваем на одном и том же idle-клипе (12 с):
  A) distill_policy.pt  — как сейчас в GIF
  B) фиксированный ctrl = q_rest_work (без политики) — «жёсткая стойка»
  C) ctrl = углы референса по кадрам (идеальное слежение)

Меряем: roll/pitch hips->chest (range/std), амплитуду головы, CoM, ncon, а также
спектр (частота качания) и joint strategy (какие суставы осциллируют).
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np, torch
import eval_idle as EV
from track_env import RoxyTrackEnv
from eval_vel import load_pol

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
NAMES = ["Hips", "Spine", "Chest", "Neck", "Head", "Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
         "Right Shoulder", "Right Arm", "Right Elbow", "Right Hand", "Left leg", "Left Knee", "Left Foot",
         "Left Toe", "Right leg", "Right Knee", "Right Foot", "Right Toe"]


def angles(env):
    h = env.d.xpos[env._bids[NAMES.index('Hips')]]
    c = env.d.xpos[env._bids[NAMES.index('Chest')]]
    hd = env.d.xpos[env._bids[NAMES.index('Head')]]
    v = c - h
    pitch = np.degrees(np.arctan2(v[2], v[1]))
    roll = np.degrees(np.arctan2(v[0], v[1]))
    tilt = np.degrees(np.arccos(np.clip(v[1] / max(np.linalg.norm(v), 1e-9), -1, 1)))
    return float(roll), float(pitch), float(tilt), float(hd[0]), float(hd[2])


def run(env, mode, pol=None, rest_ctrl=None):
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    out = {k: [] for k in ('roll', 'pitch', 'tilt', 'hx', 'hz', 'ncon', 'h', 'cx')}
    for k in range(env.T - 1):
        if mode == 'policy':
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        elif mode == 'rest':
            a = rest_ctrl
        else:  # 'ref': reference joint angles
            a = env.Q[k, 7:7 + env.m.nu] if hasattr(env, 'Q') else None
            if a is None: break
        env.step(np.clip(np.asarray(a, dtype=np.float64), env.lo, env.hi))
        rl, pt, tl, hx, hz = angles(env)
        out['roll'].append(rl); out['pitch'].append(pt); out['tilt'].append(tl); out['hx'].append(hx); out['hz'].append(hz)
        out['ncon'].append(int(env.policy_ncon())); out['h'].append(float(env.d.qpos[1])); out['cx'].append(float(env.d.subtree_com[1][0]))
        if env.d.qpos[1] < 0.6: break
    n = len(out['roll'])
    res = {k: (round(float(np.max(v) - np.min(v)), 4) if v else None) for k, v in out.items()}
    res['n'] = n; res['surv'] = round(n / 30.0, 2)
    res['std_pitch'] = round(float(np.std(out['pitch'])), 3) if n else None
    res['std_roll'] = round(float(np.std(out['roll'])), 3) if n else None
    res['std_hx'] = round(float(np.std(out['hx'])), 4) if n else None
    res['mean_tilt'] = round(float(np.mean(out['tilt'])), 2) if n else None
    res['mean_ncon'] = round(float(np.mean(out['ncon'])), 2) if n else None
    # spectrum
    if n > 30:
        x = np.array(out['pitch']); x = x - x.mean()
        f = np.fft.rfftfreq(n, 1 / 30.0); amp = np.abs(np.fft.rfft(x))
        k = np.argsort(amp[1:])[::-1][:3] + 1
        res['pitch_spec'] = [(round(float(f[i]), 2), round(float(amp[i]), 4)) for i in k]
    return res, out


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    env._ensure_ref()
    pol, ck = load_pol(os.path.join(BC, 'distill_policy.pt'))
    # rest_work ctrl
    rw = np.load(os.path.join(BC, 'q_rest_work.npy'))
    print('q_rest_work shape', rw.shape)
    rest_ctrl = np.asarray(rw, dtype=np.float64).reshape(-1)[:env.m.nu] if rw.size >= env.m.nu else None
    print('rest_ctrl[:6]', rest_ctrl[:6] if rest_ctrl is not None else None)
    res = {}
    a, oa = run(env, 'policy', pol=pol); res['policy'] = a; print('policy', json.dumps(a)[:400])
    b, ob = run(env, 'rest', rest_ctrl=rest_ctrl); res['rest_fixed'] = b; print('rest_fixed', json.dumps(b)[:400])
    # reference angles: Q of clip
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    Q = env.Q
    print('clip Q shape', Q.shape, 'T', env.T, 'nu', env.m.nu)
    c_, oc = run(env, 'ref'); res['ref_track'] = c_; print('ref_track', json.dumps(c_)[:400])
    json.dump(res, open(os.path.join(BC, 'diag_idle_sway3.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
