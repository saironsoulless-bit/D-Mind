"""eval_shape_stand_gif.py — детальная оценка shaped/stage2 политики на обучающей стойке (stand_work_clip)
+ GIF. Метрики: surv, vfwd, dist, foot lift (max по стопам), контакты/смена опоры, tilt.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from eval_shape_sole import foot_heights

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
PLAYER = os.path.join(os.path.dirname(HERE), 'Player')


def run(env, pol, clip, record=False):
    env._cache.clear(); env.set_clip(clip); env.reset(frame=0)
    vv = []; tt = []; lifts = []; cont = []; alt = 0; last = None; lonly = 0; ronly = 0; frames = []
    p0 = env.d.qpos[[0, 2]].copy()
    for k in range(150):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        hl, hr = foot_heights(env)
        lifts.append(max(hl, hr)); vv.append(float(env.d.qvel[0]) if False else 0.0)
        _, quat, tilt, _ = env.model_state(); tt.append(float(tilt))
        # forward velocity: yaw around up=y
        w, x, y, z = env.d.qpos[3:7]
        yaw = float(np.arctan2(2 * (w * y + x * z), 1 - 2 * (y * y + z * z)))
        vfwd = float(env.d.qvel[0]) * np.sin(yaw) + float(env.d.qvel[2]) * np.cos(yaw)
        vv[-1] = vfwd
        lc = hl < 0.005; rc = hr < 0.005
        if lc and not rc: lonly += 1
        if rc and not lc: ronly += 1
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None and last is not None and s != last: alt += 1
        if s is not None: last = s
        cont.append((int(lc), int(rc)))
        if record:
            pos, quat2, _, _ = env.model_state()
            frames.append((np.asarray(pos).copy(), np.asarray(quat2).copy(), env.d.qpos[0:3].copy(), float(env.d.qpos[1]),
                           int(env.policy_ncon()), float(vfwd), float(tilt), int(alt)))
        if env.d.qpos[1] < 0.6: break
    dist = float(np.linalg.norm(env.d.qpos[[0, 2]] - p0))
    out = dict(surv_s=round(len(vv) / 30.0, 2), vfwd_mean=round(float(np.mean(vv)), 3), dist_m=round(dist, 3),
               tilt_mean=round(float(np.mean(tt)), 1), foot_lift_max=round(float(np.max(lifts)), 3),
               foot_lift_mean=round(float(np.mean(lifts)), 3), alt=alt, lonly=lonly, ronly=ronly,
               both=sum(1 for c in cont if c == (1, 1)), none=sum(1 for c in cont if c == (0, 0)))
    return out, frames


def main():
    ckpt = sys.argv[1] if len(sys.argv) > 1 else os.path.join(BC, 'ppo_vel_shape_stage2.pt')
    tag = sys.argv[2] if len(sys.argv) > 2 else 'stage2_stand'
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    pol, ck = load_pol(ckpt)
    clip = os.path.join(BC, 'stand_work_clip.npz')
    out, frames = run(env, pol, clip, record=True)
    print('STAND clip eval:', json.dumps(out), flush=True)
    res = dict(ckpt=os.path.basename(ckpt), stand=out)
    if frames:
        from export_player_data import BODY_BONES, FINGER_BONES
        from roxy_model import NAMES
        from PIL import Image, ImageDraw
        names = BODY_BONES + FINGER_BONES
        d = json.load(open(os.path.join(PLAYER, 'player_data.json'), encoding='utf-8'))
        bones = d['bones']; skel = json.load(open(os.path.join(os.path.dirname(HERE), 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
        fr = []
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
        data = {"bones": bones, "order": names,
                "episodes": [{"ckpt": os.path.basename(ckpt), "clip": "stage2e MVP: perestupaniya (ne hodba)", "frames": fr,
                              "summary": {"survival_s": out['surv_s'], "mpjpe": 0.0, "flight": 0.0}}],
                "meta": {"built": "eval_shape_stand_gif.py", "data_version": "stage2e_mvp", "note": "stage2e MVP rollback (d9a50780): perestupaniya/kachanie, NE hodba"}}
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
            dr.text((8, 26), '%s  stage2e MVP: perestupaniya/kachanie - NE HODBA  t=%.2fs' % (os.path.basename(ckpt), k / 30.0), fill=(190, 230, 255))
            imgs.append(im.convert('P', palette=Image.ADAPTIVE))
        gif = os.path.join(BC, 'gif_%s.gif' % tag)
        imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
        print('gif', gif, 'frames', len(imgs))
        res['gif'] = os.path.basename(gif)
    json.dump(res, open(os.path.join(BC, 'eval_%s.json' % tag), 'w'), indent=1)
    print('saved eval_%s.json' % tag)


if __name__ == '__main__':
    main()
