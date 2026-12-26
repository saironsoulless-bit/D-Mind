"""g1_evidence.py — артефакты контрольного эксперимента G1: GIF роллаута + график кривых обучения (PIL).

Без matplotlib: рисуем сторону (вид сбоку, x-z) по позициям тел G1: pelvis, torso, бёдра, голени, стопы, руки.
HUD: t, vfwd, tilt, h, ncon, шаги.
"""
import sys, json, os
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import torch
from PIL import Image, ImageDraw
from g1_env import G1Env
from g1_ppo import MLP

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC = os.path.join(ROOT, 'Data', 'bc')

BODY_NAMES = ['pelvis', 'torso_link', 'left_hip_pitch_link', 'left_knee_link', 'left_ankle_pitch_link',
              'left_ankle_roll_link', 'right_hip_pitch_link', 'right_knee_link', 'right_ankle_pitch_link',
              'right_ankle_roll_link', 'left_shoulder_pitch_link', 'left_elbow_link', 'left_wrist_roll_link',
              'right_shoulder_pitch_link', 'right_elbow_link', 'right_wrist_roll_link']


def _has_body(env, n):
    try:
        return bool(env.m.body(n).id >= 0)
    except Exception:
        return False


def rollout(env, actor, frames_max=150):
    ob = env.reset(); rec = []
    for k in range(frames_max):
        with torch.no_grad():
            a = actor(torch.as_tensor(ob[None], dtype=torch.float32)).numpy()[0]
        ob = env.step(a)
        i = env.info()
        rec.append(dict(t=k / 30.0, h=i['h'], tilt=i['tilt'], vfwd=i['vfwd'], qpos=env.d.qpos.copy(),
                        x=float(env.d.qpos[0]), z=float(env.d.qpos[2]),
                        bodies={n: env.d.xpos[env.m.body(n).id].copy().tolist() for n in BODY_NAMES if _has_body(env, n)},
                        ncon=int(env.d.ncon)))
        if i['h'] < 0.5 or i['tilt'] >= 60.0:
            break
    return rec


def draw_frame(f, W=900, H=620):
    im = Image.new('RGB', (W, H), (14, 16, 24)); dr = ImageDraw.Draw(im)
    bx = f['bodies'].get('pelvis', [0, 0, 1]); cx = bx[0]; cz = bx[2]
    scale = 300.0 / 0.9  # px per meter
    def P(p):
        return (int(W * 0.5 + (p[0] - cx) * scale), int(H * 0.72 - (p[1] - 0.5) * scale))
    dr.line([(0, int(H * 0.72 + 0.45 * scale)), (W, int(H * 0.72 + 0.45 * scale))], fill=(70, 80, 100), width=2)
    segs = [('pelvis', 'torso_link'), ('pelvis', 'left_hip_pitch_link'), ('left_hip_pitch_link', 'left_knee_link'),
            ('left_knee_link', 'left_ankle_pitch_link'), ('left_ankle_pitch_link', 'left_ankle_roll_link'),
            ('pelvis', 'right_hip_pitch_link'), ('right_hip_pitch_link', 'right_knee_link'),
            ('right_knee_link', 'right_ankle_pitch_link'), ('right_ankle_pitch_link', 'right_ankle_roll_link'),
            ('torso_link', 'left_shoulder_pitch_link'), ('left_shoulder_pitch_link', 'left_elbow_link'),
            ('left_elbow_link', 'left_wrist_roll_link'), ('torso_link', 'right_shoulder_pitch_link'),
            ('right_shoulder_pitch_link', 'right_elbow_link'), ('right_elbow_link', 'right_wrist_roll_link'),
            ('torso_link', 'waist_yaw_link')]
    for a, b in segs:
        if a in f['bodies'] and b in f['bodies']:
            col = (255, 209, 102) if 'left' in (a + b) else (76, 201, 240)
            dr.line([P(f['bodies'][a]), P(f['bodies'][b])], fill=col, width=5)
    for g in (15, 16, 19, 20):  # foot geoms
        pass
    dr.rectangle([0, 0, W, 40], fill=(8, 10, 18))
    dr.text((8, 6), 'G1 control (Menagerie, our PPO)  t %.2fs' % f['t'], fill=(255, 255, 255))
    dr.text((8, 22), 'vfwd %.3f m/s  tilt %.1f deg  h %.3f  ncon %d  x %.2f m' % (f['vfwd'], f['tilt'], f['h'], f['ncon'], f['x']),
            fill=(255, 220, 120))
    return im


