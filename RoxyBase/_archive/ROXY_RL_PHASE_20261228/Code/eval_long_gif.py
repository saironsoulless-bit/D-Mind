"""eval_long_gif.py — длинный (15 с / 450 шагов) eval + GIF для phase-based политик.

Пишет Player/<tag>.json (для roxy_player.html) и Data/bc/gif_<tag>.gif + eval_<tag>.json.
Метрики: surv, vfwd, dist, tilt, alt (смены опоры), lift, phase_corr, both, frozen.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
_xml = os.environ.get('ROXY_XML', '')
roxy_model.POS_XML = _xml if _xml else os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights
from ppo_vel import foot_contacts, yaw_of

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
PLAYER = os.path.join(os.path.dirname(HERE), 'Player')
T = 1.0


def main(ckpt, tag, save_gif=True, steps=450):
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(ckpt)
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip_15s.npz')); env.reset(frame=0)
    _mat = env.m
    _legmask = None
    if os.environ.get('LEG_ONLY', '0') == '1':
        _names = [_mat.actuator(i).name for i in range(_mat.nu)]
        _legmask = np.array([('_leg_' in n or '_Knee_' in n or '_Foot_' in n) for n in _names], dtype=bool)
        _locked = np.array([env.d.qpos[_mat.jnt_qposadr[int(_mat.actuator_trnid[i, 0])]] for i in range(_mat.nu)], dtype=np.float64)
    vv = []; tt = []; ll = []; alt = 0; last = None; both = 0; pc = []; p0 = env.d.qpos[[0, 2]].copy()
    frames = []; slide_ep = []; prev_g = None; segs = []; cur = None; cnt = 0
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        if _legmask is not None:
            a = np.where(_legmask, a, _locked)
        env.step(np.clip(a, env.lo, env.hi))
        hl, hr = foot_heights(env); ll.append(max(hl, hr))
        # slide: скорость sole-геом в xz для стопы в контакте
        gp = env.d.geom_xpos.copy()
        sv = 0.0
        if prev_g is not None:
            for gi in env._sole:
                nm = env.m.geom(gi).name
                dv = float(np.hypot(gp[gi][0]-prev_g[gi][0], gp[gi][2]-prev_g[gi][2]) / env.dt_ctrl)
                if dv > sv and (('Left' in nm and foot_contacts(env)[0]) or ('Right' in nm and foot_contacts(env)[1])): sv = dv
        prev_g = gp
        slide_ep.append(sv)
        _, quat, tilt, _ = env.model_state(); tt.append(float(tilt))
        yaw = yaw_of(env.d.qpos[3:7])
        vfwd = float(env.d.qvel[0]) * np.sin(yaw) + float(env.d.qvel[2]) * np.cos(yaw)
        vv.append(vfwd)
        lc, rc = foot_contacts(env)
        if lc and rc: both += 1
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None and last is not None and s != last: alt += 1
        if s is not None: last = s
        if s is not None:
            if s == cur: cnt += 1
            else:
                if cur is not None and cnt > 5: segs.append(cur)
                cur = s; cnt = 1
        else:
            if cur is not None and cnt > 5: segs.append(cur)
            cur = None; cnt = 0
        ph = (k / 30.0) % T / T
        pc.append(1.0 if s == ('L' if ph < 0.5 else 'R') else 0.0)
        if save_gif:
            pos, quat2, _, _ = env.model_state()
            frames.append((np.asarray(pos).copy(), np.asarray(quat2).copy(), env.d.qpos[0:3].copy(),
                           float(env.d.qpos[1]), int(env.policy_ncon()), float(vfwd), float(tilt), int(alt)))
        if env.d.qpos[1] < 0.6 or float(tilt) >= 25.0: break
    if cur is not None and cnt > 5: segs.append(cur)
    alt_filt = sum(1 for i in range(1, len(segs)) if segs[i] != segs[i-1]) if len(segs) > 1 else 0
    dist = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0))
    surv = len(vv) / 30.0
    out = dict(ckpt=os.path.basename(ckpt), surv_s=round(surv, 2), vfwd_mean=round(float(np.mean(vv)), 3),
               dist_m=round(dist, 3), tilt_mean=round(float(np.mean(tt)), 1), alt=int(alt),
               foot_lift_max=round(float(np.max(ll)), 3), phase_corr=round(float(np.mean(pc)), 2),
               both=int(both), n=int(len(vv)), slide_mean=round(float(np.mean(slide_ep)), 3),
               slide_max=round(float(np.max(slide_ep)), 3), alt_filt=int(alt_filt))
    print(json.dumps(out, ensure_ascii=False))
    if save_gif:
        from export_player_data import BODY_BONES, FINGER_BONES
        from roxy_model import NAMES
        from PIL import Image, ImageDraw
        names = BODY_BONES + FINGER_BONES
        d = json.load(open(os.path.join(PLAYER, 'player_data.json'), encoding='utf-8'))
        bones = d['bones']; skel = json.load(open(os.path.join(os.path.dirname(HERE), 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
        fr = []
        for k, (pos, quat, root, h, ncn, vfk, tlk, nalt) in enumerate(frames):
            pol_q = np.zeros((len(names), 4), np.float32); pol_q[:, 0] = 1
            for qi, nm in enumerate(names):
                if nm in NAMES: pol_q[qi] = quat[NAMES.index(nm)]
                elif nm in skel: pol_q[qi] = skel[nm]['worldQuat']
            fr.append({"t": round(k / 30.0, 3),
                       "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(root, 4).tolist(), "p": np.round(pos, 4).tolist()},
                       "ref": {"q": np.round(pol_q, 4).tolist(), "root": np.round(root, 4).tolist(), "p": np.round(pos, 4).tolist()},
                       "m": {"mpjpe": 0.0, "ncon": int(ncn), "ncon_ref": int(ncn), "h": round(float(h), 3),
                             "v": round(float(vfk), 3), "tilt": round(float(tlk), 1), "alt": int(nalt)}})
        data = {"bones": bones, "order": names,
                "episodes": [{"ckpt": os.path.basename(ckpt), "clip": "PHASE " + tag, "frames": fr,
                              "summary": {"survival_s": surv, "mpjpe": 0.0, "flight": 0.0}}],
                "meta": {"built": "eval_long_gif.py", "note": "phase-based, one-sided com, 15s"}}
        json.dump(data, open(os.path.join(PLAYER, tag + '.json'), 'w'), separators=(',', ':'))
        from make_gif_player import screenshot_frames
        shots = screenshot_frames(tag, len(fr), step=3)
        imgs = []
        for si, shot in enumerate(shots):
            im = Image.open(shot).convert('RGB'); k = si * 3; f = frames[min(k, len(frames) - 1)]
            dr = ImageDraw.Draw(im)
            dr.rectangle([0, 0, im.width, 22], fill=(10, 10, 20))
            dr.text((8, 5), 't %.2fs | v_fwd %.3f m/s | tilt %.1f deg | ncon %d | h %.3f | gait_alt %d' % (
                k / 30.0, f[5], f[6], f[4], f[3], f[7]), fill=(255, 220, 120))
            dr.text((8, 26), '%s  phase-based  %s  t=%.2fs' % (os.path.basename(ckpt), tag, k / 30.0), fill=(190, 230, 255))
            imgs.append(im.convert('P', palette=Image.ADAPTIVE))
        gif = os.path.join(BC, 'gif_%s.gif' % tag)
        imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
        print('gif', gif, 'frames', len(imgs)); out['gif'] = os.path.basename(gif)
    json.dump(out, open(os.path.join(BC, 'eval_%s.json' % tag), 'w'), indent=1)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else 'long', save_gif=('--nogif' not in sys.argv))
