"""eval_ramp.py — eval со split walking/standing, frozen-детектором и root-прогрессом.

Walking survival = доля эпизодов: survival_s >= THRESH И MPJPE <= 0.18 И root_progress >= 0.5*ref_progress.
Frozen: root_disp < 0.05*ref_disp И survival_s > 1.5 -> из survival исключён (помечается frozen).
Standing survival — отдельно (STAND клип).
"""
import json, os, sys, argparse
import numpy as np
import torch

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from track_env import RoxyTrackEnv  # noqa: E402
from ppo_track2 import Policy, torso_up_y  # noqa: E402
from ppo_ramp import ET_H, ET_TILT  # noqa: E402

ROOT = os.path.dirname(HERE)
BC = os.path.join(ROOT, "Data", "bc")
CAND = os.path.join(BC, "stable_candidates_v2.json")
STAND = os.path.join(BC, "stand_clip.npz")          # LEGACY: кадр 0 walk1 (не rest); метрика «STAND» была артефактом T-позы
STAND_WORK = os.path.join(BC, "stand_work_clip.npz")   # рабочая стойка: idle A073 f0 (руки внизу, стопы под тазом)
Q_REST_WORK = os.path.join(BC, "q_rest_work.npy")
THRESH = 1.5
MPJPE_OK = 0.18
REF_FRAC = 0.5


def load_policy(path):
    ck = torch.load(path, weights_only=False)
    pol = Policy(ck["obs_dim"], ck["act_dim"], ck["hidden"])
    pol.load_state_dict({k: v for k, v in ck["state_dict"].items() if k != "log_std"})
    pol.eval()
    return pol, ck


def _foot_contacts(env):
    """(left_in_contact, right_in_contact) по 6 подошвенным капсулам (высотный прокси <5 мм)."""
    ys = env._sole_heights(env.d)
    left = any(ys[i] < 0.005 for i, g in enumerate(env._sole) if "Left" in env.m.geom(g).name)
    right = any(ys[i] < 0.005 for i, g in enumerate(env._sole) if "Right" in env.m.geom(g).name)
    return bool(left), bool(right)


def run_episode(env, pol, npz, frame0, seconds=5.0):
    env._cache.clear(); env.set_clip(npz)
    T = env.T
    frame0 = int(min(max(frame0, 0), T - 2))
    env.reset(frame=frame0)
    ref_root0 = np.asarray(env.Q[frame0][0:3], float).copy()
    pos0 = env.d.qpos[0:3].copy()
    mp = []; fl = []; ncp = []; ncr = []
    lonly = 0; ronly = 0; latm = []
    k = 0
    for k in range(int(seconds * 30)):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        t = min(env.frame, T - 1)
        pos, quat, _, _ = env.model_state(); rpos, _, _, _ = env.ref_state(t)
        mp.append(float(np.linalg.norm(pos - rpos, axis=1).mean()))
        cp = env.policy_ncon(); cr = env.ref_ncon(t)
        ncp.append(cp); ncr.append(cr)
        fl.append(1.0 if (cp == 0 and cr > 0) else 0.0)
        _lc, _rc = _foot_contacts(env)
        lonly += 1 if (_lc and not _rc) else 0
        ronly += 1 if (_rc and not _lc) else 0
        try:
            from world_com import support_margins
            _lm, _fm, _ = support_margins(env)
            if _lm is not None:
                latm.append(float(_lm))
        except Exception:
            pass
        if float(env.d.qpos[1]) < ET_H or torso_up_y(quat) < ET_TILT or mp[-1] > 0.8:
            break
    n = len(mp)
    surv = n / 30.0
    # root прогресс: горизонтальное смещение root за эпизод
    dx = float(np.hypot(env.d.qpos[0] - pos0[0], env.d.qpos[2] - pos0[2]))
    rt = min(frame0 + n, T - 1)
    ref_dx = float(np.hypot(env.Q[rt][0] - ref_root0[0], env.Q[rt][2] - ref_root0[2]))
    ref_full = float(np.hypot(env.Q[min(frame0 + n + 15, T - 1)][0] - ref_root0[0],
                               env.Q[min(frame0 + n + 15, T - 1)][2] - ref_root0[2]))
    frozen = bool(surv > 1.5 and dx < 0.05 * max(ref_dx, 1e-6) and dx < 0.05 * max(ref_full, 1e-6))
    # прогресс имеет смысл только для эпизодов, доживших до порога; иначе ref_disp ~0 -> деление взрывается
    # guard: ratio при ref_disp<0.2 м раздут (in-place таргет); для гарда — абсолютный сдвиг >=0.1 м
    if surv >= THRESH:
        if ref_dx >= 0.2:
            prog_ok_guard = bool(dx >= REF_FRAC * ref_dx)
        else:
            prog_ok_guard = bool(dx >= 0.10)
    else:
        prog_ok_guard = False
    prog_ok = bool(dx >= REF_FRAC * max(ref_dx, 1e-6)) if surv >= THRESH else False
    mpjpe = float(np.mean(mp))
    ok = bool(surv >= THRESH and mpjpe <= MPJPE_OK and prog_ok and not frozen)
    return {"surv_s": round(surv, 2), "mpjpe": round(mpjpe, 3), "flight": round(float(np.mean(fl)), 3), "walk_ok_guard": bool(surv >= THRESH and mpjpe <= MPJPE_OK and prog_ok_guard and not frozen),
            "ncon_pol": round(float(np.mean(ncp)), 2), "ncon_ref": round(float(np.mean(ncr)), 2),
            "root_disp": round(dx, 3), "ref_disp": round(ref_dx, 3),
            "ref_frac": (round(dx / max(ref_dx, 1e-6), 3) if surv >= THRESH else None),
            "frozen": frozen, "walk_ok": ok,
            "gait_cycle": bool(lonly >= 2 and ronly >= 2),
            "frames_lonly": lonly, "frames_ronly": ronly,
            "lat_margin_mean": (round(float(np.mean(latm)), 4) if latm else None),
            "lat_margin_min": (round(float(np.min(latm)), 4) if latm else None),
            "lat_frac_pos": (round(float(np.mean(np.array(latm) > 0.0)), 3) if latm else None)}


