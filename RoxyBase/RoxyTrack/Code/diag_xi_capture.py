"""diag_xi_capture.py — capture point ξ = CoM + v_com/ω₀: умеет ли политика (и референс)
ставить ногу туда, куда указывает ξ?

Постановка (пункт 1 ответа инвестору, 2026-12-29):
  ξ = CoM_xz + v_com_xz / ω0,  ω0 = sqrt(g / h_com),  h_com = высота CoM.
  • по кадрам: CoM-margin и ξ-margin до опорного полигона (hull концов контактных подошв. капсул);
  • на приземлениях (contact False→True): |ξ − центр стопы| и ξ внутри полигона стопы?
  • сколько приземлений до падения, когда ξ выходит из опоры.

Политики: gate_policy (BC+gate, «2–3 шага»), bc_policy (учитель), distill_policy (idle+walk),
ppo_vel_shape_2e_ck200k (stage2e), zero_work_baked (стойка). Референс: кинематика датасета
(те же клипы), ξ по конечным разностям CoM.

Протокол совпадает с eval_ramp: 21 walking-клип stable_candidates_v2, f0 = rng.integers(0, T-2),
seed=11, до 5 с (150 шагов), падение h<.6 или torso_up_y<.8.
"""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np
import torch
import mujoco
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from ppo_track2 import torso_up_y
from ppo_vel import foot_contacts
import world_com

ROOT = os.path.dirname(HERE); BC = os.path.join(ROOT, 'Data', 'bc')
CANDS = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
G = 9.81
MAXSTEPS = 150


def load_pol(path):
    from eval_ramp import load_policy
    return load_policy(path)


def support_pts(env, d=None, th=0.01, side=None):
    """(N,2) концы подошв. капсул в контакте (x,z)."""
    d = env.d if d is None else d
    m = env.m; ys = env._sole_heights(d); pts = []
    for i, g in enumerate(env._sole):
        nm = m.geom(g).name
        if side is not None and side not in nm:
            continue
        if ys[i] < th:
            c = d.geom_xpos[g]; R = d.geom_xmat[g].reshape(3, 3)
            ax = R[:, 2] * m.geom_size[g, 1]
            for s in (-1, 1):
                pts.append((c[0] + s * ax[0], c[2] + s * ax[2]))
    return np.array(pts) if pts else np.zeros((0, 2))


def foot_pts_all(env, side):
    """все концы капсул стопы (без порога контакта)."""
    m = env.m; pts = []
    for i, g in enumerate(env._sole):
        if side not in m.geom(g).name:
            continue
        c = env.d.geom_xpos[g]; R = env.d.geom_xmat[g].reshape(3, 3)
        ax = R[:, 2] * m.geom_size[g, 1]
        for s in (-1, 1):
            pts.append((c[0] + s * ax[0], c[2] + s * ax[2]))
    return np.array(pts)


def foot_center(env, side):
    m = env.m; cs = []
    for i, g in enumerate(env._sole):
        if side in m.geom(g).name:
            cs.append(env.d.geom_xpos[g][[0, 2]])
    return np.mean(np.array(cs), axis=0)


def margin(q, pts):
    """запас точки q=(x,z) до выпуклого полигона pts; None если точек <2."""
    if len(pts) < 2:
        return None
    return float(world_com._margin_from_points(np.array([q[0], 0.0, q[1]]), pts))


def com_xi(env):
    """(com(3), vcom(3), xi(2), w0)."""
    m, d = env.m, env.d
    mujoco.mj_forward(m, d)                      # свежая кинематика после step
    jacp = np.zeros((3, m.nv))
    mujoco.mj_jacSubtreeCom(m, d, jacp, 1)
    com = d.subtree_com[1].copy()
    v = jacp @ d.qvel
    w0 = math.sqrt(G / max(float(com[1]), 0.2))
    xi = np.array([com[0] + v[0] / w0, com[2] + v[2] / w0])
    return com, v, xi, w0


