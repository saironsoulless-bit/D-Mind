"""make_gif.py — GIF-приёмка эпизода: offscreen-рендер MuJoCo → PNG → GIF.

usage: python make_gif.py <ckpt> [clip_prefix] [out.gif] [max_frames]
Рендерит детерминированную политику на заданном клипе (по умолчанию walk1, старт с кадра 0),
ставит камеру сбоку, рисует 30 fps, формат GIF (каждый 2-й кадр для размера).
"""
import os, sys
import numpy as np
import torch

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from ppo_track2 import Policy, torso_up_y  # noqa: E402
from PIL import Image  # noqa: E402

ROOT = os.path.dirname(HERE)


def main():
    ckpt = sys.argv[1]
    pref = sys.argv[2] if len(sys.argv) > 2 else "LAFAN1/walk1_subject1"
    out = sys.argv[3] if len(sys.argv) > 3 else os.path.join(ROOT, "Data", "bc", "walk1.gif")
    max_frames = int(sys.argv[4]) if len(sys.argv) > 4 else 120
    env = RoxyTrackEnv()
    r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    import csv
    man = os.path.join(ROOT, "Data", "dataset_v4", "dataset_manifest.csv")
    row = [x for x in csv.DictReader(open(man, encoding="utf-8")) if x["clip_id"].startswith(pref)][0]
    env._cache.clear(); env.set_clip(row["npz"])
    ck = torch.load(ckpt, weights_only=False)
    pol = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    pol.load_state_dict({k: v for k, v in ck["state_dict"].items() if k != "log_std"})
    pol.eval()
    env.reset(frame=0)
    renderer = env.mj.Renderer(env.m, 480, 360, False)
    cam = env.mj.MjvCamera()
    cam.type = env.mj.mjtCamera.mjCAMERA_TRACKING
    cam.trackbodyid = env.m.body("Hips").id
    cam.distance = 2.6; cam.azimuth = 90; cam.elevation = -12
    frames = []
    for k in range(max_frames):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        renderer.update_scene(env.d, camera=cam)
        img = renderer.render()
        frames.append(Image.fromarray(img).convert("P", palette=Image.ADAPTIVE))
        if env.d.qpos[1] < 0.6:
            break
    dur = int(1000 / 15)
    frames[0].save(out, save_all=True, append_images=frames[1:], duration=dur, loop=0)
    print("gif saved", out, "frames", len(frames), "survival_s", round(len(frames) / 30.0, 2))


if __name__ == "__main__":
    main()