def eval_set(env, pol, cands, n_ep=50, seed=11, seconds=5.0):
    rng = np.random.default_rng(seed)
    out = {"per_clip": [], "n_ep_per_clip": n_ep}
    tot = 0; okc = 0; okg_tot = 0; gait_tot = 0; frozen = []; sur = []; mps = []; fls = []; rf = []
    lat_fp = []; lat_mn = []
    for c in cands:
        env._cache.clear(); env.set_clip(c["npz"]); T = env.T
        eps = []
        for e in range(n_ep):
            f0 = int(rng.integers(0, max(1, T - 2)))
            eps.append(run_episode(env, pol, c["npz"], f0, seconds))
        surv = np.array([x["surv_s"] for x in eps]); mp = np.array([x["mpjpe"] for x in eps])
        frz = sum(1 for x in eps if x["frozen"]); ok = sum(1 for x in eps if x["walk_ok"]); okg = sum(1 for x in eps if x["walk_ok_guard"])
        gait = sum(1 for x in eps if x.get("gait_cycle", False)); gait_tot += gait
        tot += n_ep; okc += ok; okg_tot += okg; frozen += [x for x in eps if x["frozen"]]
        sur += list(surv); mps += list(mp); fls += [x["flight"] for x in eps]
        rf += [x["ref_frac"] for x in eps if x["ref_frac"] is not None]
        _lfp = [x.get("lat_frac_pos") for x in eps if x.get("lat_frac_pos") is not None]
        _lmn = [x.get("lat_margin_mean") for x in eps if x.get("lat_margin_mean") is not None]
        lat_fp += _lfp; lat_mn += _lmn
        out["per_clip"].append({"clip": c["clip_id"], "dataset": c["dataset"],
                                "lat_frac_pos_mean": (round(float(np.mean(_lfp)), 3) if _lfp else None),
                                "lat_margin_mean": (round(float(np.mean(_lmn)), 4) if _lmn else None),
                                "surv_mean": round(float(surv.mean()), 2), "surv_std": round(float(surv.std()), 2),
                                "mpjpe": round(float(mp.mean()), 3), "flight": round(float(np.mean([x["flight"] for x in eps])), 3),
                                "frozen": frz, "walk_ok_frac": round(ok / n_ep, 2),
                                "walk_ok": int(ok), "n_ep": n_ep,
                                "gait_cycle_frac": round(gait / n_ep, 2),
                                "gait_cycle_all": sum(1 for x in eps if x.get("gait_cycle", False))})
    out["summary"] = {"n_episodes": tot, "walk_ok": okc, "walking_survival": round(okc / max(tot, 1), 3),
                      "walking_survival_guard": round(okg_tot / max(tot, 1), 3),
                      "gait_cycle_frac": round(gait_tot / max(tot, 1), 3),
                      "gait_cycle_n": int(gait_tot),
                      "frozen_episodes": len(frozen),
                      "surv_mean": round(float(np.mean(sur)), 2), "surv_std": round(float(np.std(sur)), 2),
                      "mpjpe_mean": round(float(np.mean(mps)), 3),
                      "flight_mean": round(float(np.mean(fls)), 3),
                      "ref_frac_mean": (round(float(np.mean(rf)), 2) if rf else None), "ref_frac_n": len(rf),
                      "lat_frac_pos_mean": (round(float(np.mean(lat_fp)), 3) if lat_fp else None),
                      "lat_margin_mean": (round(float(np.mean(lat_mn)), 4) if lat_mn else None)}
    return out


