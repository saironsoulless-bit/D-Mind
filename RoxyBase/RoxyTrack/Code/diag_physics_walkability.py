"""diag_physics_walkability.py — задача 3 приказа 12-26: может ли MuJoCo-модель Roxy ходить 0.5 м/с?

Проверки:
1. Актуаторы: тип (position), gain, forcerange, фактический момент при максимальном отклонении ctrl от q.
2. Нужный момент: инвентарь — масса 96.7, CoM .83; момент для разгона/удержания (M·a·L), сравнение с forcerange.
3. Подошвы: 6 капсул, ширина/длина опоры; CoM height; масса.
4. Эксперимент «может ли ходить»: reference-pose PD / эталонная кинематика — насколько эталонная ходьба вообще
   воспроизводится PD-трекингом (action = ref angles, наши рефлексы 0.30×): survival, speed.
5. Проверка симметрии: одинаковы ли левые/правые лимиты/силы (проверка на несимметричный баг).
"""
import sys, json, os
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
from track_env import RoxyTrackEnv

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC = os.path.join(ROOT, 'Data', 'bc')


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    m = env.m
    names = [j['name'] for j in env.r.joints]; idx = {n: i for i, n in enumerate(names)}
    out = {}
    print('=== 1. Актуаторы ===')
    for n in ('Left_leg_X', 'Left_Knee_X', 'Left_Foot_X', 'Right_leg_X'):
        i = idx[n]
        fr = m.actuator_forcerange[i]
        print('%-14s gain %.0f  forcerange [%.0f, %.0f]  ctrlrange [%.2f, %.2f]  kp %.0f kd %.0f' % (
            n, m.actuator_gainprm[i, 0], fr[0], fr[1], m.actuator_ctrlrange[i, 0], m.actuator_ctrlrange[i, 1], env.kp[i], env.kd[i]))
    print('   forcerange all: min %.0f max %.0f' % (m.actuator_forcerange[:, 0].min(), m.actuator_forcerange[:, 1].max()))
    print('   ctrllimited %d/%d forcelimited %d/%d' % (m.actuator_ctrllimited.sum(), m.nu, m.actuator_forcelimited.sum(), m.nu))

    print('=== 2. Масса/геометрия ===')
    mass = float(np.sum(m.body_mass))
    com = env.d.subtree_com[1].copy()
    print('   mass %.2f kg, CoM height (rest) %.3f m' % (mass, com[1]))
    ys = env._sole_heights(env.d)
    print('   sole heights (rest) min %.4f max %.4f' % (ys.min(), ys.max()))
    L = [round(float(2 * (m.geom_size[g, 1] + m.geom_size[g, 0])), 3) for g in env._sole]
    print('   capsule lengths', L, 'radius 0.03')
    # support polygon size at rest q_work
    qw = np.load(os.path.join(BC, 'q_rest_work.npy'))
    env._cache.clear(); env.set_clip(os.path.join(BC, 'stand_work_clip.npz')); env.reset(frame=0)
    pts = []
    for i, g in enumerate(env._sole):
        c = env.d.geom_xpos[g]; R = env.d.geom_xmat[g].reshape(3, 3); ax = R[:, 2] * m.geom_size[g, 1]
        for s in (-1, 1): pts.append((c[0] + s * ax[0], c[2] + s * ax[2]))
    pts = np.array(pts)
    print('   support: x [%.3f, %.3f] width %.3f | z [%.3f, %.3f] length %.3f' % (pts[:, 0].min(), pts[:, 0].max(),
          pts[:, 0].max() - pts[:, 0].min(), pts[:, 1].min(), pts[:, 1].max(), pts[:, 1].max() - pts[:, 1].min()))

    print('=== 3. Динамика: нужный момент ===')
    g = 9.81
    # оценка: инверсный маятник: для наклона theta от вертикали нужен момент m*g*h*sin(theta)
    for th in (5, 10, 20, 30):
        needed = mass * g * com[1] * np.sin(np.radians(th))
        print('   tilt %2d deg: static ankle torque needed %.0f Nm ; hip for leg swing (m_leg*g*d) ~ %.0f' % (th, needed, 0))
    # фактический max момент: gain * ctrl_range (примерно)
    for n in ('Left_leg_X', 'Left_Knee_X', 'Left_Foot_X'):
        i = idx[n]
        print('   %-12s gain*ctrlrange ~ %.0f Nm ; forcerange %.0f' % (n, m.actuator_gainprm[i, 0] * abs(m.actuator_ctrlrange[i, 1]), abs(m.actuator_forcerange[i, 0])))
    print('   (forcerange — жёсткий предел момента; gain*ctrlrange — команда, обрезаемая forcerange)')

    print('=== 4. Эксперимент: PD-трекинг эталонной ходьбы (action = ref A) ===')
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    rows = []
    for ci in (0, 2, 5, 10, 17):
        c = cands[ci]
        env._cache.clear(); env.set_clip(c['npz']); T = env.T
        f0 = 60
        env.reset(frame=f0)
        sv = 0; d0 = env.d.qpos[[0, 2]].copy()
        for k in range(150):
            t = min(env.frame + 1, T - 1)
            a = np.clip(env.A[t], env.lo, env.hi)
            env.step(a); sv += 1
            if env.d.qpos[1] < 0.6: break
        v = float(np.linalg.norm(env.d.qpos[[0, 2]] - d0))
        rows.append(dict(clip=c['clip_id'][-40:], surv=round(sv / 30, 2), dist=round(v, 3)))
        print('   %-40s surv %.2f s dist %.2f m' % (c['clip_id'][-40:], sv / 30, v), flush=True)
    out['pd_ref'] = rows

    # 5. симметрия
    print('=== 5. Симметрия L/R ===')
    for a, b in (('Left_leg_X', 'Right_leg_X'), ('Left_Knee_X', 'Right_Knee_X'), ('Left_Foot_X', 'Right_Foot_X')):
        i, j = idx[a], idx[b]
        print('   %s [%.2f, %.2f] vs %s [%.2f, %.2f] | forcerange L %.0f R %.0f' % (
            a, env.lo[i], env.hi[i], b, env.lo[j], env.hi[j], m.actuator_forcerange[i, 0], m.actuator_forcerange[j, 0]))

    out.update(mass=mass, com_height=float(com[1]), forcerange_hip=float(abs(m.actuator_forcerange[idx['Left_leg_X'], 0])),
               forcerange_knee=float(abs(m.actuator_forcerange[idx['Left_Knee_X'], 0])),
               forcerange_ankle=float(abs(m.actuator_forcerange[idx['Left_Foot_X'], 0])),
               support=dict(x=[float(pts[:, 0].min()), float(pts[:, 0].max())], z=[float(pts[:, 1].min()), float(pts[:, 1].max())]))
    json.dump(out, open(os.path.join(BC, 'diag_physics_walkability.json'), 'w'), indent=1)
    print('saved diag_physics_walkability.json')


if __name__ == '__main__':
    main()

