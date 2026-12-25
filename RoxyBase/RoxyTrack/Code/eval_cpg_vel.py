"""eval_cpg_vel.py — оценка политики CPG+velocity (ppo_cpg_vel*.pt) + запись GIF-трейса.

Проверяет критерии фазы B: forward velocity (target 0.5 м/с), 5 с без падения, gait_cycle (альтернация шагов).
"""
import sys, json, os, argparse
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
from ppo_cpg_vel import OBS_DIM, VelRoll, obs_vel, foot_contact, yaw_of
from cpg_walk import CpgStepper

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC = os.path.join(ROOT, 'Data', 'bc'); PLAYER = os.path.join(ROOT, 'Player')


def load_pol(path):
    ck = torch.load(path, weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if not k.startswith('log_std')}, strict=False)
    pol.eval()
    return pol, ck


def run_episode(env, pol, record=False, seed=0, seconds=5.0):
    qw = np.load(os.path.join(BC, 'q_rest_work.npy'))
    names = [j['name'] for j in env.r.joints]; idx = {n: i for i, n in enumerate(names)}
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip.npz')); env.reset(frame=0)
    roll = VelRoll(env, qw, idx); ob = roll.reset()
    vf = []; tl = []; hs = []; alt = []; ncs = []; dist = []
    frames = []
    p0 = env.d.qpos[0:3].copy()
    for k in range(int(seconds * 30)):
        with torch.no_grad():
            a = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob, rew, term, trunc, info = roll.step(a)
        vf.append(info['vfwd']); tl.append(info['tilt']); hs.append(info['h']); alt.append(info['n_alt'])
        ncs.append(env.policy_ncon())
        if record:
            pos, quat, _, _ = env.model_state()
            frames.append((np.asarray(pos).copy(), np.asarray(quat).copy(), env.d.qpos[0:3].copy(), info['h'], env.policy_ncon()))
        if term or trunc:
            break
    n = len(vf)
    dist = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0[[0, 2]]))
    out = dict(steps=n, surv_s=round(n / 30.0, 2), vfwd_mean=round(float(np.mean(vf)), 3),
               dist_m=round(dist, 3), tilt_mean=round(float(np.mean(tl)), 1), tilt_max=round(float(np.max(tl)), 1),
               h_min=round(float(np.min(hs)), 3), gait_alt=int(alt[-1]) if alt else 0, ncon_mean=round(float(np.mean(ncs)), 2))
    return out, frames


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('ckpt'); ap.add_argument('--gif', type=int, default=0); ap.add_argument('--tag', default='cpgvel')
    a = ap.parse_args()
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(a.ckpt)
    eps = []; frames = None
    for e in range(10):
        o, fr = run_episode(env, pol, record=(e == 0 and a.gif), seed=e)
        eps.append(o)
        if e == 0: frames = fr
    print('episode 0:', json.dumps(o := eps[0]))
    print('mean over 10: surv %.2f vfwd %.3f dist %.3f tilt %.1f gait_alt %.1f' % (
        np.mean([x['surv_s'] for x in eps]), np.mean([x['vfwd_mean'] for x in eps]), np.mean([x['dist_m'] for x in eps]),
        np.mean([x['tilt_mean'] for x in eps]), np.mean([x['gait_alt'] for x in eps])))
    ok = [x for x in eps if x['surv_s'] >= 4.99 and x['vfwd_mean'] >= 0.4 and x['gait_alt'] >= 3]
    print('CRITERIA (surv>=5s, vfwd>=0.4, alt>=3): %d/10' % len(ok))
    res = dict(ckpt=os.path.basename(a.ckpt), mean=dict(surv=round(float(np.mean([x['surv_s'] for x in eps])), 2),
               vfwd=round(float(np.mean([x['vfwd_mean'] for x in eps])), 3), dist=round(float(np.mean([x['dist_m'] for x in eps])), 3),
               tilt=round(float(np.mean([x['tilt_mean'] for x in eps])), 1), gait_alt=round(float(np.mean([x['gait_alt'] for x in eps])), 1)),
               success_frac=round(len(ok) / 10.0, 2), episodes=eps)
    if a.gif and frames:
        from export_player_data import BODY_BONES, FINGER_BONES
        from roxy_model import NAMES
        names = BODY_BONES + FINGER_BONES
        d = json.load(open(os.path.join(PLAYER, 'player_data.json'), encoding='utf-8'))
        bones = d['bones']; skel = json.load(open(os.path.join(ROOT, 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
        fr = []
        for k, (pos, quat, root, h, nc) in enumerate(frames):
            pol_q = np.zeros((len(names), 4), np.float32); pol_q[:, 0] = 1
            for i, n in enumerate(names):
                if n in NAMES: pol_q[i] = quat[NAMES.index(n)]
                elif n in skel: pol_q[i] = skel[n]['worldQuat']
            fr.append({"t": round(k / 30.0, 3), "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(root, 4).tolist(), "p": np.round(pos, 4).tolist()},
                       "ref": {"q": np.round(pol_q, 4).tolist(), "root": np.round(root, 4).tolist(), "p": np.round(pos, 4).tolist()},
                       "m": {"mpjpe": 0.0, "ncon": int(nc), "ncon_ref": int(nc), "h": round(float(h), 3)}})
        data = {"bones": bones, "order": names, "episodes": [{"ckpt": os.path.basename(a.ckpt), "clip": "CPG-VEL", "frames": fr,
                "summary": {"survival_s": eps[0]['surv_s'], "mpjpe": 0.0, "flight": 0.0}}],
                "meta": {"built": "eval_cpg_vel.py", "note": "CPG + velocity policy"}}
        json.dump(data, open(os.path.join(PLAYER, a.tag + '.json'), 'w'), separators=(',', ':'))
        from make_gif_player import screenshot_frames
        from PIL import Image
        shots = screenshot_frames(a.tag, len(fr), step=3)
        imgs = [Image.open(x).convert('P', palette=Image.ADAPTIVE) for x in shots]
        gif = os.path.join(BC, 'gif_%s.gif' % a.tag)
        imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
        arr = np.asarray(Image.open(gif).convert('RGB')).astype(float)
        print('gif %s frames %d size %s mean %.1f std %.1f' % (gif, len(imgs), Image.open(gif).size, arr.mean(), arr.std()))
        res['gif'] = os.path.basename(gif); res['gif_frames'] = len(imgs)
    json.dump(res, open(os.path.join(BC, 'eval_%s.json' % a.tag), 'w'), indent=1)
    print('saved eval_%s.json' % a.tag)


if __name__ == '__main__':
    main()