def analyze_episode(env, pol, npz, f0, max_steps=MAXSTEPS, store=False):
    env._cache.clear(); env.set_clip(npz); env.reset(frame=f0)
    lc_p, rc_p = foot_contacts(env)
    rec = []
    landings = []
    fall_k = None
    for k in range(max_steps):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        env.step(np.clip(a, env.lo, env.hi))
        pos, quat, tilt, fy = env.model_state()
        com, v, xi, w0 = com_xi(env)
        pts = support_pts(env)
        m_com = margin(com[[0, 2]], pts); m_xi = margin(xi, pts)
        lc, rc = foot_contacts(env)
        rec.append(dict(k=k, xi=[float(xi[0]), float(xi[1])], com_xz=[float(com[0]), float(com[2])],
                        m_com=m_com, m_xi=m_xi, tilt=float(tilt), h=float(env.d.qpos[1]),
                        lc=bool(lc), rc=bool(rc), vprog=float(v[2]), vcom=float(v[0])))
        # приземления: contact False->True
        for side, now, prev in (('Left', lc, lc_p), ('Right', rc, rc_p)):
            if now and not prev:
                fc = foot_center(env, side)
                fpts = foot_pts_all(env, side)
                dx = xi - fc
                landings.append(dict(k=k, side=side, xi=[float(xi[0]), float(xi[1])],
                                     foot_center=[float(fc[0]), float(fc[1])],
                                     err=float(np.linalg.norm(dx)),
                                     err_fwd=float(dx[1]), err_lat=float(dx[0]),
                                     xi_in_foot=(margin(xi, fpts) or -1) > 0,
                                     m_foot=float(margin(xi, fpts) or -1),
                                     m_xi_full=float(m_xi) if m_xi is not None else None,
                                     tilt=float(tilt)))
        lc_p, rc_p = lc, rc
        if float(env.d.qpos[1]) < 0.6 or torso_up_y(quat) < 0.80:
            fall_k = k; break
    xs = [r['m_xi'] for r in rec if r['m_xi'] is not None]
    cs = [r['m_com'] for r in rec if r['m_com'] is not None]
    n = len(rec)
    out = dict(n=n, surv=round(n / 30.0, 2), fall=(fall_k is not None),
               n_landings=len(landings),
               landings=landings,
               frac_xi_in=round(float(np.mean(np.array(xs) > 0)), 3) if xs else None,
               mean_m_xi=round(float(np.mean(xs)), 4) if xs else None,
               mean_m_com=round(float(np.mean(cs)), 4) if cs else None,
               frac_com_in=round(float(np.mean(np.array(cs) > 0)), 3) if cs else None,
               # первый кадр, когда ξ вне опоры
               first_k_xi_out=(next((i for i, r in enumerate(rec) if r['m_xi'] is not None and r['m_xi'] <= 0), None)))
    if store:
        out['series'] = rec
    return out


def run_policy(env, path, n_ep=3, seed=11, store_first=False):
    pol, ck = load_pol(path)
    rng = np.random.default_rng(seed)
    eps = []
    for c in CANDS:
        env._cache.clear(); env.set_clip(c['npz']); T = env.T
        for e in range(n_ep):
            f0 = int(rng.integers(0, max(1, T - 2)))
            o = analyze_episode(env, pol, c['npz'], f0, store=(store_first and len(eps) < 2))
            o['clip'] = c['clip_id']; o['f0'] = f0
            eps.append(o)
    return eps


# ---------------- reference (kinematics) ----------------

def _ref_all_frames(env, npz):
    """один проход по клипу: com, xi, margin, контакты и точки стоп для каждого кадра."""
    env._cache.clear(); env.set_clip(npz); T = env.T
    env._ensure_ref(); dr = env._dref; m = env.m
    coms = []; yss = []; pts_all = []; foot_pts = {}
    for t in range(T):
        dr.qpos[:] = env.Q[t]; dr.qvel[:] = 0.0
        mujoco.mj_forward(m, dr)
        dr.qpos[1] -= float(env._sole_heights(dr).min()); mujoco.mj_forward(m, dr)
        coms.append(dr.subtree_com[1].copy())
        yss.append(env._sole_heights(dr).copy())
        pts_all.append(support_pts(env, d=dr))
        fp = {}
        for side in ('Left', 'Right'):
            q = []
            for i, g in enumerate(env._sole):
                if side not in m.geom(g).name:
                    continue
                c = dr.geom_xpos[g]; R = dr.geom_xmat[g].reshape(3, 3)
                ax = R[:, 2] * m.geom_size[g, 1]
                for s in (-1, 1):
                    q.append((c[0] + s * ax[0], c[2] + s * ax[2]))
            fp[side] = np.array(q) if q else np.zeros((0, 2))
        foot_pts[t] = fp
    return coms, yss, pts_all, foot_pts


