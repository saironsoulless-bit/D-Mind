p="test_reward_c.py"
s=open(p,encoding="utf-8").read()
i=s.index("# формула Roll.step при adaptive=0, fixed_weights=1")
s=s[:i]+'''# --- тест РЕАЛЬНОГО пути: Roll.step из ppo_ramp с фиксированными весами C ---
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
'''
open(p,"w",encoding="utf-8").write(s); print("test now uses real Roll.step")
