"""make_gif_player.py — GIF «POLICY | REFERENCE» из HTML-плеера + JSON-чек-лист.

1) экспортирует эпизод (чекпоинт, клип) в Player/<tag>.json (export_player_data.py)
2) открывает Player/roxy_player.html?data=<tag>.json в headless Edge (playwright)
3) снимает кадры через seek, собирает GIF
4) считает чек-лист по данным эпизода: root-направление, скольжение стоп, непрерывность контактов,
   полёт, пальцы, frozen-детектор (root_disp < 5% ref при survival>1.5).
"""
import json, os, subprocess, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
PLAYER = os.path.join(ROOT, "Player")
BC = os.path.join(ROOT, "Data", "bc")
HTML = os.path.join(PLAYER, "roxy_player.html")


def export(ckpt, clip, frames, out_json, start=0, gate_thr=0.0):
    cmd = [sys.executable, os.path.join(HERE, "export_player_data.py"),
           "--ckpts", ckpt, "--clip", clip, "--frames", str(frames), "--out", out_json, "--start", str(start)]
    if gate_thr > 0:
        cmd += ["--gate_thr", str(gate_thr)]
    r = subprocess.run(cmd, capture_output=True, text=True, cwd=HERE)
    if not os.path.exists(out_json):
        raise RuntimeError("export failed: " + (r.stderr or r.stdout)[-300:])
    return json.load(open(out_json, encoding="utf-8"))


def screenshot_frames(tag, n_frames, step=3):
    from playwright.sync_api import sync_playwright
    url = "file:///" + HTML.replace("\\", "/") + "?data=" + os.path.basename(tag) + ".json"
    shots = []
    tmpdir = os.path.join(BC, "_gifshots"); os.makedirs(tmpdir, exist_ok=True)
    with sync_playwright() as p:
        b = p.chromium.launch(channel="msedge", headless=True, args=["--allow-file-access-from-files"])
        pg = b.new_page(viewport={"width": 1400, "height": 760}, device_scale_factor=1)
        errs = []
        pg.on("pageerror", lambda e: errs.append(str(e)[:200]))
        pg.goto(url); pg.wait_for_timeout(1500)
        pg.evaluate("document.getElementById('play').click()")   # пауза
        for i in range(0, n_frames, step):
            pg.evaluate("(f)=>{const s=document.getElementById('seek'); s.value=f; s.dispatchEvent(new Event('input'));}", i)
            pg.wait_for_timeout(60)
            fp = os.path.join(tmpdir, "f_%04d.png" % i)
            pg.locator("main").screenshot(path=fp)
            shots.append(fp)
        b.close()
    if errs: print("pageerrors:", errs[:3])
    return shots


def checklist(ep):
    fr = ep["frames"]
    ps = np.array([f["policy"]["p"] for f in fr])   # (T,21,3)
    rs = np.array([f["ref"]["p"] for f in fr])
    nc = np.array([f["m"]["ncon"] for f in fr]); nr = np.array([f["m"]["ncon_ref"] for f in fr])
    mp = np.array([f["m"]["mpjpe"] for f in fr])
    T = len(fr); surv = T / 30.0
    pdisp = float(np.hypot(*(ps[-1, 0] - ps[0, 0])[[0, 2]])) if T > 1 else 0.0
    rdisp = float(np.hypot(*(rs[-1, 0] - rs[0, 0])[[0, 2]])) if T > 1 else 0.0
    # направление root
    pv = (ps[-1, 0] - ps[0, 0])[[0, 2]]; rv = (rs[-1, 0] - rs[0, 0])[[0, 2]]
    cos = float((pv @ rv) / (np.linalg.norm(pv) * np.linalg.norm(rv) + 1e-9)) if np.linalg.norm(pv) > 1e-3 and np.linalg.norm(rv) > 1e-3 else 0.0
    # скольжение стоп в контакте (горизонтальная скорость пяток/носков), м/с
    slide = []
    for k in range(1, T):
        if nc[k] > 0:
            for bi in (15, 16, 19, 20):   # Foot/Toe L/R
                d = np.hypot(*(ps[k, bi] - ps[k - 1, bi])[[0, 2]]) * 30.0
                slide.append(float(d))
    # непрерывность контактов
    run = 0; mx = 0; zero = 0
    for k in range(T):
        if nc[k] == 0: run += 1; zero += 1
        else: run = 0
        mx = max(mx, run)
    flight = float(np.mean((nc == 0) & (nr > 0)))
    frozen = bool(surv > 1.5 and pdisp < 0.05 * max(rdisp, 1e-6))
    return {"frames": T, "survival_s": round(surv, 2), "mpjpe": round(float(mp.mean()), 3),
            "flight_frac": round(flight, 3), "ncon_pol": round(float(nc.mean()), 2), "ncon_ref": round(float(nr.mean()), 2),
            "root_disp_policy": round(pdisp, 3), "root_disp_ref": round(rdisp, 3),
            "root_progress_frac": round(pdisp / max(rdisp, 1e-6), 2), "root_cos_dir": round(cos, 2),
            "foot_slide_mps_mean": round(float(np.mean(slide)) if slide else 0.0, 3),
            "max_consecutive_no_contact": int(mx), "zero_contact_frac": round(zero / T, 3), "frozen": frozen,
            "checklist": {"root_direction_ok": bool(cos > 0.5),
                          "foot_slide_ok": bool((np.mean(slide) if slide else 0.0) <= 0.30),
                          "contact_continuity_ok": bool(mx <= 2),
                          "flight_le_10pct": bool(flight <= 0.10),
                          "fingers_present_in_data": os.path.exists(os.path.join(ROOT, "Data", "dataset_v4", "fingers")),
                          "not_frozen": bool(not frozen)}}


def main():
    ckpt = sys.argv[1]; clip = sys.argv[2] if len(sys.argv) > 2 else "BandaiNamco/Bandai-Namco-Research-Motiondataset-1/data/dataset-1_walk-back_not-confident_001"
    tag = sys.argv[3] if len(sys.argv) > 3 else "walk"
    frames = int(sys.argv[4]) if len(sys.argv) > 4 else 150
    start = int(sys.argv[5]) if len(sys.argv) > 5 else 0
    gate_thr = float(sys.argv[6]) if len(sys.argv) > 6 else 0.0
    out_json = os.path.join(PLAYER, tag + ".json")
    d = export(ckpt, clip, frames, out_json, start, gate_thr)
    ep = d["episodes"][0]
    chk = checklist(ep)
    print("episode:", ep["ckpt"], "frames", len(ep["frames"]), "summary", ep["summary"])
    shots = screenshot_frames(tag, len(ep["frames"]), step=3)
    imgs = [Image.open(s).convert("P", palette=Image.ADAPTIVE) for s in shots]
    gif = os.path.join(BC, "gif_%s.gif" % tag)
    imgs[0].save(gif, save_all=True, append_images=imgs[1:], duration=100, loop=0)
    a = np.asarray(Image.open(gif).convert("RGB")).astype(float)
    print("gif %s frames %d size %s RGB mean %.1f std %.1f nonzero %.1f%%" % (
        gif, len(imgs), Image.open(gif).size, a.mean(), a.std(), 100 * (a.max(axis=2) > 8).mean()))
    chk["gif"] = os.path.basename(gif); chk["gif_frames"] = len(imgs)
    json.dump(chk, open(os.path.join(BC, "gif_%s_checklist.json" % tag), "w"), indent=1)
    print(json.dumps(chk, indent=1))


if __name__ == "__main__":
    main()