def main():
    ck = torch.load(os.path.join(BC, 'g1_ppo.pt'), weights_only=False)
    env = G1Env(alpha=ck['alpha'])
    actor = MLP(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256)); actor.load_state_dict(ck['state_dict']); actor.eval()
    rec = rollout(env, actor)
    print('rollout frames', len(rec), 'surv %.2f' % (len(rec) / 30))
    imgs = [draw_frame(f).convert('P', palette=Image.ADAPTIVE) for f in rec[::1]]
    if len(imgs) > 42:
        idx = np.linspace(0, len(imgs) - 1, 42).astype(int); imgs = [imgs[i] for i in idx]
    gif = os.path.join(BC, 'gif_g1_control.gif')
    imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=80, loop=0)
    print('gif', gif, 'frames', len(imgs), 'size', Image.open(gif).size)

    # --- chart: slices G1 vs Roxy ---
    g1 = json.load(open(os.path.join(BC, 'g1_ppo_slices.json')))
    r_vel = json.load(open(os.path.join(BC, 'ppo_vel_slices.json')))
    r_norm = json.load(open(os.path.join(BC, 'ppo_vel_norm_slices.json')))
    r_res = json.load(open(os.path.join(BC, 'ppo_vel_res_slices.json')))
    r_tq = json.load(open(os.path.join(BC, 'ppo_torque_vel_slices.json')))
    W, H = 1000, 420
    im = Image.new('RGB', (W, H), (16, 18, 26)); dr = ImageDraw.Draw(im)
    dr.text((40, 10), 'G1 (Menagerie) vs Roxy — same PPO/velocity-reward: vfwd (left) and survival (right)', fill=(230, 235, 245))
    def curve(pts, x0, y0, w, h, vmax, col, label=None):
        if not pts: return
        xy = [(x0 + w * p[0] / 400000.0, y0 + h - h * min(p[1], vmax) / vmax) for p in pts]
        dr.line(xy, fill=col, width=3)
        for p in xy: dr.ellipse([p[0] - 3, p[1] - 3, p[0] + 3, p[1] + 3], fill=col)
    # left: vfwd
    x0, y0, w, h = 60, 70, 380, 290
    dr.rectangle([x0, y0, x0 + w, y0 + h], outline=(70, 80, 100))
    for v in (0.0, 0.25, 0.5, 0.75, 1.0):
        yy = y0 + h - h * v / 1.0
        dr.line([(x0, yy), (x0 + w, yy)], fill=(40, 46, 60))
        dr.text((x0 - 34, yy - 6), '%.2f' % v, fill=(160, 170, 190))
    dr.text((x0, y0 - 18), 'vfwd, m/s (target 0.5)', fill=(210, 220, 235))
    sets = [(g1, 'G1 control', (255, 215, 90)), (r_vel, 'Roxy pure-velocity', (120, 140, 180)),
            (r_norm, 'Roxy normalized (q_work)', (130, 180, 130)), (r_res, 'Roxy residual-q', (190, 140, 220)),
            (r_tq, 'Roxy torque', (240, 130, 110))]
    for data, lab, col in sets:
        curve([(s['step'], s['vfwd_mean']) for s in data], x0, y0, w, h, 1.0, col, lab)
    ly = y0 + 60
    for data, lab, col in sets:
        dr.line([(x0 + w + 14, ly), (x0 + w + 36, ly)], fill=col, width=4); dr.text((x0 + w + 42, ly - 6), lab, fill=(210, 220, 235)); ly += 20
    # right: survival
    x0b = 600
    dr.rectangle([x0b, y0, x0b + w, y0 + h], outline=(70, 80, 100))
    for v in (0.0, 1.0, 2.0, 3.0, 4.0, 5.0):
        yy = y0 + h - h * v / 5.0
        dr.line([(x0b, yy), (x0b + w, yy)], fill=(40, 46, 60)); dr.text((x0b - 24, yy - 6), '%.0f' % v, fill=(160, 170, 190))
    dr.text((x0b, y0 - 18), 'survival, s', fill=(210, 220, 235))
    for data, lab, col in sets:
        curve([(s['step'], s['surv_mean']) for s in data], x0b, y0, w, h, 5.0, col)
    # legend G1
    out = os.path.join(BC, 'g1_control_chart.png'); im.save(out); print('chart', out)


if __name__ == '__main__':
    main()
