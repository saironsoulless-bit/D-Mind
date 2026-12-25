"""cpg_walk.py — победитель фазы A приказа 12-26: CPG (half-center) + tilt-feedback, zero-policy.

Конфиг (grid по 210 вариантам, `Data/bc/cpg_ampgrid2.json`):
    hip_deg=46, knee_deg=100 (масштаб половины амплитуды), kt=0.12 (tilt-feedback по голеностопу),
    выход = q_rest_work ± (amp/2)·(o − mean_o);  hip: −, knee: −  (сгибание = отрицательное).

Результат (5 с, без падения): hip L 23.1° / R 23.7°, knee L 31.6° / R 35.4°, corr(hipL,hipR) = −0.90
(антифаза 180°), период 1.10 с, tilt_mean 15.0°, tilt_max 20.9°, h_min 0.834, ncon_mean 3.43.
"""
import numpy as np
from cpg import CpgMatsuoka

HIP_DEG = 46.0
KNEE_DEG = 100.0
KT = 0.12
# средние значения выхода HCO (замер, 600 шагов по 1/30 с с 8 подшагами)
MEAN_L = 0.3485
MEAN_R = 0.3446


class CpgStepper:
    """CPG-шагатель: ctrl = q_work + сгибания от осциллятора − feedback по наклону."""

    def __init__(self, q_work, idx, hip_deg=HIP_DEG, knee_deg=KNEE_DEG, kt=KT, sub=8):
        self.q_work = np.asarray(q_work, dtype=float)
        self.idx = idx
        self.hip_deg = float(hip_deg); self.knee_deg = float(knee_deg); self.kt = float(kt)
        self.sub = int(sub)
        self.c = CpgMatsuoka(hip_amp_deg=1.0, knee_amp_deg=1.0)

    def reset(self):
        self.c = CpgMatsuoka(hip_amp_deg=1.0, knee_amp_deg=1.0)

    def step(self, dt, env):
        for _ in range(self.sub):
            a, b = self.c.step(dt / self.sub)
        sL = a - MEAN_L; sR = b - MEAN_R
        ctrl = self.q_work.copy()
        ctrl[self.idx['Left_leg_X']] -= np.radians(self.hip_deg / 2.0) * sL
        ctrl[self.idx['Right_leg_X']] -= np.radians(self.hip_deg / 2.0) * sR
        ctrl[self.idx['Left_Knee_X']] -= np.radians(self.knee_deg / 2.0) * sL
        ctrl[self.idx['Right_Knee_X']] -= np.radians(self.knee_deg / 2.0) * sR
        _, quat, td, _ = env.model_state()
        ctrl[self.idx['Left_Foot_X']] += self.kt * td * 0.01
        ctrl[self.idx['Right_Foot_X']] += self.kt * td * 0.01
        return ctrl
