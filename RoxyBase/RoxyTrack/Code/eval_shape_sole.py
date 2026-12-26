"""eval_shape_sole.py — eval 21 клип × 25 эп. для shaped-политики на g1gain_sole XML + GIF best/med.

Критерий: vfwd ≥.4, surv ≥3–5 с, gait_cycle ≥.5, foot_lift ≥.05, tilt ≤15°, frozen 0.
"""
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from bc_train_fast import Policy
from ppo_vel import VelRoll
from eval_vel import load_pol

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def foot_heights(env):
    ys = env._sole_heights(env.d)
    nm = env.m.geom
    l = [ys[i] for i, g in enumerate(env._sole) if 'Left' in nm(g).name]
    r = [ys[i] for i, g in enumerate(env._sole) if 'Right' in nm(g).name]
    return float(np.min(l)), float(np.min(r))


def run_episode_shaped(env, pol, row, rng, record=False):
    roll = VelRoll(env, [row], rng); ob = roll.reset([row])
    vv = []; tt = []; lifts = []; ncs = []; frames = []
    p0 = env.d.qpos[[0, 2]].copy()
    while True:
        with torch.no_grad():
            a = np.clip(pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0], env.lo, env.hi)
        ob, rew, term, trunc, info = roll.step(a)
        hl, hr = foot_heights(env)
        lifts.append(max(hl, hr))
        vv.append(info['vfwd']); tt.append(info['tilt']); ncs.append(env.policy_ncon())
        if record:
            pos, quat, _, _ = env.model_state()
            frames.append((np.asarray(pos).copy(), np.asarray(quat).copy(), env.d.qpos[0:3].copy(), float(env.d.qpos[1]),
                           int(env.policy_ncon()), float(info['vfwd']), float(info['tilt']), int(info['n_alt'])))
        if term or trunc: break
    surv = len(vv) / 30.0; dist = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0))
    out = dict(clip_id=row.get('clip_id', '')[-44:], surv_s=round(surv, 2), vfwd_mean=round(float(np.mean(vv)), 3),
               tilt_mean=round(float(np.mean(tt)), 1), foot_lift=round(float(np.max(lifts)), 3),
               gait_cycle=bool(info['gait_cycle']), alt=int(info['n_alt']), dist_m=round(dist, 3),
               frozen=bool(surv > 1.5 and dist < 0.05))
    return out, frames


