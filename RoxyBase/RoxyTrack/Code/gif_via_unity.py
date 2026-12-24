"""gif_via_unity.py — экспорт GIF через Unity-плеер (MuJoCo headless GL недоступен).

Пишет 21-костный world-mode bin (stride = 21*4+3, xyzw) для:
  clip 3 (LAFAN1_walk1_subject1) — rollout политики (тот же чекпоинт, старт с 0)
  clip 7 (Bandai_walk_normal_001) — референс того же клипа
Затем плеер RoxyTrackV2.exe снимает кадры (-shot -clip <i> -frame <f>), собираем GIF 50/50.
"""
import csv, os, subprocess, sys
import numpy as np
import torch
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from roxy_model import NAMES  # noqa: E402
from ppo_track2 import Policy  # noqa: E402

ROOT = os.path.dirname(HERE)
BC = os.path.join(ROOT, "Data", "bc")
V2 = os.path.join(HERE, "unity", "Assets", "StreamingAssets", "v2")
EXE = os.path.join(ROOT, "Player", "RoxyTrackV2.exe")


def write_bin(path, quat_wxyz, root_pos):
    """quat_wxyz (T,21,4) -> bin xyzw, stride=21*4+3."""
    T = quat_wxyz.shape[0]
    q = quat_wxyz[:, :, [1, 2, 3, 0]].astype(np.float32)      # wxyz -> xyzw
    rows = np.concatenate([q.reshape(T, -1), root_pos.astype(np.float32)], axis=1)
    with open(path, "wb") as f:
        np.array([T, 21], dtype=np.int32).tofile(f)
        rows.astype(np.float32).tofile(f)


def main():
    ckpt = sys.argv[1]
    step = int(sys.argv[2]) if len(sys.argv) > 2 else 6
    maxf = int(sys.argv[3]) if len(sys.argv) > 3 else 150
    env = RoxyTrackEnv()
    r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    man = os.path.join(ROOT, "Data", "dataset_v4", "dataset_manifest.csv")
    row = [x for x in csv.DictReader(open(man, encoding="utf-8"))
           if x["clip_id"].startswith("LAFAN1/walk1_subject1")][0]
    env._cache.clear(); env.set_clip(row["npz"])
    ck = torch.load(ckpt, weights_only=False)
    pol = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    pol.load_state_dict({k: v for k, v in ck["state_dict"].items() if k != "log_std"})
    pol.eval()
    env.reset(frame=0)
    pq = []; pr = []; rq = []; rr = []
    T = 0
    for k in range(maxf):
        t = min(env.frame, env.T - 1)
        ppos, pquat, _, _ = env.model_state()          # policy state (wxyz)
        rpos, rquat, _, _ = env.ref_state(t)
        pq.append(pquat.copy()); pr.append(env.d.qpos[0:3].copy())
        rq.append(np.asarray(rquat)); rr.append(np.asarray(rpos[0]))
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        T += 1
        if env.d.qpos[1] < 0.6:
            break
    pq = np.asarray(pq); rq = np.asarray(rq)
    write_bin(os.path.join(V2, "LAFAN1_walk1_subject1.bin"), pq, np.asarray(pr))
    write_bin(os.path.join(V2, "Bandai_walk_normal_001.bin"), rq, np.asarray(rr))
    print("bins written: policy T=%d, ref T=%d" % (T, T))
    frames = list(range(0, T, step))
    outp = os.path.join(BC, "shots_unity"); os.makedirs(outp, exist_ok=True)
    imgs = []
    for i in frames:
        pp = os.path.join(outp, "p_%03d.png" % i); rp = os.path.join(outp, "r_%03d.png" % i)
        for clip, png in ((3, pp), (7, rp)):
            psi = subprocess.run([EXE, "-screen-fullscreen", "0", "-screen-width", "1280",
                                  "-screen-height", "720", "-shot", png, "-clip", str(clip), "-frame", str(i)],
                                 cwd=os.path.dirname(EXE), capture_output=True)
        if not (os.path.exists(pp) and os.path.exists(rp)):
            print("no shot at", i); continue
        ip = Image.open(pp).convert("RGB").resize((480, 270)); ir = Image.open(rp).convert("RGB").resize((480, 270))
        im = Image.new("RGB", (960, 270)); im.paste(ip, (0, 0)); im.paste(ir, (480, 0))
        d = ImageDraw.Draw(im)
        d.text((6, 4), "POLICY", fill=(255, 255, 0)); d.text((486, 4), "REFERENCE", fill=(0, 255, 255))
        d.text((6, 250), "frame %d  t=%.2fs" % (i, i / 30.0), fill=(255, 255, 255))
        imgs.append(im.convert("P", palette=Image.ADAPTIVE))
    gif = os.path.join(BC, "gif_walk1_adapt.gif")
    imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=int(1000 * step / 30.0), loop=0)
    a = np.asarray(Image.open(gif).convert("RGB")).astype(float)
    print("gif %s frames %d size %s  RGB mean %.1f std %.1f max %d nonzero %.1f%%" % (
        gif, len(imgs), Image.open(gif).size, a.mean(), a.std(), a.max(), 100 * (a.max(axis=2) > 8).mean()))


if __name__ == "__main__":
    main()
