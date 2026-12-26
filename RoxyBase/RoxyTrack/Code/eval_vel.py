"""eval_vel.py — оценка pure-velocity политики (ppo_vel*.pt) на 21 walking-клипе + GIF best/med с HUD.

Критерии приказа 12-26 (задача 1): forward velocity >= 0.5 м/с (mean по эпизодам), survival >= 5 с,
gait_cycle >= 0.6 (доля эпизодов с gait_cycle), frozen 0, tilt <= 15°.
"""
import sys, json, os, argparse
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
from ppo_vel import VelRoll, yaw_of, OBS_DIM

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC = os.path.join(ROOT, 'Data', 'bc'); PLAYER = os.path.join(ROOT, 'Player')


class NormWrap:
    """Обёртка нормализованной политики: ctrl = q_work + alpha*a."""
    def __init__(self, pol, qw, alpha):
        self.pol = pol; self.qw = qw; self.alpha = float(alpha); self.asat = []
    def __call__(self, x):
        a = self.pol(x)
        self.asat.append(float((a.abs() > 0.5).float().mean()))
        return torch.as_tensor(self.qw, dtype=torch.float32) + self.alpha * a


def load_pol(path):
    ck = torch.load(path, weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if not k.startswith('log_std')}, strict=False)
    pol.eval()
    if ck.get('alpha'):
        qw = np.load(os.path.join(BC, 'q_rest_work.npy')).astype(np.float32)
        return NormWrap(pol, qw, ck['alpha']), ck
    return pol, ck


