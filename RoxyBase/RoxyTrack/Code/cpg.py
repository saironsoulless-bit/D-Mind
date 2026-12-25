"""cpg.py — half-center осциллятор (Matsuoka) для MuJoCo-среды RoxyTrack.

Источник идеи: Unity-прототип `Code/unity/Assets/Editor/RoxyCpgTest.cs` (class Hco: flexor/extensor,
взаимное торможение w, адаптация adapt, тонический вход u). Прямой перенос Hco в MuJoCo-среде насыщался
(выход 0..1, антифазы нет), поэтому используется классический Matsuoka-вариант half-center:

    xf' = (-xf - w*ye - beta*ff + u) / tau
    xe' = (-xe - w*yf - beta*fe + u) / tau
    ff' = (yf - ff) / tau_f ;  fe' = (ye - fe) / tau_f      y = max(0, x)

Две ноги: L и R — два HCO; антифаза получается из взаимного торможения при асимметричном старте
(L: xf=0.05, R: xe=0.05) и подтверждена замером: corr(L,R) = −0.87 при tau=0.10, tau_f=0.30, w=2.5,
beta=2.5, u=1.0 → период 1.08 с.

Выход в MuJoCo (позиционные актуаторы: ctrl = целевой угол сустава):
    hip_X  = q_work_hip  + hip_amp  * o_flex      (сгибание бедра — положительное)
    knee_X = q_work_knee - knee_amp * o_flex      (сгибание колена — отрицательное, hi = 0)
    o_flex = yf / y_max  ∈ [0, 1]  (нормировка на измеренный максимум)
"""
import numpy as np

# параметры по умолчанию (подобраны сканом; см. _matsuoka_scan.py)
DEF_TAU = 0.10
DEF_TAU_F = 0.30
DEF_W = 2.5
DEF_BETA = 2.5
DEF_U = 1.0
DEF_T = 1.08        # период при дефолтных параметрах (замер)
DEF_YMAX = 0.545    # максимум yf при дефолтных параметрах (замер)


class HcoMatsuoka:
    """Один half-center осциллятор (flexor/extensor + адаптация)."""

    def __init__(self, tau=DEF_TAU, tau_f=DEF_TAU_F, w=DEF_W, beta=DEF_BETA, u=DEF_U,
                 xf=0.0, xe=0.0, ff=0.0, fe=0.0):
        self.tau = tau; self.tau_f = tau_f; self.w = w; self.beta = beta; self.u = u
        self.xf = xf; self.xe = xe; self.ff = ff; self.fe = fe

    def step(self, dt):
        yf = max(0.0, self.xf); ye = max(0.0, self.xe)
        dxf = (-self.xf - self.w * ye - self.beta * self.ff + self.u) / self.tau
        dxe = (-self.xe - self.w * yf - self.beta * self.fe + self.u) / self.tau
        dff = (yf - self.ff) / self.tau_f
        dfe = (ye - self.fe) / self.tau_f
        self.xf += dt * dxf; self.xe += dt * dxe
        self.ff += dt * dff; self.fe += dt * dfe
        return self.out

    @property
    def out(self):
        return max(0.0, self.xf)       # flexor-активность


class CpgMatsuoka:
    """Двухногая CPG: L/R — HCO с антифазой via mutual inhibition.

    phase_sin_cos — текущая фаза (2πt/T) для obs; T = период (с, замер 1.08 при дефолтах).
    """

    def __init__(self, T=DEF_T, hip_amp_deg=24.0, knee_amp_deg=24.0, ymax=DEF_YMAX,
                 phase=0.0, phase_set=None, amp_scale=1.0, freq_scale=1.0):
        self.T = float(T) / float(freq_scale)
        # асимметричный старт: L — flexor, R — extensor (иначе оба затухают в 0)
        self.hcoL = HcoMatsuoka(xf=0.05); self.hcoR = HcoMatsuoka(xe=0.05)
        self.hip_amp = float(hip_amp_deg) * np.pi / 180.0
        self.knee_amp = float(knee_amp_deg) * np.pi / 180.0
        self.ymax = float(ymax); self.amp_scale = float(amp_scale)
        self.t = 0.0; self.phase0 = float(phase)

    def step(self, dt):
        oL = self.hcoL.step(dt); oR = self.hcoR.step(dt)
        self.t += dt
        return (float(np.clip(oL / self.ymax, 0.0, 1.0)) * self.amp_scale,
                float(np.clip(oR / self.ymax, 0.0, 1.0)) * self.amp_scale)

    @property
    def phase_sin_cos(self):
        th = 2 * np.pi * self.t / self.T + self.phase0
        return float(np.sin(th)), float(np.cos(th))


def cpg_ctrl(q_work, idx, oL, oR, hip_amp, knee_amp, hipL='Left_leg_X', hipR='Right_leg_X',
             kneeL='Left_Knee_X', kneeR='Right_Knee_X', scale_hip=1.0, scale_knee=1.0):
    """Собрать ctrl-вектор: q_work + CPG-сгибания (hip +, knee −). indices — dict name->i."""
    c = np.array(q_work, dtype=float, copy=True)
    c[idx[hipL]] += hip_amp * oL * scale_hip
    c[idx[hipR]] += hip_amp * oR * scale_hip
    c[idx[kneeL]] -= knee_amp * oL * scale_knee
    c[idx[kneeR]] -= knee_amp * oR * scale_knee
    return c


if __name__ == '__main__':
    c = CpgMatsuoka()
    dt = 1.0 / 30.0
    L = []; R = []
    for k in range(300):
        oL, oR = c.step(dt); L.append(oL); R.append(oR)
    L = np.array(L); R = np.array(R)
    print('oL: %.3f..%.3f mean %.3f | oR: %.3f..%.3f' % (L.min(), L.max(), L.mean(), R.min(), R.max()))
    m = L.mean(); cr = [i for i in range(1, len(L)) if (L[i - 1] - m) * (L[i] - m) < 0 and L[i] > L[i - 1]]
    print('period %.2f s | corr(L,R) %.2f' % ((cr[-1] - cr[0]) * dt / max(1, len(cr) - 1) if len(cr) > 1 else 0,
                                              np.corrcoef(L[30:], R[:-30])[0, 1]))
