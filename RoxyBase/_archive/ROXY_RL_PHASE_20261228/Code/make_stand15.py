"""make_stand15.py — приказ (9) п.3: кап эпизода 5 с → 15 с (450 шагов).

Станд-клип (stand_work_clip.npz) — статичная поза (root_pos одинаков на всех 150 кадрах),
поэтому просто тайлим его x3 до 450 кадров = 15 с при 30 Гц.
"""
import numpy as np, os

BC = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc'
SRC = os.path.join(BC, 'stand_work_clip.npz')
DST = os.path.join(BC, 'stand_work_clip_15s.npz')


def main():
    d = np.load(SRC, allow_pickle=True)
    out = {}
    for k in d.files:
        a = d[k]
        if a.ndim >= 1 and a.shape[0] == 150:
            out[k] = np.concatenate([a, a, a], axis=0)
        else:
            out[k] = a
    np.savez(DST, **out)
    print('wrote', DST, 'frames', out['local_quat'].shape[0], 'T(s)', out['local_quat'].shape[0] / 30.0)


if __name__ == '__main__':
    main()
