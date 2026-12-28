"""diag_idle_sway4.py — источник качания: рефлекс? (vestibular/springs) или PD?

Один и тот же idle-клип 12 с, фиксированный ctrl=q_rest_work:
  A) reflex ON (vest_on=True)  — как в GIF-обвязке (reflex_scale .3)
  B) reflex vest OFF (vest_on=False)
  C) reflex OFF entirely
Сравниваем pitch/roll sway, время затухания (settling), частоту.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import eval_idle as EV
from track_env import RoxyTrackEnv

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
NAMES = ["Hips", "Spine", "Chest", "Neck", "Head", "Left Shoulder", "Left Arm", "Left Elbow", "Left Hand",
         "Right Shoulder", "Right Arm", "Right Elbow", "Right Hand", "Left leg", "Left Knee", "Left Foot",
         "Left Toe", "Right leg", "Right Knee", "Right Foot", "Right Toe"]


def angles(env):
    h = env.d.xpos[env._bids[NAMES.index('Hips')]]
    c = env.d.xpos[env._bids[NAMES.index('Chest')]]
    v = c - h
    return (float(np.degrees(np.arctan2(v[0], v[1]))), float(np.degrees(np.arctan2(v[2], v[1]))),
            float(np.degrees(np.arccos(np.clip(v[1] / max(np.linalg.norm(v), 1e-9), -1, 1)))))


def run(env, ctrl, n):
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    out = {k: [] for k in ('roll', 'pitch', 'tilt')}
    for k in range(n):
        env.step(ctrl)
        r, p, t = angles(env)
        out['roll'].append(r); out['pitch'].append(p); out['tilt'].append(t)
        if env.d.qpos[1] < 0.6:
            break
    return out


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    env._ensure_ref()
    rw = np.load(os.path.join(BC, 'q_rest_work.npy')).astype(np.float64).reshape(-1)[:env.m.nu]
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    n = env.T - 1
    print('n steps', n)
    res = {}

    # A) как в GIF: reflex ON (vest on)
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    r.enabled = True; r.vest_on = True
    o = run(env, rw, n)
    res['A_reflex_on'] = dict(pitch_rng=round(float(np.ptp(o['pitch'])), 3), pitch_std=round(float(np.std(o['pitch'])), 3),
                              roll_rng=round(float(np.ptp(o['roll'])), 3), n=len(o['pitch']),
                              pitch_early=round(float(np.std(o['pitch'][:60])), 3),
                              pitch_late=round(float(np.std(o['pitch'][-60:])), 3))
    print('A reflex on', res['A_reflex_on'])

    # B) vestib OFF (springs/dampers on)
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    r.enabled = True; r.vest_on = False
    o = run(env, rw, n)
    res['B_vest_off'] = dict(pitch_rng=round(float(np.ptp(o['pitch'])), 3), pitch_std=round(float(np.std(o['pitch'])), 3),
                             roll_rng=round(float(np.ptp(o['roll'])), 3), n=len(o['pitch']),
                             pitch_early=round(float(np.std(o['pitch'][:60])), 3),
                             pitch_late=round(float(np.std(o['pitch'][-60:])), 3))
    print('B vest off', res['B_vest_off'])

    # C) reflex OFF entirely
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    r.enabled = False; r.vest_on = False
    o = run(env, rw, n)
    res['C_reflex_off'] = dict(pitch_rng=round(float(np.ptp(o['pitch'])), 3), pitch_std=round(float(np.std(o['pitch'])), 3),
                               roll_rng=round(float(np.ptp(o['roll'])), 3), n=len(o['pitch']),
                               pitch_early=round(float(np.std(o['pitch'][:60])), 3),
                               pitch_late=round(float(np.std(o['pitch'][-60:])), 3))
    print('C reflex off', res['C_reflex_off'])

    json.dump(res, open(os.path.join(BC, 'diag_idle_sway4.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
