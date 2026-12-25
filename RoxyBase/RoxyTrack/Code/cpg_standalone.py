"""cpg_standalone.py — фаза A приказа 12-26: zero-policy + CPG → шагание на месте, 5 с, GIF.

Запуск: python cpg_standalone.py [--gif] [--tag cpg_stand]
Выход: Data/bc/cpg_standalone.json (метрики), Player/cpg_standalone.json (плеер), gif cpg_standalone.gif.
"""
import sys, json, os, argparse
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from roxy_model import NAMES
from cpg_walk import CpgStepper, HIP_DEG, KNEE_DEG, KT

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
BC = os.path.join(ROOT, 'Data', 'bc')
PLAYER = os.path.join(ROOT, 'Player')


def make_env():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    return env


def run(env, seconds=5.0, dt=1/30, record=False):
    qw = np.load(os.path.join(BC, 'q_rest_work.npy'))
    names = [j['name'] for j in env.r.joints]; idx = {n: i for i, n in enumerate(names)}
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip.npz')); env.reset(frame=0)
    st = CpgStepper(qw, idx)
    hL = []; hR = []; kL = []; kR = []; tilt = []; hs = []; nc = []; qs = []; roots = []
    for k in range(int(seconds * 30)):
        ctrl = st.step(dt, env)
        env.step(np.clip(ctrl, env.lo, env.hi))
        q = env.d.qpos[env.qadr]
        hL.append(float(q[idx['Left_leg_X']])); hR.append(float(q[idx['Right_leg_X']]))
        kL.append(float(q[idx['Left_Knee_X']])); kR.append(float(q[idx['Right_Knee_X']]))
        pos, quat, tl, fy = env.model_state()
        tilt.append(float(tl)); hs.append(float(env.d.qpos[1])); nc.append(int(env.policy_ncon()))
        if record:
            qs.append((np.asarray(pos).copy(), np.asarray(quat).copy())); roots.append(env.d.qpos[0:3].copy())
        if float(env.d.qpos[1]) < 0.6:
            break
    hL = np.array(hL); hR = np.array(hR); kL = np.array(kL); kR = np.array(kR)
    corr = float(np.corrcoef(hL, hR)[0, 1]) if hL.std() > 1e-6 and hR.std() > 1e-6 else float('nan')
    # период по пересечениям
    m = hL.mean(); cr = [i for i in range(1, len(hL)) if (hL[i - 1] - m) * (hL[i] - m) < 0 and hL[i] > hL[i - 1]]
    T = (cr[-1] - cr[0]) * dt / max(1, len(cr) - 1) if len(cr) > 1 else 0
    out = dict(config=dict(hip_deg=HIP_DEG, knee_deg=KNEE_DEG, kt=KT), steps=int(len(hs)), surv_s=round(len(hs) / 30.0, 2),
               hip_amp_L=round(float(np.degrees(hL.max() - hL.min())), 1), hip_amp_R=round(float(np.degrees(hR.max() - hR.min())), 1),
               knee_amp_L=round(float(np.degrees(kL.max() - kL.min())), 1), knee_amp_R=round(float(np.degrees(kR.max() - kR.min())), 1),
               corr_hipLR=round(corr, 2), period_s=round(float(T), 2),
               tilt_mean=round(float(np.mean(tilt)), 1), tilt_max=round(float(np.max(tilt)), 1),
               h_min=round(float(np.min(hs)), 3), h_end=round(float(hs[-1]), 3), ncon_mean=round(float(np.mean(nc)), 2),
               ncon_min=int(np.min(nc)))
    return out, (qs, roots, tilt, hs, nc)


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('--gif', type=int, default=0); ap.add_argument('--tag', default='cpg_standalone')
    a = ap.parse_args()
    env = make_env()
    out, (qs, roots, tilt, hs, nc) = run(env, seconds=5.0, record=bool(a.gif))
    print(json.dumps(out, ensure_ascii=False, indent=1))
    json.dump(out, open(os.path.join(BC, a.tag + '.json'), 'w'), indent=1)
    # criteria
    ok = (out['hip_amp_L'] >= 20 and out['hip_amp_R'] >= 20 and out['knee_amp_L'] >= 20 and out['knee_amp_R'] >= 20
          and out['corr_hipLR'] <= -0.8 and out['surv_s'] >= 4.99)
    print('CRITERIA hip>=20 knee>=20 antiphase corr<=-0.8 5s:', ok)
    if a.gif:
        from export_player_data import BODY_BONES, FINGER_BONES
        names = BODY_BONES + FINGER_BONES
        d = json.load(open(os.path.join(PLAYER, 'player_data.json'), encoding='utf-8'))
        bones = d['bones']; skel = json.load(open(os.path.join(ROOT, 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
        frames = []
        for k in range(len(qs)):
            pos, quat = qs[k]
            pol_q = np.zeros((len(names), 4), np.float32); pol_q[:, 0] = 1
            for i, n in enumerate(names):
                if n in NAMES: pol_q[i] = quat[NAMES.index(n)]
                elif n in skel: pol_q[i] = skel[n]['worldQuat']
            frames.append({"t": round(k / 30.0, 3),
                           "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(roots[k], 4).tolist(),
                                      "p": np.round(pos, 4).tolist()},
                           "ref": {"q": np.round(pol_q, 4).tolist(), "root": np.round(roots[k], 4).tolist(),
                                   "p": np.round(pos, 4).tolist()},
                           "m": {"mpjpe": 0.0, "ncon": int(nc[k]), "ncon_ref": int(nc[k]), "h": round(float(hs[k]), 3)}})
        data = {"bones": bones, "order": names,
                "episodes": [{"ckpt": "CPG standalone (zero policy)", "clip": "CPG-STAND", "frames": frames,
                              "summary": {"survival_s": out['surv_s'], "mpjpe": 0.0, "flight": 0.0}}],
                "meta": {"built": "cpg_standalone.py", "note": "CPG half-center, zero policy"}}
        json.dump(data, open(os.path.join(PLAYER, a.tag + '.json'), 'w'), separators=(',', ':'))
        from make_gif_player import screenshot_frames
        from PIL import Image
        shots = screenshot_frames(a.tag, len(frames), step=3)
        imgs = [Image.open(x).convert('P', palette=Image.ADAPTIVE) for x in shots]
        gif = os.path.join(BC, 'gif_%s.gif' % a.tag)
        imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
        arr = np.asarray(Image.open(gif).convert('RGB')).astype(float)
        print('gif %s frames %d size %s mean %.1f std %.1f' % (gif, len(imgs), Image.open(gif).size, arr.mean(), arr.std()))
        out['gif'] = os.path.basename(gif); out['gif_frames'] = len(imgs)
        json.dump(out, open(os.path.join(BC, a.tag + '.json'), 'w'), indent=1)
    print('done')


if __name__ == '__main__':
    main()
