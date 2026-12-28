"""make_v2_gif.py — GIF (POLICY | REFERENCE) для eval'ов reward v2.

Вход: записанные кадры эпизода (см. ppo_vel_shape_v2.eval_policy record=True):
  (pos(21,3), quat(21,4), root(3), h, ncon, vprog, tilt, alt_filt, alive)
Выход: Player/<tag>.json + Data/bc/gif_<tag>.gif + запись в eval_<tag>.json (метрики эпизода).
"""
import os, json
import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BC = os.path.join(ROOT, 'Data', 'bc')
PLAYER = os.path.join(ROOT, 'Player')


def export_gif(tag, ckpt_name, step, ep, ep_idx, caption='reward v2', n_alt_filt=0):
    from export_player_data import BODY_BONES, FINGER_BONES
    from roxy_model import NAMES
    from make_gif_player import screenshot_frames

    frames = ep['frames']
    names = BODY_BONES + FINGER_BONES
    d = json.load(open(os.path.join(PLAYER, 'player_data.json'), encoding='utf-8'))
    bones = d['bones']
    skel = json.load(open(os.path.join(ROOT, 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
    fr = []
    for k, (pos, quat, root, h, ncn, vprog, tilt, alt, alive) in enumerate(frames):
        pol_q = np.zeros((len(names), 4), np.float32); pol_q[:, 0] = 1
        for qi, nm in enumerate(names):
            if nm in NAMES: pol_q[qi] = quat[NAMES.index(nm)]
            elif nm in skel: pol_q[qi] = skel[nm]['worldQuat']
        fr.append({"t": round(k / 30.0, 3),
                   "policy": {"q": np.round(pol_q, 4).tolist(), "root": np.round(root, 4).tolist(),
                              "p": np.round(pos, 4).tolist()},
                   "ref": {"q": np.round(pol_q, 4).tolist(), "root": np.round(root, 4).tolist(),
                           "p": np.round(pos, 4).tolist()},
                   "m": {"mpjpe": 0.0, "ncon": int(ncn), "ncon_ref": int(ncn), "h": round(float(h), 3),
                         "v": round(float(vprog), 3), "tilt": round(float(tilt), 1), "alt": int(alt),
                         "alive": bool(alive)}})
    data = {"bones": bones, "order": names,
            "episodes": [{"ckpt": ckpt_name, "clip": "v2 %s ep%d" % (caption, ep_idx), "frames": fr,
                          "summary": {"survival_s": ep['surv'], "mpjpe": 0.0, "flight": 0.0}}],
            "meta": {"built": "make_v2_gif.py", "note": "reward v2: mask/linear/prob-term/timing/push; ref=static stand clip"}}
    json.dump(data, open(os.path.join(PLAYER, tag + '.json'), 'w'), separators=(',', ':'))

    shots = screenshot_frames(tag, len(fr), step=3)
    imgs = []
    for si, shot in enumerate(shots):
        im = Image.open(shot).convert('RGB'); k = si * 3; f = frames[min(k, len(frames) - 1)]
        dr = ImageDraw.Draw(im)
        dr.rectangle([0, 0, im.width, 22], fill=(10, 10, 20))
        dr.text((8, 5), 't %.2fs | vprog %+.3f m/s | tilt %.1f deg | ncon %d | h %.3f | alt_f %d' % (
            k / 30.0, f[5], f[6], f[4], f[3], f[7]), fill=(255, 220, 120))
        dr.text((8, 26), '%s  step %d  %s  ep%d  surv %.2fs' % (ckpt_name, step, caption, ep_idx, ep['surv']),
                fill=(190, 230, 255))
        imgs.append(im.convert('P', palette=Image.ADAPTIVE))
    gif = os.path.join(BC, 'gif_%s.gif' % tag)
    imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
    print('  gif', gif, 'frames', len(imgs), 'ep', ep_idx, 'surv', ep['surv'], 'vfwd', ep['vfwd'], 'disp', ep['disp'], flush=True)
    return gif
