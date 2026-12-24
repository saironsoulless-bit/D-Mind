p="eval_ramp.py"
s=open(p,encoding="utf-8").read()

s=s.replace('''STAND = os.path.join(BC, "stand_clip.npz")''',
'''STAND = os.path.join(BC, "stand_clip.npz")          # LEGACY: кадр 0 walk1 (не rest); метрика «STAND» была артефактом T-позы
STAND_WORK = os.path.join(BC, "stand_work_clip.npz")   # рабочая стойка: idle A073 f0 (руки внизу, стопы под тазом)
Q_REST_WORK = os.path.join(BC, "q_rest_work.npy")''')

# add eval_stand_work after eval_stand
anchor = '''def eval_stand_work(env, pol, n_ep=50, seconds=5.0, seed=7):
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


def main():'''
s=s.replace('''def main():''', anchor, 1)

# in main: use stand_work
s=s.replace('''        ev = eval_set(env, pol, cands, n_ep=args.n_ep)
        st = eval_stand(env, pol)''','''        ev = eval_set(env, pol, cands, n_ep=args.n_ep)
        st = eval_stand_work(env, pol, n_ep=args.n_ep)''')
s=s.replace('''        print("== %s step %d  WALKING survival %.3f  (surv %.2f±%.2f, MPJPE %.3f, flight %.3f, frozen %d)  STAND %.2f" % (
            os.path.basename(cp), gstep, ev["summary"]["walking_survival"], ev["summary"]["surv_mean"],
            ev["summary"]["surv_std"], ev["summary"]["mpjpe_mean"], ev["summary"]["flight_mean"],
            ev["summary"]["frozen_episodes"], st["surv_mean"]), flush=True)''',
'''        print("== %s step %d  WALKING survival %.3f  (surv %.2f±%.2f, MPJPE %.3f, flight %.3f, frozen %d)  STAND_work %.2f±%.2f (dev %.4f, >=4s %.2f)" % (
            os.path.basename(cp), gstep, ev["summary"]["walking_survival"], ev["summary"]["surv_mean"],
            ev["summary"]["surv_std"], ev["summary"]["mpjpe_mean"], ev["summary"]["flight_mean"],
            ev["summary"]["frozen_episodes"], st["surv_mean"], st["surv_std"], st["dev_sq"], st["frac_ge_4s"]), flush=True)''')
open(p,"w",encoding="utf-8").write(s); print("eval_stand_work added")
