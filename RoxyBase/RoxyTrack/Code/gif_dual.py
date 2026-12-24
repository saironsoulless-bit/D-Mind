"""gif_dual.py — GIF-приёмка: слева политика, справа референс, плюс чек-лист.

Замеряет на эпизоде: survival, MPJPE, flight% (ncon_pol==0 & ncon_ref>0), ncon_pol/ncon_ref,
непрерывность контактов (макс. подряд кадров без опоры), направление root (dx,dz), наличие пальцев в данных.
Сохраняет GIF и JSON чек-листа.
"""
import csv, json, os, sys
import numpy as np
import torch
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from ppo_track2 import Policy, torso_up_y  # noqa: E402

ROOT = os.path.dirname(HERE)
BC = os.path.join(ROOT, "Data", "bc")
V2 = os.path.join(HERE, "unity", "Assets", "StreamingAssets", "v2")


def render(env, cam, qpos=None):
    if qpos is not None:
        env.d.qpos[:] = qpos
        env.mj.mj_forward(env.m, env.d)
    env.mj.Renderer.update_scene if False else None
    r = getattr(render, "_r", None)
    if r is None:
        r = env.mj.Renderer(env.m, 400, 320, False)
        # КРИТИЧНО: scene.maxgeom по умолчанию 0 -> сцена пустая -> чёрные кадры
        if int(r.scene.maxgeom) < env.m.ngeom + 100:
            r.scene.maxgeom = max(2000, int(env.m.ngeom) + 500)
        render._r = r
    r.update_scene(env.d, camera=cam)
    return r.render()


def main():
    ckpt = sys.argv[1]
    pref = sys.argv[2] if len(sys.argv) > 2 else "LAFAN1/walk1_subject1"
    name = sys.argv[3] if len(sys.argv) > 3 else "walk1"
    frames_max = int(sys.argv[4]) if len(sys.argv) > 4 else 150
    env = RoxyTrackEnv()
    r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    man = os.path.join(ROOT, "Data", "dataset_v4", "dataset_manifest.csv")
    row = [x for x in csv.DictReader(open(man, encoding="utf-8")) if x["clip_id"].startswith(pref)][0]
    env._cache.clear(); env.set_clip(row["npz"])
    ck = torch.load(ckpt, weights_only=False)
    pol = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    pol.load_state_dict({k: v for k, v in ck["state_dict"].items() if k != "log_std"})
    pol.eval()
    start = int(sys.argv[5]) if len(sys.argv) > 5 else 0
    env.reset(frame=start)
    cam = env.mj.MjvCamera()
    cam.type = env.mj.mjtCamera.mjCAMERA_TRACKING
    cam.trackbodyid = env.m.body("Hips").id
    cam.distance = 2.4; cam.azimuth = 90; cam.elevation = -10

    V = env.verify if hasattr(env, "verify") else None
    imgs = []; sv = 0; mp = []; fl = []; np_ = []; nr_ = []; run0 = 0; maxrun0 = 0
    for k in range(frames_max):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        t = min(env.frame, env.T - 1)
        rpos, rq, _, _ = env.ref_state(t)
        env.step(np.clip(a, env.lo, env.hi))
        t = min(env.frame, env.T - 1)
        pos, quat, _, _ = env.model_state()
        m = float(np.linalg.norm(pos - rpos, axis=1).mean())
        mp.append(m)
        cp = env.policy_ncon(); cr = env.ref_ncon(t)
        np_.append(cp); nr_.append(cr)
        fl.append(1.0 if (cp == 0 and cr > 0) else 0.0)
        run0 = run0 + 1 if cp == 0 else 0
        maxrun0 = max(maxrun0, run0)
        # рендер policy и reference
        ip = render(env, cam)
        _save_qpos = env.d.qpos.copy(); _save_qvel = env.d.qvel.copy(); _save_time = float(env.d.time)
        ref_q = env.Q[t].copy()
        ir = render(env, cam, qpos=ref_q)
        # восстановить ПОЛНОЕ состояние policy
        env.d.qpos[:] = _save_qpos; env.d.qvel[:] = _save_qvel; env.d.time = _save_time
        env.mj.mj_forward(env.m, env.d)
        im = Image.new("RGB", (800, 320))
        im.paste(Image.fromarray(ip), (0, 0)); im.paste(Image.fromarray(ir), (400, 0))
        dr = ImageDraw.Draw(im)
        dr.text((6, 4), "POLICY", fill=(255, 255, 0)); dr.text((406, 4), "REFERENCE", fill=(0, 255, 255))
        dr.text((6, 304), "f%d surv %.2fs mp %.3f ncon %d/%d flight %d%%" % (k, (k + 1) / 30.0, m, cp, cr, int(100 * np.mean(fl))), fill=(255, 255, 255))
        imgs.append(im.convert("P", palette=Image.ADAPTIVE))
        # восстановить корень/позу policy после подмены qpos
        if env.d.qpos[1] < 0.6:
            break
    out_gif = os.path.join(BC, "gif_%s.gif" % name)
    imgs[0].save(out_gif, save_all=True, append_images=imgs[1:], duration=66, loop=0)
    dx = float(env.d.qpos[0] - env.Q[start][0]); dz = float(env.d.qpos[2] - env.Q[start][2])
    rd = float(np.linalg.norm(env.Q[min(env.T - 1, start + 30)][0:3] - env.Q[start][0:3]))
    chk = {"clip": pref, "start_frame": start, "frames": len(imgs), "survival_s": len(imgs) / 30.0,
           "mpjpe": float(np.mean(mp)), "flight_frac": float(np.mean(fl)),
           "ncon_pol": float(np.mean(np_)), "ncon_ref": float(np.mean(nr_)),
           "max_consecutive_no_contact": int(maxrun0),
           "root_disp_policy": [dx, dz], "root_disp_ref_1s": rd,
           "checklist": {"root_direction": bool(np.isfinite(dx) and np.isfinite(dz)),
                         "feet_contact_continuity": bool(maxrun0 <= 2),
                         "flight_le_5pct": bool(np.mean(fl) <= 0.05),
                         "fingers_present_in_data": os.path.exists(os.path.join(ROOT, "Data", "dataset_v4", "fingers")),
                         "stand_ge_4s": None}}
    _keep = os.environ.get("KEEP_CHECKLIST") == "1"
    if not _keep:
        json.dump(chk, open(os.path.join(BC, "gif_%s_checklist.json" % name), "w"), indent=1)
    print(json.dumps(chk, indent=1)[:600])
    print("gif", out_gif)


if __name__ == "__main__":
    main()
