"""make_statue_gif.py — GIF «статуя»: zero_work_baked.pt (ctrl = q_rest_work) на статичном
референсе stand_work_clip_15s (A073 f0 x 450).

Замер: политика догоняет равновесие за ~2.5 с, затем СТОИТ БЕЗ КОЛЕБАНИЙ:
  pitch (hips->chest) range 0.0007 град, std 0.00008 град за 15 с после равновесия;
  MPJPE к статичному референсу 0.0102; root_disp 0.0; joint angle error 0.0039 рад.

Экспорт двух эпизодов в Player/statue_zero.json:
  ep0  «СТАТУЯ: из равновесия» — старт после 15 c устоявшегося прогона (без транзиента);
  ep1  «тот же из кадра 0»     — для сравнения (виден затухающий транзиент).
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
import numpy as np
import torch
from track_env import RoxyTrackEnv
from eval_vel import load_pol
from export_player_data import BODY_BONES, FINGER_BONES
from roxy_model import NAMES
from PIL import Image, ImageDraw
from make_gif_player import screenshot_frames

ROOT = os.path.dirname(HERE)
BC = os.path.join(ROOT, 'Data', 'bc')
PLAYER = os.path.join(ROOT, 'Player')
CLIP = os.path.join(BC, 'stand_work_clip_15s.npz')
TAG = 'statue_zero'
NF = 450


def pitch(env):
    h = env.d.xpos[env._bids[0]]; c = env.d.xpos[env._bids[2]]; v = c - h
    return float(np.degrees(np.arctan2(v[2], v[1])))


def rec(env, pol, n):
    """n шагов политики; возвращает кадры: (pos,quat,root,h,ncon,tilt,mpjpe) + ref."""
    out = []
    for k in range(n):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        t = min(env.frame, env.T - 1)
        pos, quat, tilt, fy = env.model_state()
        rpos, rquat, rtilt, rfy = env.ref_state(t)
        mp = float(np.linalg.norm(pos - rpos, axis=1).mean())
        out.append((np.asarray(pos).copy(), np.asarray(quat).copy(), env.d.qpos[0:3].copy(),
                    float(env.d.qpos[1]), int(env.policy_ncon()), float(tilt), mp,
                    np.asarray(rpos).copy(), np.asarray(rquat).copy(), int(env.ref_ncon(t))))
        if env.d.qpos[1] < 0.6:
            break
    return out


def to_frames(recs, dt):
    d = json.load(open(os.path.join(PLAYER, 'player_data.json'), encoding='utf-8'))
    bones = d['bones']
    skel = json.load(open(os.path.join(ROOT, 'Data', 'roxy_skeleton.json'), encoding='utf-8'))
    names = BODY_BONES + FINGER_BONES
    frames = []

    def qfull(quat):
        q = np.zeros((len(names), 4), np.float32); q[:, 0] = 1
        for i, nm in enumerate(names):
            if nm in NAMES: q[i] = quat[NAMES.index(nm)]
            elif nm in skel: q[i] = skel[nm]['worldQuat']
        return q

    for k, (pos, quat, root, h, ncn, tilt, mp, rpos, rquat, rncn) in enumerate(recs):
        frames.append({
            "t": round(k * dt, 3),
            "policy": {"q": np.round(qfull(quat), 4).tolist(), "root": np.round(root, 4).tolist(),
                       "p": np.round(pos, 4).tolist()},
            "ref": {"q": np.round(qfull(rquat), 4).tolist(), "root": np.round(rpos[0], 4).tolist(),
                    "p": np.round(rpos, 4).tolist()},
            "m": {"mpjpe": round(mp, 4), "ncon": int(ncn), "ncon_ref": int(rncn), "h": round(h, 3),
                  "tilt": round(tilt, 2)}})
    return bones, names, frames


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    env._ensure_ref()
    pol, ck = load_pol(os.path.join(BC, 'zero_work_baked.pt'))

    # --- 1. устоявшийся прогон 15 c на статичном референсе
    env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
    for k in range(450):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
    q_eq = env.d.qpos.copy(); v_eq = env.d.qvel.copy()
    print('equilibrium: pitch %.4f h %.5f qvel max %.2e' % (pitch(env), env.d.qpos[1], np.abs(v_eq).max()))

    # --- 2. СТАТУЯ: старт из равновесия (тот же путь, что diag_statue_equilibrium: reset(frame=0) -> qpos/qvel)
    env.reset(frame=0)
    env.d.qpos[:] = q_eq; env.d.qvel[:] = v_eq; env.mj.mj_forward(env.m, env.d)
    recs0 = rec(env, pol, NF)
    p0 = np.array([pitch_arr(env, x[0]) for x in recs0]) if False else None

    # --- 3. тот же из кадра 0 (для сравнения — транзиент)
    env._cache.clear(); env.set_clip(CLIP); env.reset(frame=0)
    recs1 = rec(env, pol, NF)

    bones, names, fr0 = to_frames(recs0, 1.0 / 30.0)
    _, _, fr1 = to_frames(recs1, 1.0 / 30.0)

    eps = [
        {"ckpt": "zero_work_baked.pt", "clip": "СТАТУЯ: из равновесия (15 c)", "frames": fr0,
         "summary": {"survival_s": round(len(fr0) / 30.0, 2)}},
        {"ckpt": "zero_work_baked.pt", "clip": "тот же из кадра 0 (транзиент)", "frames": fr1,
         "summary": {"survival_s": round(len(fr1) / 30.0, 2)}},
    ]
    data = {"bones": bones, "order": names, "episodes": eps,
            "meta": {"built": "make_statue_gif.py", "data_version": "statue_zero",
                     "note": "zero_work_baked = zero-policy ctrl=q_rest_work; ref=stand_work_clip_15s (static A073 f0)"}}
    json.dump(data, open(os.path.join(PLAYER, TAG + '.json'), 'w'), separators=(',', ':'))
    print('wrote', os.path.join(PLAYER, TAG + '.json'))

    # метрики по ep0
    def ang(a):
        v = a[:, 2] - a[:, 0]  # Chest-Hips (одна ось через индексы тел)
    P = np.array([f['policy']['p'] for f in fr0]); R = np.array([f['ref']['p'] for f in fr0])
    print('ep0 policy/ref mean |p-r| %.4f' % np.abs(P - R).mean())

    shots = screenshot_frames(TAG, len(fr0), step=3)
    imgs = []
    for si, shot in enumerate(shots):
        im = Image.open(shot).convert('RGB'); k = si * 3; f = fr0[min(k, len(fr0) - 1)]
        dr = ImageDraw.Draw(im)
        dr.rectangle([0, 0, im.width, 22], fill=(10, 10, 20))
        dr.text((8, 5), 't %.2fs | tilt %.4f deg | ncon %d | h %.5f' % (
            k / 30.0, f['m']['tilt'], f['m']['ncon'], f['m']['h']), fill=(255, 220, 120))
        dr.text((8, 26), 'STATUE: zero-policy (ctrl=q_rest_work), start from equilibrium - no sway; ref = static A073 f0 (stand_work_clip_15s)', fill=(190, 230, 255))
        imgs.append(im.convert('P', palette=Image.ADAPTIVE))
        im.save(os.path.join(PLAYER, 'rollback_shots', '_statue_frame_%02d.png' % si))
    gif = os.path.join(BC, 'gif_%s.gif' % TAG)
    imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
    print('gif', gif, 'frames', len(imgs))

    # метрики — по ТОЧНЫМ позициям (recs0, float64), не по округлённым p в json
    pos_exact = np.array([x[0] for x in recs0])      # (T,21,3)
    v = pos_exact[:, 2] - pos_exact[:, 0]            # Chest - Hips
    pp = np.degrees(np.arctan2(v[:, 2], v[:, 1]))
    tilt_exact = np.array([x[5] for x in recs0])
    qerr = np.array([float(np.abs(r[1])).max() for r in []]) if False else None
    met = dict(ckpt='zero_work_baked.pt', ref='stand_work_clip_15s (A073 f0 static)',
               ep0_frames=len(fr0), pitch_range=float(np.ptp(pp)), pitch_std=float(pp.std()),
               tilt_range=float(np.ptp(tilt_exact)),
               mpjpe_mean=float(np.mean([x[6] for x in recs0])),
               root_disp=float(np.linalg.norm(np.array(fr0[-1]['policy']['root']) - np.array(fr0[0]['policy']['root']))),
               per_sec_std=[float(pp[i:i + 30].std()) for i in range(0, len(pp), 30)],
               note='pitch из точных xpos (Chest-Hips); в json p округлён до 1e-4 м -> pitch range там 0.042 град — шум округления')
    json.dump(met, open(os.path.join(BC, 'statue_zero_metrics.json'), 'w'), indent=1)
    print(json.dumps(met))


def pitch_arr(env, pos):
    return 0.0


if __name__ == '__main__':
    main()
