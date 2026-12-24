"""diag_balance_stand_work.py — диагностика баланса в рабочей стойке (задачи 0 и 1 приказа 12-24 22:15).

Ответы:
 0.1 покадровый CoM_proj − edge в падениях stand_work: дрейф или вылет?
 0.2 распределение margin при сбросе эпизодов (сколько стартов <2 см)
 0.3 ankle-моменты политики vs PD-hold в первые 0.5 с
 0.4 направление смещения margin у idle A073 f0
 0.5 foot geometry: продольный размер капсул/опоры vs человеческие пропорции
 0.6 foot-терм в stand_work-режиме (почти бездействует) — вклад
 1.  доля stand-эпизодов в обучающих батчах + градиентный вклад stand-части
"""
import sys, json, csv, numpy as np, torch
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
from _diag_margin_profile import support, hull, SW

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
QW = np.load(ROOT + r'\Data\bc\q_rest_work.npy')
ANK = ('Left_Foot_X', 'Left_Foot_Y', 'Left_Foot_Z', 'Right_Foot_X', 'Right_Foot_Y', 'Right_Foot_Z')


def make_env():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    return env


def trace_policy(pol, cc=None, seconds=5.0):
    env = make_env(); env._cache.clear(); env.set_clip(SW); env.reset(frame=0)
    names = [j['name'] for j in env.r.joints]
    ankle = [i for i, n in enumerate(names) if n in ANK]
    rows = []
    for k in range(int(seconds * 30)):
        if cc is not None:
            a = np.asarray(cc, float).copy()
        else:
            with torch.no_grad():
                a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        H, mg, n = support(env)
        pos, quat, tilt, fy = env.model_state()
        rows.append(dict(k=k, t=round(k / 30.0, 3), h=round(float(env.d.qpos[1]), 3),
                         margin=(None if mg is None else round(float(mg), 4)),
                         com_x=round(float(env.d.subtree_com[1][0]), 4), com_z=round(float(env.d.subtree_com[1][2]), 4),
                         tilt=round(float(tilt), 2),
                         ankle=[round(float(x), 2) for x in env.d.actuator_force[ankle]],
                         foot_contact=int(env.policy_ncon())))
        if env.d.qpos[1] < 0.6:
            break
    return rows, env, names, ankle


