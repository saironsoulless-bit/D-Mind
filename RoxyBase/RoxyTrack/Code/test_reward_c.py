"""test_reward_c.py — сверка: reward версии C = фиксированный полный total() + anchor 0.02.

Сравнивает:
  1) RDM.total(c, ...) — полный total() на компонентах, посчитанных как в Roll.step
  2) формулу, которой реально награждает Roll.step при --adaptive 0 --fixed_weights 1
Ожидание: разница = ровно anchor-член (0.02 * mean(a^2)).
"""
import os, sys, json
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import reward_dm as RDM
from track_env import RoxyTrackEnv
from ppo_track2 import ET_IDX, EE_IDX

V4 = os.path.join(os.path.dirname(HERE), "Data", "dataset_v4")
W_FIXED = dict(pose=0.65, anchor=0.02, contact=0.25, flight=0.20, root=0.15, vel=0.10, ee=0.15, com=0.10, cp=0.08)

# --- код-уровень: веса в reward_dm должны совпадать с ТЗ ---
CHK = [("W_POSE", RDM.W_POSE, 0.65), ("W_VEL", RDM.W_VEL, 0.10), ("W_EE", RDM.W_EE, 0.15),
       ("W_COM", RDM.W_COM, 0.10), ("root_pos", 0.15, 0.15), ("root_vel", 0.15, 0.15),
       ("W_CONTACT", RDM.W_CONTACT, 0.25), ("W_FLIGHT", RDM.W_FLIGHT, 0.20), ("W_CP", RDM.W_CP, 0.08),
       ("W_ALIVE", RDM.W_ALIVE, 0.08), ("W_TILT", RDM.W_TILT, 0.12), ("W_FOOT", RDM.W_FOOT, 0.05),
       ("W_JERK", RDM.W_JERK, 0.01)]
fail = [n for n, got, want in CHK if abs(float(got) - float(want)) > 1e-12]
print("weight check vs ТЗ:", "PASS" if not fail else ("FAIL: " + str(fail)))

# --- числовой тест на реальном кадре ---
env = RoxyTrackEnv()
row = [r for r in __import__("csv").DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
       if r["clip_id"].startswith("LAFAN1/walk1_subject1")][0]
env._cache.clear(); env.set_clip(row["npz"]); env.reset(frame=0)
t = 0
pos, quat, tilt, fy = env.model_state()
rpos, rquat, rtilt, rfy = env.ref_state(t)
rp1, rv1, rq1 = env._ref_root(t)
a = env.A[t].copy(); prev = a.copy()
mv = np.concatenate([env.d.qvel[0:3], env.d.qvel[3:6]])
rv = np.zeros(6); rv[0:3] = (env.Q[t + 1][0:3] - env.Q[t][0:3]) / (1 / 30.0)
ee_err = np.asarray(pos)[EE_IDX] - np.asarray(rpos)[EE_IDX]
com = env.d.subtree_com[1]; rcom = rpos.mean(0)
com_rel = (com - env.d.qpos[0:3]) - (rcom - rp1)
jv_err = env.d.qvel[env.dadr] - ((env.A[min(t + 1, env.T - 1)] - env.A[max(t - 1, 0)]) / (2 / 30.0))
w0 = float(np.sqrt(9.81 / max(float(com[1]), 0.2)))
xi = com; xi_ref = np.asarray(rcom) + np.asarray(rv[0:3]) / w0
nc_p = env.policy_ncon(); nc_r = env.ref_ncon(t)
c = RDM.components(pos, rpos, quat, rquat, tilt, np.array([fy[0] - rfy[0], fy[1] - rfy[1]]), a, prev,
                   root_vel=mv, ref_root_vel=rv, alive=float(env.d.qpos[1]) >= 0.30,
                   root_pos=env.d.qpos[0:3], ref_root_pos=rp1, ee_err=ee_err, com_err=com_rel,
                   joint_vel_err=jv_err, lam_reg=1.0, cp_err=(xi - xi_ref)[[0, 2]],
                   ncon_err=float(nc_p - nc_r), ncon_pol=nc_p, ncon_ref=nc_r)
total_c = RDM.total(c)   # = версия C без anchor

# --- тест РЕАЛЬНОГО пути: Roll.step из ppo_ramp с фиксированными весами C ---
from ppo_ramp import Roll  # noqa: E402
rng = np.random.default_rng(0)
env2 = RoxyTrackEnv()
rows = [r for r in __import__("csv").DictReader(open(os.path.join(V4, "dataset_manifest.csv"), encoding="utf-8"))
        if r["dataset"] != "100STYLE"]
roll = Roll(env2, rows, rng)
roll.adaptive = False
roll.w = dict(W_FIXED)
roll.start()
# взять клип walk1 фиксированно
import csv as _csv
row2 = [r for r in rows if r["clip_id"].startswith("LAFAN1/walk1_subject1")][0]
env2._cache.clear(); env2.set_clip(row2["npz"]); env2.reset(frame=0)
roll.obs = env2.obs(); roll.steps = 0; roll.prev_a = None; roll._prev_com = env2.d.subtree_com[1].copy()
a0 = env2.A[0].copy()
obs, rew, term, trunc, c2, nc_p, nc_r = roll.step(a0)
anchor = roll.w["anchor"] * float(np.mean(a0 ** 2))
total_c2 = RDM.total(c2)
print("RDM.total(c) = %.6f ; Roll.step rew = %.6f ; anchor=%.6f" % (total_c2, rew, anchor))
print("rew + anchor vs total(c): diff = %.2e" % (rew + anchor - total_c2))
ok = abs(rew + anchor - total_c2) < 1e-7
print("VERDICT:", "PASS — version C + anchor 0.02 в реальном Roll.step" if ok else "FAIL")
sys.exit(0 if (not fail and ok) else 1)
