"""diag_idle_sway2.py — «на гифке она не стоит, а перекатывается»: глубокая диагностика idle (distill 12 с).

Что меряем (покадрово, 361 шаг):
  - roll (вбок) и pitch (вперёд-назад) на уровнях Hips/Chest/Head; range, std;
  - амплитуда/частота качания (FFT);
  - sway of limbs: амплитуда смещения кистей/локтей/головы (верх тела), стопы (низ);
  - heel/toe: высоты подошвенных капсул (перекат с пятки на носок?);
  - действия политики: std, покадровая дельта, коррелирует ли с tilt;
  - сравнение: reference clip (что задаёт сам референс idle) и zero-residual.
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
    """roll (x) и pitch (z) вектора hips->chest: градусы."""
    h = env.d.xpos[env._bids[NAMES.index('Hips')]]
    c = env.d.xpos[env._bids[NAMES.index('Chest')]]
    v = c - h
    y = max(np.linalg.norm(v), 1e-9)
    pitch = np.degrees(np.arctan2(v[2], v[1]))
    roll = np.degrees(np.arctan2(v[0], v[1]))
    return float(roll), float(pitch), float(np.degrees(np.arccos(np.clip(v[1] / y, -1, 1))))


def run(env, pol):
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    R = []; P = []; T = []; A = []; HS = []; XY = []
    for k in range(env.T - 1):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        rl, pt, tl = angles(env)
        R.append(rl); P.append(pt); T.append(tl); A.append(a.copy())
        HS.append(env._sole_heights(env.d).copy())
        XY.append(env.d.xpos[env._bids].copy())
    return (np.array(R), np.array(P), np.array(T), np.array(A), np.array(HS), np.array(XY))


def stats(x):
    return dict(mean=round(float(x.mean()), 3), std=round(float(x.std()), 3), rng=round(float(x.max() - x.min()), 3),
                min=round(float(x.min()), 3), max=round(float(x.max()), 3))


def peakfreq(x, fs=30.0):
    x = x - x.mean()
    f = np.fft.rfftfreq(len(x), 1 / fs); amp = np.abs(np.fft.rfft(x))
    k = np.argsort(amp[1:])[::-1][:3] + 1
    return [(round(float(f[i]), 2), round(float(amp[i]), 4)) for i in k]


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(os.path.join(BC, 'distill_policy.pt'))
    env._ensure_ref()
    R, P, T, A, HS, XY = run(env, pol)
    n = len(R)
    out = dict(n=n, surv=round(n / 30, 2))
    out['roll'] = stats(R); out['pitch'] = stats(P); out['tilt'] = stats(T)
    out['roll_freq'] = peakfreq(R); out['pitch_freq'] = peakfreq(P); out['tilt_freq'] = peakfreq(T)
    # limb sway: range of world position per joint (xz)
    sway = {}
    for nm in ('Head', 'Left Hand', 'Right Hand', 'Left Elbow', 'Chest', 'Hips', 'Left Foot', 'Right Foot', 'Left Toe', 'Right Toe'):
        i = NAMES.index(nm)
        sway[nm] = dict(x=round(float(XY[:, i, 0].max() - XY[:, i, 0].min()), 4),
                        z=round(float(XY[:, i, 2].max() - XY[:, i, 2].min()), 4),
                        y=round(float(XY[:, i, 1].max() - XY[:, i, 1].min()), 4))
    out['limb_sway_m'] = sway
    # legs/feet: sole heights
    out['sole_heights_range_m'] = [round(float(HS[:, i].max() - HS[:, i].min()), 5) for i in range(HS.shape[1])]
    out['sole_mean'] = [round(float(HS[:, i].mean()), 5) for i in range(HS.shape[1])]
    # actions
    out['action_std'] = round(float(A.std()), 4)
    out['action_frame_delta_mean'] = round(float(np.abs(np.diff(A, axis=0)).mean()), 5)
    # correlate roll with chest action
    out['roll_vs_tilt_corr'] = round(float(np.corrcoef(R, T)[0, 1]), 3)
    # steady-state (skip first 1.5s)
    k0 = 45
    out['steady_roll'] = stats(R[k0:]); out['steady_pitch'] = stats(P[k0:]); out['steady_tilt'] = stats(T[k0:])
    # reference clip (uses env ref state = idle reference)
    env._cache.clear(); env.set_clip(EV.IDLE_NPZ); env.reset(frame=0)
    rr = []
    for k in range(n):
        try:
            rp, rq, rt, rfy = env.ref_state(k)
            hh = rp[NAMES.index('Hips')]; cc = rp[NAMES.index('Chest')]
            v = cc - hh
            rr.append(np.degrees(np.arctan2(v[0], v[1])))
        except Exception as e:
            break
    rr = np.array(rr)
    out['ref_roll'] = stats(rr) if len(rr) else None
    print(json.dumps(out, ensure_ascii=False)[:3000])
    json.dump(out, open(os.path.join(BC, 'diag_idle_sway2.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
