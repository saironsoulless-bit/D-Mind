"""diag_invdyn.py — задача 3: обратная динамика эталонной ходьбы vs лимиты актуаторов.

Для каждого клипа 21 walking: q=qpos(t), qd=Δq/dt, qdd=Δqd/dt (central diff), mj_inverse → qfrc_inverse (48 dof).
Сравнение |tau| по суставам с forcerange (hip 750, knee 450, ankle 250 Нм).
Если требуемый момент эталона >> лимита — модель принципиально не может воспроизвести эталон;
если << лимита — физика достаточна, проблема в управлении (RL/награде).
"""
import sys, json, os
sys.path.insert(0, r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np
import mujoco
from track_env import RoxyTrackEnv

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'; BC = os.path.join(ROOT, 'Data', 'bc')


def main():
    env = RoxyTrackEnv(); m = env.m; d = env.d
    names = [j['name'] for j in env.r.joints]
    fr = np.abs(m.actuator_forcerange[:, 0])
    cands = json.load(open(os.path.join(BC, 'stable_candidates_v2.json'), encoding='utf-8'))['selected_clips']
    m.opt.disableflags |= int(mujoco.mjtDisableBit.mjDSBL_ACTUATION)
    res = []; worst = {n: 0.0 for n in names}; worst_rms = {n: 0.0 for n in names}
    for c in cands[:6]:
        env._cache.clear(); env.set_clip(c['npz']); Q = env.Q; T = env.T; dt = 1 / 30
        qj = Q[:, 7:]; qdj = np.gradient(qj, dt, axis=0); qddj = np.gradient(qdj, dt, axis=0)
        taus = []
        for t in range(3, T - 3):
            d.qpos[:] = Q[t]; d.qvel[:] = 0.0; d.qvel[6:] = qdj[t]; d.qacc[:] = 0.0
            mujoco.mj_forward(m, d)
            d.qacc[6:] = qddj[t]
            mujoco.mj_inverse(m, d)
            taus.append(d.qfrc_inverse[6:].copy())
        taus = np.array(taus); mx = np.abs(taus).max(axis=0); rms = np.sqrt((taus ** 2).mean(axis=0))
        for i, n in enumerate(names):
            worst[n] = max(worst[n], float(mx[i])); worst_rms[n] = max(worst_rms[n], float(rms[i]))
        res.append(dict(clip=c['clip_id'][-44:], hip=float(mx[names.index('Left_leg_X')]), knee=float(mx[names.index('Left_Knee_X')]),
                        ankle=float(mx[names.index('Left_Foot_X')]), ratio=float((mx / fr).max()),
                        overt=([names[i] for i in np.argsort(-(mx / fr))[:3]])))
        print('%-46s hip %5.1f knee %5.1f ankle %4.1f | max ratio %.2f (%s)' % (
            c['clip_id'][-46:], mx[names.index('Left_leg_X')], mx[names.index('Left_Knee_X')], mx[names.index('Left_Foot_X')],
            float((mx / fr).max()), names[int(np.argmax(mx / fr))]), flush=True)
    m.opt.disableflags &= ~int(mujoco.mjtDisableBit.mjDSBL_ACTUATION)
    print('WORST:')
    for n in ('Left_leg_X', 'Left_Knee_X', 'Left_Foot_X', 'Left_leg_Z', 'Left_Toe_X', 'Spine_X'):
        i = names.index(n); print('  %-12s max %.1f rms %.1f limit %.0f ratio %.2f' % (n, worst[n], worst_rms[n], fr[i], worst[n] / fr[i]))
    json.dump(dict(worst=worst, worst_rms=worst_rms, clips=res), open(os.path.join(BC, 'diag_invdyn.json'), 'w'), indent=1)
    print('saved diag_invdyn.json')


if __name__ == '__main__':
    main()
