"""make_capture_gifs.py — честные GIF «POLICY | REFERENCE» для capture-серии (без толчка).

REFERENCE = настоящий референс клипа (env.ref_state(t)), НЕ копия политики.
HUD: t, v (м/с, qvel z), tilt, ncon, alt (счётчик смен single-support сегментов >5 кадров),
MPJPE = среднее |policy−ref| по 21 телу (честная мера расхождения со стойкой-референсом).
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
from PIL import Image, ImageDraw

import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_vel import foot_contacts
from ppo_track2 import torso_up_y
from eval_ramp import load_policy
import ppo_capture_step as C

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc'); PLAYER = os.path.join(ROOT, 'Player')


def record(env, pol, steps=240):
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    fr = []; alt = 0; last = None
    for k in range(steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        lc, rc = foot_contacts(env)
        s = 'L' if (lc and not rc) else ('R' if (rc and not lc) else None)
        if s is not None:
            if s != last and last is not None: alt += 1
            last = s
        t = min(env.frame, env.T - 1)
        rpos, rquat, _, _ = env.ref_state(t)
        pos, quat, tilt, _ = env.model_state()
        mpjpe = float(np.linalg.norm(pos - rpos, axis=1).mean())
        fr.append(dict(pos=np.asarray(pos).copy(), quat=np.asarray(quat).copy(), root=env.d.qpos[0:3].copy(),
                       h=float(env.d.qpos[1]), ncon=int(env.policy_ncon()), v=float(env.d.qvel[2]),
                       tilt=float(tilt), alt=int(alt), mpjpe=mpjpe,
                       rpos=np.asarray(rpos).copy(), rquat=np.asarray(rquat).copy(),
                       ncon_ref=int(env.ref_ncon(t))))
        if env.d.qpos[1] < .6 or torso_up_y(quat) < .80: break
    return fr


def export(tag, ckpt_name, frames, caption, step=3):
    from export_player_data import BODY_BONES, FINGER_BONES
    from roxy_model import NAMES
    from make_gif_player import screenshot_frames

    names = BODY_BONES + FINGER_BONES
    d = json.load(open(os.path.join(PLAYER, 'player_data.json'), encoding='utf-8'))
    bones = d['bones']
    skel = json.load(open(os.path.join(ROOT, 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
    fr = []
    for k, f in enumerate(frames):
        pol_q = np.zeros((len(names), 4), np.float32); pol_q[:, 0] = 1
        ref_q = np.zeros((len(names), 4), np.float32); ref_q[:, 0] = 1
        for qi, nm in enumerate(names):
            if nm in NAMES:
                j = NAMES.index(nm)
                pol_q[qi] = f['quat'][j]; ref_q[qi] = f['rquat'][j]
            elif nm in skel:
                pol_q[qi] = skel[nm]['worldQuat']; ref_q[qi] = skel[nm]['worldQuat']
        fr.append({"t": round((k + 1) / 30.0, 3),
                   "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(f['root'], 4).tolist(),
                              "p": np.round(f['pos'], 4).tolist()},
                   "ref": {"q": np.round(ref_q, 4).tolist(), "root": np.round(f['rpos'][0], 4).tolist(),
                           "p": np.round(f['rpos'], 4).tolist()},
                   "m": {"mpjpe": round(f['mpjpe'], 3), "ncon": f['ncon'], "ncon_ref": f['ncon_ref'],
                         "h": round(f['h'], 3), "v": round(f['v'], 3), "tilt": round(f['tilt'], 1),
                         "alt": int(f['alt'])}})
    data = {"bones": bones, "order": names,
            "episodes": [{"ckpt": ckpt_name, "clip": "stand_work (%s)" % caption, "frames": fr,
                          "summary": {"survival_s": round(len(fr) / 30.0, 2),
                                      "mpjpe": round(float(np.mean([f['mpjpe'] for f in frames])), 3),
                                      "flight": 0.0}}],
            "meta": {"built": "make_capture_gifs.py",
                     "note": "REFERENCE = env.ref_state(t) стойки клипа (не копия политики); "
                             "MPJPE = mean|policy-ref| по 21 телу; alt = смены single-support L/R"}}
    json.dump(data, open(os.path.join(PLAYER, tag + '.json'), 'w'), separators=(',', ':'))

    shots = screenshot_frames(tag, len(fr), step=step)
    imgs = []
    for si, shot in enumerate(shots):
        im = Image.open(shot).convert('RGB'); k = si * step; f = frames[min(k, len(frames) - 1)]
        dr = ImageDraw.Draw(im)
        dr.rectangle([0, 0, im.width, 22], fill=(10, 10, 20))
        dr.text((8, 5), 't %.2fs | v %+.3f m/s | tilt %.1f | ncon %d | alt %d | MPJPE %.3f' % (
            (k + 1) / 30.0, f['v'], f['tilt'], f['ncon'], f['alt'], f['mpjpe']), fill=(255, 220, 120))
        dr.text((8, 26), '%s  %s  surv %.2fs' % (ckpt_name, caption, len(frames) / 30.0), fill=(190, 230, 255))
        imgs.append(im.convert('P', palette=Image.ADAPTIVE))
    gif = os.path.join(BC, 'gif_%s.gif' % tag)
    imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
    print('  gif', gif, 'frames', len(imgs), 'src_frames', len(frames), 'surv', round(len(frames) / 30.0, 2),
          'vfwd', round(float(np.mean([f['v'] for f in frames])), 3), flush=True)
    return gif


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    jobs = [
        # tag, ckpt, caption
        ('capture_t3c_ck51k_walk_attempt', 'ppo_capture_t3c_ck51k.pt', 'WALK ATTEMPT: 3 steps then LEAN (not walking)'),
        ('capture_t3c_final_march', 'ppo_capture_t3c.pt', 'MARCH IN PLACE 8 s (not walking)'),
        ('capture_t3b_final_stand', 'ppo_capture_t3b.pt', 'STAND/MARCH 8 s (capture policy)'),
        ('capture_stage1_stand', 'ppo_capture_step.pt', 'capture stage1: stand 6 s'),
        ('stage2e_walk_baseline', 'ppo_vel_shape_2e_ck200k.pt', 'baseline stage2e: 3-4 steps then lean'),
        ('distill_idle_stand', 'distill_policy.pt', 'distill idle: stand'),
    ]
    only = sys.argv[1:] if len(sys.argv) > 1 else None
    for tag, ck, cap in jobs:
        if only and tag not in only: continue
        pol, _ = load_policy(os.path.join(BC, ck))
        fr = record(env, pol)
        export(tag, ck, fr, cap)