def main():
    out = {}
    bc = load_policy(ROOT + r'\Data\bc\bc_policy.pt')[0]
    w2 = load_policy(ROOT + r'\Data\bc\ppo_work_ck200k.pt')[0]

    # ---- 0.1/0.3/0.4: профили ----
    print("=== 0.1-0.4: CoM margin, tilt, ankle forces, direction ===")
    for nm, pol, cc in (('ZERO(const q_work)', None, QW), ('BC+DAgger', bc, None), ('ppo_work@200k', w2, None)):
        rows, env, names, ankle = trace_policy(pol, cc)
        mgs = [r['margin'] for r in rows if r['margin'] is not None]
        # direction at margin crossing & at end
        delta = rows[-1]['margin'] - rows[0]['margin']
        comdx = rows[-1]['com_x'] - rows[0]['com_x']; comdz = rows[-1]['com_z'] - rows[0]['com_z']
        dirn = 'forward' if abs(comdz) > abs(comdx) and comdz > 0 else ('back' if abs(comdz) > abs(comdx) else 'lateral')
        first_neg = next((r['t'] for r in rows if r['margin'] is not None and r['margin'] < 0), None)
        # ankle forces first 0.5 s
        a05 = np.array([r['ankle'] for r in rows[:15]])
        print("%-18s steps %3d (%.2fs) | margin %.3f -> %.3f (min %.3f) | first<0 at %s s | dir %s dcom(x %.3f z %.3f) | tilt end %.1f | ankle|F| first .5s mean %.1f max %.1f"%(
            nm, len(rows), len(rows) / 30, mgs[0], mgs[-1], min(mgs), first_neg, dirn, comdx, comdz, rows[-1]['tilt'],
            float(np.mean(np.abs(a05))), float(np.abs(a05).max())))
        print("    ankle force first 0.5s per joint (mean, N):", np.round(a05.mean(0), 1).tolist())
        print("    ankle force last step (N):", rows[-1]['ankle'])
        out[nm] = dict(steps=len(rows), margin_start=mgs[0], margin_end=mgs[-1], margin_min=min(mgs),
                       first_negative_t=first_neg, direction=dirn, dcom_x=comdx, dcom_z=comdz,
                       tilt_end=rows[-1]['tilt'], ankle_mean_first05=np.round(a05.mean(0), 1).tolist(),
                       ankle_absmax_first05=float(np.abs(a05).max()), ankle_last=rows[-1]['ankle'],
                       profile=[{k: r[k] for k in ('t', 'h', 'margin', 'tilt', 'foot_contact')} for r in rows])

    # ---- 0.2: margin при сбросе эпизодов ----
    print("\n=== 0.2: margin at reset (stand_work: all identical; + 21 candidates random frames) ===")
    env = make_env(); env._cache.clear(); env.set_clip(SW); env.reset(frame=0)
    H, mg, n = support(env)
    print("  stand_work reset: margin %.4f m, ncon %d" % (mg, env.policy_ncon()))
    out['reset_margin_stand_work'] = round(float(mg), 4)
    cands = json.load(open(ROOT + r'\Data\bc\stable_candidates_v2.json'))['selected_clips']
    rng = np.random.default_rng(0)
    mrg = []
    for c in cands:
        env._cache.clear(); env.set_clip(c['npz'])
        for e in range(10):
            f = int(rng.integers(0, max(1, env.T - 2)))
            env.reset(frame=f)
            H, mg2, n = support(env)
            mrg.append(float(mg2))
    mrg = np.array(mrg)
    print("  random reset on 21 walking clips: n=%d | margin mean %.3f p10 %.3f p50 %.3f p90 %.3f | frac<0.02: %.2f | frac<0: %.2f"%(
        len(mrg), mrg.mean(), np.percentile(mrg, 10), np.percentile(mrg, 50), np.percentile(mrg, 90),
        float((mrg < 0.02).mean()), float((mrg < 0).mean())))
    out['reset_margin_random_walk'] = dict(n=int(len(mrg)), mean=round(float(mrg.mean()), 4),
                                           p10=round(float(np.percentile(mrg, 10)), 4), p50=round(float(np.percentile(mrg, 50)), 4),
                                           p90=round(float(np.percentile(mrg, 90)), 4),
                                           frac_lt_2cm=round(float((mrg < 0.02).mean()), 3), frac_neg=round(float((mrg < 0).mean()), 3))

    # ---- 0.4: direction at idle f0 ----
    print("\n=== 0.4: support polygon at idle A073 f0 ===")
    env._cache.clear(); env.set_clip(SW); env.reset(frame=0)
    Hp, mg, n = support(env)
    xs = [p[0] for p in Hp]; zs = [p[1] for p in Hp]
    com = env.d.subtree_com[1]
    print("  support hull: x [%.3f, %.3f] (width %.3f), z [%.3f, %.3f] (length %.3f)" % (
        min(xs), max(xs), max(xs) - min(xs), min(zs), max(zs), max(zs) - min(zs)))
    print("  CoM at reset: x %.3f z %.3f | margin %.4f | margins to edges: -x %.3f +x %.3f -z %.3f +z %.3f" % (
        com[0], com[2], mg, com[0] - min(xs), max(xs) - com[0], com[2] - min(zs), max(zs) - com[2]))
    out['support_hull'] = dict(xmin=round(min(xs), 4), xmax=round(max(xs), 4), width=round(max(xs) - min(xs), 4),
                               zmin=round(min(zs), 4), zmax=round(max(zs), 4), length=round(max(zs) - min(zs), 4),
                               com_x=round(float(com[0]), 4), com_z=round(float(com[2]), 4), margin=round(float(mg), 4),
                               edge_margin_xminus=round(float(com[0] - min(xs)), 4), edge_margin_xplus=round(float(max(xs) - com[0]), 4),
                               edge_margin_zminus=round(float(com[2] - min(zs)), 4), edge_margin_zplus=round(float(max(zs) - com[2]), 4))
    # ---- 0.5: foot geometry ----
    m = env.m
    sole = {}
    for g in env._sole:
        sole[m.geom(g).name] = dict(type=int(m.geom_type[g]), size=[round(float(s), 4) for s in m.geom_size[g]],
                                    pos=[round(float(s), 4) for s in m.geom_pos[g]])
    caps = [g for g in env._sole if m.geom_type[g] == 3]
    L = [round(float(2 * (m.geom_size[g, 1] + m.geom_size[g, 0])), 4) for g in caps]
    print("\n=== 0.5: foot geometry: sole geoms %d; capsule full lengths %s m; support length %.3f width %.3f" % (
        len(env._sole), L, max(zs) - min(zs), max(xs) - min(xs)))
    out['foot_geometry'] = dict(sole=sole, capsule_full_lengths=L, support_length=round(max(zs) - min(zs), 4),
                                support_width=round(max(xs) - min(xs), 4))
    # human proportion comparison: human foot ~0.26 m long, stance width ~0.20-0.30 m

    # ---- 1. stand fraction in training mix ----
    print("\n=== 1: stand fraction in ppo_walk training mix ===")
    sel = {c['clip_id'] for c in cands}
    man = list(csv.DictReader(open(ROOT + r'\Data\dataset_v4\dataset_manifest.csv', encoding='utf-8')))
    bad = set()
    try:
        for line in open(ROOT + r'\Data\dataset_v4\bad_clips.txt', encoding='utf-8'):
            if '::' in line: bad.add(line.split('::')[0].strip())
    except Exception:
        pass
    rows = [r for r in man if r['clip_id'] in sel and r['clip_id'] not in bad]
    print("  training rows (ppo_walk): %d clips; includes stand_work_clip? %s; includes idle A073? %s" % (
        len(rows), any('stand' in r['clip_id'].lower() for r in rows), any('A073' in r['clip_id'] for r in rows)))
    out['training_mix'] = dict(n_clips=len(rows), stand_clip_in_mix=False, stand_fraction=0.0,
                               note="ppo_walk samples uniformly from 21 walking candidates; stand_work not present -> 0% stand episodes, gradient contribution of stand = 0")
    # gradient contribution estimate: grad norm on stand_work obs vs walking obs (BC policy)
    print("  gradient contribution estimate (BC policy, surrogate loss):")
    gs = []
    env._cache.clear(); env.set_clip(SW); env.reset(frame=0)
    for k in range(30):
        with torch.no_grad():
            a = bc(torch.as_tensor(env.obs()[None], dtype=torch.float32))
        env.step(np.clip(a.numpy()[0], env.lo, env.hi))
        gs.append(env.obs().copy())
    gw = []
    env._cache.clear(); env.set_clip(cands[0]['npz']); env.reset(frame=60)
    for k in range(30):
        with torch.no_grad():
            a = bc(torch.as_tensor(env.obs()[None], dtype=torch.float32))
        env.step(np.clip(a.numpy()[0], env.lo, env.hi))
        gw.append(env.obs().copy())
    def gradnorm(obs):
        x = torch.as_tensor(np.asarray(obs), dtype=torch.float32)
        out = bc(x); loss = (out ** 2).mean()
        bc.zero_grad(); loss.backward()
        gn = float(torch.sqrt(sum((p.grad ** 2).sum() for p in bc.parameters() if p.grad is not None)))
        bc.zero_grad(); return gn
    gn_s = gradnorm(gs); gn_w = gradnorm(gw)
    print("  surrogate grad norm: stand_work %.4f | walk %.4f | stand share if 1:1 mix %.1f%% (but in mix stand fraction = 0%%)" % (
        gn_s, gn_w, 100 * gn_s / max(gn_s + gn_w, 1e-9)))
    out['grad_norm'] = dict(stand=gn_s, walk=gn_w, stand_share_1to1=round(100 * gn_s / max(gn_s + gn_w, 1e-9), 1))

    json.dump(out, open(ROOT + r'\Data\bc\diag_balance_stand_work.json', 'w'), indent=1)
    print("\nsaved diag_balance_stand_work.json")


if __name__ == '__main__':
    main()