def run_reference(env, n_ep=3, seed=11):
    rng = np.random.default_rng(seed)
    out = []
    for c in CANDS:
        coms, yss, pts_all, foot_pts = _ref_all_frames(env, c['npz'])
        T = len(coms)
        coms = np.array(coms)
        for e in range(n_ep):
            f0 = int(rng.integers(0, max(1, T - 2)))
            rec = []
            for t in range(f0, min(T, f0 + MAXSTEPS)):
                if t == 0 or t == T - 1:
                    continue
                v = (coms[t + 1] - coms[t - 1]) * 15.0
                w0 = math.sqrt(G / max(float(coms[t][1]), 0.2))
                xi = np.array([coms[t][0] + v[0] / w0, coms[t][2] + v[2] / w0])
                rec.append(dict(t=t, xi=xi, m_xi=margin(xi, pts_all[t]),
                                m_com=margin(coms[t][[0, 2]], pts_all[t]),
                                lc=bool((yss[t][:3] < 0.005).any()), rc=bool((yss[t][3:] < 0.005).any())))
            xs = [r['m_xi'] for r in rec if r['m_xi'] is not None]
            cs = [r['m_com'] for r in rec if r['m_com'] is not None]
            land = 0; in_foot = 0; errs = []
            for i in range(1, len(rec)):
                for side, key in (('Left', 'lc'), ('Right', 'rc')):
                    if rec[i][key] and not rec[i - 1][key]:
                        land += 1
                        mm = margin(rec[i]['xi'], foot_pts[rec[i]['t']][side])
                        in_foot += 1 if (mm or -1) > 0 else 0
            out.append(dict(clip=c['clip_id'], f0=f0, n=len(rec), surv=round(len(rec) / 30.0, 2),
                            frac_xi_in=(round(float(np.mean(np.array(xs) > 0)), 3) if xs else None),
                            mean_m_xi=(round(float(np.mean(xs)), 4) if xs else None),
                            frac_com_in=(round(float(np.mean(np.array(cs) > 0)), 3) if cs else None),
                            mean_m_com=(round(float(np.mean(cs)), 4) if cs else None),
                            n_landings=land, n_landings_xi_in_foot=in_foot,
                            first_k_xi_out=next((i for i, r in enumerate(rec) if r['m_xi'] is not None and r['m_xi'] <= 0), None)))
    return out


def summarize(name, eps):
    surv = [e.get('surv', 0.0) for e in eps]
    fxi = [e['frac_xi_in'] for e in eps if e['frac_xi_in'] is not None]
    mxi = [e['mean_m_xi'] for e in eps if e['mean_m_xi'] is not None]
    mcom = [e['mean_m_com'] for e in eps if e['mean_m_com'] is not None]
    fcom = [e['frac_com_in'] for e in eps if e['frac_com_in'] is not None]
    land = sum(e.get('n_landings', 0) for e in eps)
    l_err = [l['err'] for e in eps for l in e.get('landings', [])]
    l_in = sum(1 for e in eps for l in e.get('landings', []) if l['xi_in_foot'])
    if not l_err:   # референс: n_landings_xi_in_foot вместо landings[]
        l_in = sum(e.get('n_landings_xi_in_foot', 0) for e in eps)
    l_fwd = [l['err_fwd'] for e in eps for l in e.get('landings', [])]
    l_lat = [l['err_lat'] for e in eps for l in e.get('landings', [])]
    s = dict(name=name, n_ep=len(eps), surv_mean=round(float(np.mean(surv)), 2),
             frac_xi_in=round(float(np.mean(fxi)), 3) if fxi else None,
             mean_m_xi=round(float(np.mean(mxi)), 4) if mxi else None,
             frac_com_in=round(float(np.mean(fcom)), 3) if fcom else None,
             mean_m_com=round(float(np.mean(mcom)), 4) if mcom else None,
             n_landings=int(land), landing_err_mean=(round(float(np.mean(l_err)), 3) if l_err else None),
             landing_err_fwd=(round(float(np.mean(l_fwd)), 3) if l_fwd else None),
             landing_err_lat=(round(float(np.mean(l_lat)), 3) if l_lat else None),
             landing_xi_in_foot_frac=(round(l_in / land, 3) if land else None),
             landings_per_ep=round(land / max(1, len(eps)), 2))
    return s


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    res = {}
    for name, f in (('gate_policy', 'gate_policy.pt'), ('bc_policy', 'bc_policy.pt'),
                    ('distill_policy', 'distill_policy.pt'), ('stage2e_200k', 'ppo_vel_shape_2e_ck200k.pt')):
        eps = run_policy(env, os.path.join(BC, f), n_ep=3, store_first=(name == 'gate_policy'))
        res[name] = dict(summary=summarize(name, eps), episodes=eps)
        s = res[name]['summary']
        print('%-16s n %d surv %.2f | xi_in %.3f m_xi %.4f | com_in %.3f m_com %.4f | land/ep %.2f err %.3f fwd %.3f lat %.3f in_foot %.2f' % (
            name, s['n_ep'], s['surv_mean'], s['frac_xi_in'] or -1, s['mean_m_xi'] or -1,
            s['frac_com_in'] or -1, s['mean_m_com'] or -1, s['landings_per_ep'],
            s['landing_err_mean'] or -1, s['landing_err_fwd'] or -1, s['landing_err_lat'] or -1,
            s['landing_xi_in_foot_frac'] or -1), flush=True)
    ref = run_reference(env, n_ep=3)
    res['reference'] = dict(summary=summarize('reference', ref), episodes=ref)
    s = res['reference']['summary']
    print('%-16s n %d | xi_in %s m_xi %s | com_in %s m_com %s | land %d in_foot %s' % (
        'reference', s['n_ep'], s['frac_xi_in'], s['mean_m_xi'], s['frac_com_in'], s['mean_m_com'],
        s['n_landings'], s['landing_xi_in_foot_frac']), flush=True)
    json.dump(res, open(os.path.join(BC, 'diag_xi_capture.json'), 'w'), indent=1)
    print('saved diag_xi_capture.json')