def run_episode(env, pol, row, rng, record=False):
    roll = VelRoll(env, [row], rng)
    ob = roll.reset([row])
    vf = []; tl = []; hs = []; alt = []; nc = []; frames = []
    p0 = env.d.qpos[[0, 2]].copy()
    while True:
        with torch.no_grad():
            a = np.clip(pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0], env.lo, env.hi)
        ob, rew, term, trunc, info = roll.step(a)
        vf.append(info['vfwd']); tl.append(info['tilt']); hs.append(info['h']); alt.append(info['n_alt']); nc.append(env.policy_ncon())
        if record:
            pos, quat, _, _ = env.model_state()
            frames.append((np.asarray(pos).copy(), np.asarray(quat).copy(), env.d.qpos[0:3].copy(), float(env.d.qpos[1]),
                           int(env.policy_ncon()), float(info['vfwd']), float(info['tilt']), int(info['n_alt']),
                           bool(info['alive'])))
        if term or trunc:
            break
    n = len(vf); dist = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0))
    surv = n / 30.0
    frozen = bool(surv > 1.5 and dist < 0.05)
    out = dict(clip_id=row.get('clip_id', '')[-44:], steps=n, surv_s=round(surv, 2), vfwd_mean=round(float(np.mean(vf)), 3),
               vfwd_med=round(float(np.median(vf)), 3), dist_m=round(dist, 3), tilt_mean=round(float(np.mean(tl)), 1),
               tilt_max=round(float(np.max(tl)), 1), h_min=round(float(np.min(hs)), 3),
               gait_cycle=bool(info['gait_cycle']), alt=int(info['n_alt']), ncon_mean=round(float(np.mean(nc)), 2), frozen=frozen)
    return out, frames


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('ckpt'); ap.add_argument('--tag', default='vel'); ap.add_argument('--gif', type=int, default=1)
    ap.add_argument('--n_ep', type=int, default=21)
    a = ap.parse_args()
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(a.ckpt)
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows = [{'clip_id': c['clip_id'], 'npz': c['npz'], 'dataset': c['dataset']} for c in cands]
    rng = np.random.default_rng(7)
    eps = []; tr = {}
    for i in range(a.n_ep):
        row = rows[i % len(rows)]
        o, fr = run_episode(env, pol, row, rng, record=(a.gif and i < len(rows)))
        o['clip'] = row['clip_id']; eps.append(o)
        if fr: tr[i] = fr
    sv = np.mean([x['surv_s'] for x in eps]); vf = np.mean([x['vfwd_mean'] for x in eps])
    tl = np.mean([x['tilt_mean'] for x in eps]); gc = np.mean([x['gait_cycle'] for x in eps])
    frz = np.mean([x['frozen'] for x in eps]); dist = np.mean([x['dist_m'] for x in eps])
    print('N=%d | surv %.2f | vfwd %.3f | tilt %.1f | gait_cycle_frac %.2f | dist %.2f | frozen %.2f' % (a.n_ep, sv, vf, tl, gc, dist, frz))
    ok = sum(1 for x in eps if x['surv_s'] >= 4.99 and x['vfwd_mean'] >= 0.5 and x['gait_cycle'] and x['tilt_mean'] <= 15.0 and not x['frozen'])
    inter = sum(1 for x in eps if x['surv_s'] >= 3.0 and x['vfwd_mean'] >= 0.30)
    print('CRITERIA (5s, v>=.5, gait, tilt<=15, not frozen): %d/%d | intermediate (3s, .30): %d/%d' % (ok, a.n_ep, inter, a.n_ep))
    res = dict(ckpt=os.path.basename(a.ckpt), n=a.n_ep, surv_mean=round(float(sv), 2), vfwd_mean=round(float(vf), 3),
               tilt_mean=round(float(tl), 1), gait_cycle_frac=round(float(gc), 2), frozen_frac=round(float(frz), 2),
               dist_mean=round(float(dist), 3), success=ok, intermediate=inter, episodes=eps)
    if a.gif and tr:
        from export_player_data import BODY_BONES, FINGER_BONES
        from roxy_model import NAMES
        from PIL import Image, ImageDraw
        names = BODY_BONES + FINGER_BONES
        d = json.load(open(os.path.join(PLAYER, 'player_data.json'), encoding='utf-8'))
        bones = d['bones']; skel = json.load(open(os.path.join(ROOT, 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
        # best / median episode by vfwd among recorded
        rec_idx = sorted(tr.keys(), key=lambda i: eps[i]['vfwd_mean'])
        for tag2, i in (('med', rec_idx[len(rec_idx) // 2]), ('best', rec_idx[-1])):
            frames = tr[i]
            fr = []
            for k, (pos, quat, root, h, ncn, vfk, tlk, nalt, alive) in enumerate(frames):
                pol_q = np.zeros((len(names), 4), np.float32); pol_q[:, 0] = 1
                for q_i, nm in enumerate(names):
                    if nm in NAMES: pol_q[q_i] = quat[NAMES.index(nm)]
                    elif nm in skel: pol_q[q_i] = skel[nm]['worldQuat']
                fr.append({"t": round(k / 30.0, 3),
                           "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(root, 4).tolist(), "p": np.round(pos, 4).tolist()},
                           "ref": {"q": np.round(pol_q, 4).tolist(), "root": np.round(root, 4).tolist(), "p": np.round(pos, 4).tolist()},
                           "m": {"mpjpe": 0.0, "ncon": int(ncn), "ncon_ref": int(ncn), "h": round(float(h), 3),
                                 "v": round(float(vfk), 3), "tilt": round(float(tlk), 1), "alt": int(nalt), "alive": bool(alive)}})
            tagname = '%s_%s' % (a.tag, tag2)
            data = {"bones": bones, "order": names, "episodes": [{"ckpt": os.path.basename(a.ckpt) + ' [%s]' % eps[i]['clip_id'][-30:],
                    "clip": "VEL " + tag2, "frames": fr, "summary": {"survival_s": eps[i]['surv_s'], "mpjpe": 0.0, "flight": 0.0}}],
                    "meta": {"built": "eval_vel.py", "note": "pure velocity PPO, obs 219, init gate_policy"}}
            json.dump(data, open(os.path.join(PLAYER, tagname + '.json'), 'w'), separators=(',', ':'))
            from make_gif_player import screenshot_frames
            shots = screenshot_frames(tagname, len(fr), step=3)
            imgs = []
            for si, shot in enumerate(shots):
                im = Image.open(shot).convert('RGB')
                k = si * 3; f = frames[min(k, len(frames) - 1)]
                dr = ImageDraw.Draw(im)
                hd = ('t %.2fs | v_fwd %.3f m/s | tilt %.1f deg | ncon %d | h %.3f | gait_alt %d' %
                      (k / 30.0, f[5], f[6], f[4], f[3], f[7]))
                dr.rectangle([0, 0, im.width, 22], fill=(10, 10, 20))
                dr.text((8, 5), hd, fill=(255, 220, 120))
                dr.text((8, 26), '%s  [%s]  clip %s' % (os.path.basename(a.ckpt), tag2, eps[i]['clip_id'][-34:]), fill=(190, 230, 255))
                imgs.append(im.convert('P', palette=Image.ADAPTIVE))
            gif = os.path.join(BC, 'gif_%s.gif' % tagname)
            imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
            arr = np.asarray(Image.open(gif).convert('RGB')).astype(float)
            print('gif %s frames %d size %s mean %.1f std %.1f | ep %s surv %.2f vfwd %.3f alt %d' % (
                gif, len(imgs), Image.open(gif).size, arr.mean(), arr.std(), eps[i]['clip_id'][-30:], eps[i]['surv_s'], eps[i]['vfwd_mean'], eps[i]['alt']))
            res['gif_' + tag2] = os.path.basename(gif)
    json.dump(res, open(os.path.join(BC, 'eval_%s.json' % a.tag), 'w'), indent=1)
    print('saved eval_%s.json' % a.tag)


if __name__ == '__main__':
    main()
