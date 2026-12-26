"""eval_torque_vel.py — оценка torque-политики (ppo_torque_vel*.pt) на 21 walking-клипе + GIF best/med с HUD.

Политика = residual момента поверх PD-базы gate_policy: τ = clip(a·max_tau + kp(gate(obs)−q) − kv·qd, ±max_tau).
Критерий приказа (4): surv > 2 с — подтверждение, что дело в актуаторе.
"""
import sys, json, os, argparse
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import torch
from torque_env import TorqueEnv
from bc_train_fast import Policy
from ppo_torque_vel import TorqueVelRoll, OBS_DIM, SUBSTEPS
from eval_vel import load_pol

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC = os.path.join(ROOT, 'Data', 'bc'); PLAYER = os.path.join(ROOT, 'Player')


def load_torque(path):
    ck = torch.load(path, weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if not k.startswith('log_std')}, strict=False)
    pol.eval(); return pol, ck


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('ckpt'); ap.add_argument('--tag', default='torque'); ap.add_argument('--gif', type=int, default=1)
    ap.add_argument('--n_ep', type=int, default=21); ap.add_argument('--substeps', type=int, default=SUBSTEPS)
    a = ap.parse_args()
    env = TorqueEnv(); env.n_substeps = a.substeps; env.m.opt.timestep = env.dt_ctrl / a.substeps
    r = env.ensure_reflex(True, True); r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_torque(a.ckpt)
    gpol, _ = load_pol(os.path.join(BC, 'gate_policy.pt'))
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows = [{'clip_id': c['clip_id'], 'npz': c['npz'], 'dataset': c['dataset']} for c in cands]
    rng = np.random.default_rng(7)
    roll = TorqueVelRoll(env, rows, rng, gpol, gpol, env.kp_pd, env.kd_pd, env.max_tau)
    eps = []; tr = {}
    for i in range(a.n_ep):
        row = rows[i % len(rows)]
        ob = roll.reset([row])
        vv = []; tt = []; hs = []; ncs = []; frames = []
        while True:
            with torch.no_grad():
                mu = pol(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
            ob, rew, term, trunc, info = roll.step(np.clip(mu, -1.0, 1.0), ob)
            vv.append(info['vfwd']); tt.append(info['tilt']); hs.append(info['h'])
            ncs.append(env.policy_ncon())
            if a.gif and i < len(rows):
                pos, quat, _, _ = env.model_state()
                frames.append((np.asarray(pos).copy(), np.asarray(quat).copy(), env.d.qpos[0:3].copy(), float(env.d.qpos[1]),
                               int(env.policy_ncon()), float(info['vfwd']), float(info['tilt']), int(info['n_alt'])))
            if term or trunc:
                break
        surv = len(vv) / 30.0
        d = float(np.linalg.norm(env.d.qpos[[0, 2]] - roll.pos0))
        eps.append(dict(clip_id=row['clip_id'][-44:], surv_s=round(surv, 2), vfwd_mean=round(float(np.mean(vv)), 3),
                        tilt_mean=round(float(np.mean(tt)), 1), dist_m=round(d, 3), alt=int(info['n_alt']),
                        gait_cycle=bool(info['gait_cycle']), h_min=round(float(np.min(hs)), 3), frozen=bool(surv > 1.5 and d < 0.05)))
        if frames: tr[i] = frames
    sv = np.mean([x['surv_s'] for x in eps]); vf = np.mean([x['vfwd_mean'] for x in eps])
    tl = np.mean([x['tilt_mean'] for x in eps]); gc = np.mean([x['gait_cycle'] for x in eps]); ds = np.mean([x['dist_m'] for x in eps])
    print('N=%d | surv %.2f | vfwd %.3f | tilt %.1f | gait_cycle_frac %.2f | dist %.2f' % (a.n_ep, sv, vf, tl, gc, ds))
    print('CRITERION (surv>2.0): %d/%d ; full (5s, .5, gait, tilt<=15): %d/%d' % (
        sum(1 for x in eps if x['surv_s'] > 2.0), a.n_ep,
        sum(1 for x in eps if x['surv_s'] >= 4.99 and x['vfwd_mean'] >= 0.5 and x['gait_cycle'] and x['tilt_mean'] <= 15), a.n_ep))
    res = dict(ckpt=os.path.basename(a.ckpt), n=a.n_ep, surv_mean=round(float(sv), 2), vfwd_mean=round(float(vf), 3),
               tilt_mean=round(float(tl), 1), gait_cycle_frac=round(float(gc), 2), dist_mean=round(float(ds), 3),
               gt2=sum(1 for x in eps if x['surv_s'] > 2.0), episodes=eps)
    if a.gif and tr:
        from export_player_data import BODY_BONES, FINGER_BONES
        from roxy_model import NAMES
        from PIL import Image, ImageDraw
        names = BODY_BONES + FINGER_BONES
        d = json.load(open(os.path.join(PLAYER, 'player_data.json'), encoding='utf-8'))
        bones = d['bones']; skel = json.load(open(os.path.join(ROOT, 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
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
            tagname = '%s_%s' % (a.tag, tag2)
            data = {"bones": bones, "order": names, "episodes": [{"ckpt": os.path.basename(a.ckpt) + ' [%s]' % eps[i]['clip_id'][-30:],
                    "clip": "TORQUE " + tag2, "frames": fr, "summary": {"survival_s": eps[i]['surv_s'], "mpjpe": 0.0, "flight": 0.0}}],
                    "meta": {"built": "eval_torque_vel.py", "note": "torque actuators, residual over gate-PD"}}
            json.dump(data, open(os.path.join(PLAYER, tagname + '.json'), 'w'), separators=(',', ':'))
            from make_gif_player import screenshot_frames
            shots = screenshot_frames(tagname, len(fr), step=3)
            imgs = []
            for si, shot in enumerate(shots):
                im = Image.open(shot).convert('RGB'); k = si * 3; f = frames[min(k, len(frames) - 1)]
                dr = ImageDraw.Draw(im)
                dr.rectangle([0, 0, im.width, 22], fill=(10, 10, 20))
                dr.text((8, 5), 't %.2fs | v_fwd %.3f m/s | tilt %.1f deg | ncon %d | h %.3f | gait_alt %d' % (
                    k / 30.0, f[5], f[6], f[4], f[3], f[7]), fill=(255, 220, 120))
                dr.text((8, 26), '%s [%s] torque  clip %s' % (os.path.basename(a.ckpt), tag2, eps[i]['clip_id'][-34:]), fill=(190, 230, 255))
                imgs.append(im.convert('P', palette=Image.ADAPTIVE))
            gif = os.path.join(BC, 'gif_%s.gif' % tagname)
            imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
            print('gif %s frames %d | ep %s surv %.2f vfwd %.3f alt %d' % (gif, len(imgs), eps[i]['clip_id'][-30:], eps[i]['surv_s'], eps[i]['vfwd_mean'], eps[i]['alt']))
            res['gif_' + tag2] = os.path.basename(gif)
    json.dump(res, open(os.path.join(BC, 'eval_%s.json' % a.tag), 'w'), indent=1)
    print('saved eval_%s.json' % a.tag)


if __name__ == '__main__':
    main()