def eval_stand(env, pol, n_ep=25, seconds=5.0, seed=7):
    rng = np.random.default_rng(seed)
    env._cache.clear(); env.set_clip(STAND); T = env.T
    sv = []; mp = []
    for e in range(n_ep):
        env.reset(frame=0)
        for k in range(int(seconds * 30)):
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))
            if env.d.qpos[1] < ET_H: break
        sv.append((k + 1) / 30.0)
    return {"surv_mean": round(float(np.mean(sv)), 2), "surv_std": round(float(np.std(sv)), 2),
            "n_ep": n_ep, "stand_ge_4s": bool(np.mean(sv) >= 4.0)}


def eval_stand_work(env, pol, n_ep=50, seconds=5.0, seed=7):
    """STAND_work: выживание политики в РАБОЧЕЙ стойке (idle A073 f0), старт с q_rest_work.
    Возвращает survival (mean±std), dev = mean((q-q_rest_work)/half_range)^2, долю эпизодов >=4 с.
    PD-бейзлайн (ctrl=q_rest_work) = 5.00 с (замерено); zero-action - тоже (держится qpos0)."""
    env._cache.clear(); env.set_clip(STAND_WORK); T = env.T
    qw = np.load(Q_REST_WORK)
    hr = np.maximum((env.hi - env.lo) / 2.0, 1e-6)
    sv = []; dv = []
    for e in range(n_ep):
        env.reset(frame=0)
        dev = []
        for k in range(int(seconds * 30)):
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
            env.step(np.clip(a, env.lo, env.hi))
            dq = (env.d.qpos[env.qadr] - qw) / hr
            dev.append(float(np.mean(dq ** 2)))
            if env.d.qpos[1] < ET_H: break
        sv.append((k + 1) / 30.0); dv.append(float(np.mean(dev)) if dev else 0.0)
    return {"surv_mean": round(float(np.mean(sv)), 2), "surv_std": round(float(np.std(sv)), 2),
            "n_ep": n_ep, "dev_sq": round(float(np.mean(dv)), 4),
            "frac_ge_4s": round(float(np.mean(np.array(sv) >= 4.0)), 2),
            "pd_baseline_s": 5.0, "clip": "stand_work_clip (idle A073 f0)"}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("ckpts", nargs="+")
    ap.add_argument("--n-ep", type=int, default=50)
    ap.add_argument("--out", default=os.path.join(BC, "eval_ramp.json"))
    ap.add_argument("--tag", default="")
    args = ap.parse_args()
    cands = json.load(open(CAND))["selected_clips"]
    env = RoxyTrackEnv()
    r = env.ensure_reflex(True, True); r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    res = {}
    for cp in args.ckpts:
        pol, ck = load_policy(cp)
        gstep = int(ck.get("global_step", 0))
        ev = eval_set(env, pol, cands, n_ep=args.n_ep)
        st = eval_stand_work(env, pol, n_ep=args.n_ep)
        res[os.path.basename(cp)] = {"step": gstep, "walk": ev, "stand": st}
        print("== %s step %d  WALKING survival %.3f  (surv %.2f±%.2f, MPJPE %.3f, flight %.3f, frozen %d)  STAND_work %.2f±%.2f (dev %.4f, >=4s %.2f)" % (
            os.path.basename(cp), gstep, ev["summary"]["walking_survival"], ev["summary"]["surv_mean"],
            ev["summary"]["surv_std"], ev["summary"]["mpjpe_mean"], ev["summary"]["flight_mean"],
            ev["summary"]["frozen_episodes"], st["surv_mean"], st["surv_std"], st["dev_sq"], st["frac_ge_4s"]), flush=True)
    json.dump(res, open(args.out, "w"), indent=1)
    print("saved", args.out)


if __name__ == "__main__":
    main()