def main():
    ckpt = sys.argv[1] if len(sys.argv) > 1 else os.path.join(BC, 'ppo_vel_shape.pt')
    tag = sys.argv[2] if len(sys.argv) > 2 else 'shape_final'
    n_ep = 25
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(ckpt)
    import json
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows = [{'clip_id': c['clip_id'], 'npz': c['npz'], 'dataset': c['dataset']} for c in cands]
    rng = np.random.default_rng(7)
    eps = []; tr = {}
    for i in range(n_ep):
        row = rows[i % len(rows)]
        o, fr = run_episode_shaped(env, pol, row, rng, record=(i < len(rows)))
        o['clip'] = row['clip_id']; eps.append(o)
        if fr and i < len(rows): tr[i] = fr
    sv = np.mean([x['surv_s'] for x in eps]); vf = np.mean([x['vfwd_mean'] for x in eps])
    tl = np.mean([x['tilt_mean'] for x in eps]); gc = np.mean([x['gait_cycle'] for x in eps])
    lf = np.mean([x['foot_lift'] for x in eps]); frz = np.mean([x['frozen'] for x in eps])
    print('N=%d | surv %.2f | vfwd %.3f | tilt %.1f | gait_cycle_frac %.2f | foot_lift_mean %.3f | frozen %.2f' % (
        n_ep, sv, vf, tl, gc, lf, frz))
    ok = sum(1 for x in eps if x['surv_s'] >= 3.0 and x['vfwd_mean'] >= 0.4 and x['gait_cycle'] and x['foot_lift'] >= 0.05 and x['tilt_mean'] <= 15.0 and not x['frozen'])
    print('CRITERIA (surv>=3, v>=.4, gait, lift>=.05, tilt<=15, not frozen): %d/%d' % (ok, n_ep))
    res = dict(ckpt=os.path.basename(ckpt), n=n_ep, surv_mean=round(float(sv), 2), vfwd_mean=round(float(vf), 3),
               tilt_mean=round(float(tl), 1), gait_cycle_frac=round(float(gc), 2), foot_lift_mean=round(float(lf), 3),
               frozen_frac=round(float(frz), 2), success=ok, episodes=eps)
    # GIF
    if tr:
        from export_player_data import BODY_BONES, FINGER_BONES
        from roxy_model import NAMES
        from PIL import Image, ImageDraw
        names = BODY_BONES + FINGER_BONES
        d = json.load(open(os.path.join(os.path.dirname(HERE), 'Player', 'player_data.json'), encoding='utf-8'))
        bones = d['bones']; skel = json.load(open(os.path.join(os.path.dirname(HERE), 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
        rec_idx = sorted(tr.keys(), key=lambda i: eps[i]['vfwd_mean'])
        for tag2, i in (('med', rec_idx[len(rec_idx) // 2]), ('best', rec_idx[-1])):
            frames = tr[i]; fr = []
            for k, (pos, quat, root, h, ncn, vfk, tlk, nalt) in enumerate(frames):
                pol_q = np.zeros((len(names), 4), np.float32); pol_q[:, 0] = 1
                for q_i, nm in enumerate(names):
                    if nm in NAMES: pol_q[q_i] = quat[NAMES.index(nm)]
                    elif nm in skel: pol_q[q_i] = skel[nm]['worldQuat']
                fr.append({"t": round(k / 30.0, 3),
                           "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(root, 4).tolist(), "p": np.round(pos, 4).tolist()},
                           "ref": {"q": np.round(pol_q, 4).tolist(), "root": np.round(root, 4).tolist(), "p": np.round(pos, 4).tolist()},
                           "m": {"mpjpe": 0.0, "ncon": int(ncn), "ncon_ref": int(ncn), "h": round(float(h), 3),
                                 "v": round(float(vfk), 3), "tilt": round(float(tlk), 1), "alt": int(nalt)}})
            tagname = '%s_%s' % (tag, tag2)
            data = {"bones": bones, "order": names,
                    "episodes": [{"ckpt": os.path.basename(ckpt) + ' [%s]' % eps[i]['clip_id'][-30:], "clip": "SHAPED " + tag2,
                                  "frames": fr, "summary": {"survival_s": eps[i]['surv_s'], "mpjpe": 0.0, "flight": 0.0}}],
                    "meta": {"built": "eval_shape_sole.py", "note": "shaping PPO on g1gain_sole"}}
            json.dump(data, open(os.path.join(os.path.dirname(HERE), 'Player', tagname + '.json'), 'w'), separators=(',', ':'))
            from make_gif_player import screenshot_frames
            shots = screenshot_frames(tagname, len(fr), step=3)
            imgs = []
            for si, shot in enumerate(shots):
                im = Image.open(shot).convert('RGB'); k = si * 3; f = frames[min(k, len(frames) - 1)]
                dr = ImageDraw.Draw(im)
                dr.rectangle([0, 0, im.width, 22], fill=(10, 10, 20))
                dr.text((8, 5), 't %.2fs | v_fwd %.3f m/s | tilt %.1f deg | ncon %d | h %.3f | gait_alt %d' % (
                    k / 30.0, f[5], f[6], f[4], f[3], f[7]), fill=(255, 220, 120))
                dr.text((8, 26), '%s [%s] shaped  clip %s' % (os.path.basename(ckpt), tag2, eps[i]['clip_id'][-34:]), fill=(190, 230, 255))
                imgs.append(im.convert('P', palette=Image.ADAPTIVE))
            gif = os.path.join(BC, 'gif_%s.gif' % tagname)
            imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
            print('gif %s frames %d | ep %s surv %.2f vfwd %.3f alt %d lift %.3f' % (gif, len(imgs), eps[i]['clip_id'][-30:], eps[i]['surv_s'], eps[i]['vfwd_mean'], eps[i]['alt'], eps[i]['foot_lift']))
            res['gif_' + tag2] = os.path.basename(gif)
    json.dump(res, open(os.path.join(BC, 'eval_%s.json' % tag), 'w'), indent=1)
    print('saved eval_%s.json' % tag)


if __name__ == '__main__':
    main()
