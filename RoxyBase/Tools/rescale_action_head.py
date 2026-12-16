"""
ПЕРЕСЧЁТ ВЫХОДА ПРИ РАСШИРЕНИИ РЫЧАГА.

ПРОБЛЕМА. Действие сети — это доля от размаха сустава: угол = a * cap.
Чекпоинт этапа 1 обучен при cap (бедро 6°, колено 10°, стопа 4°, вбок 4°)
и выдаёт крошечные a. Если в сцене поставить cap (20°, 30°, 8°, 12°), тот
же выход a даёт втрое больший угол — стойка рассыпается.

ЗАМЕР, который это доказал: чекпоинт stand17 в сцене с малым рычагом —
1 падение из 12; тот же чекпоинт в сцене с широким рычагом — 11 из 12.

ЧТО ДЕЛАЕМ. Масштабируем ВЫХОДНОЙ слой (mu) так, чтобы начальное поведение
в новой сцене было БИТ В БИТ как в старой: a_new = a_old * (cap_old / cap_new).
Тогда углы на старте те же, стойка та же, но у политики появляется запас
хода до нового cap — можно поднимать ногу на 5 см и шагать.

Порядок каналов действий (RoxyStanceAgent.LegJoints x 2):
  Left leg fwd, Left leg side,
  Right leg fwd, Right leg side,
  Left Knee fwd, Left Knee side,
  Right Knee fwd, Right Knee side,
  Left Foot fwd, Left Foot side,
  Right Foot fwd, Right Foot side

Запуск:
    python rescale_action_head.py <in.pt> <out_dir> <behavior> \
        <hip_old> <hip_new> <knee_old> <knee_new> <ankle_old> <ankle_new> <side_old> <side_new>
пример:
    python rescale_action_head.py results/stand17/.../checkpoint.pt results/stage2_init RoxyStance  6 20  10 30  4 8  4 12
"""
import os
import sys
import torch


def main():
    if len(sys.argv) < 12:
        print(__doc__)
        return 1
    src, out_dir, behavior = sys.argv[1], sys.argv[2], sys.argv[3]
    hip_o, hip_n, knee_o, knee_n, ank_o, ank_n, side_o, side_n = map(float, sys.argv[4:12])

    f_hip = hip_o / hip_n
    f_knee = knee_o / knee_n
    f_ank = ank_o / ank_n
    f_side = side_o / side_n

    # по 6 каналов на сустав: [fwd, side]
    factors = [f_hip, f_side, f_hip, f_side,
               f_knee, f_side, f_knee, f_side,
               f_ank, f_side, f_ank, f_side]

    ck = torch.load(src, map_location="cpu", weights_only=False)
    pol = ck["Policy"]
    kw = "action_model._continuous_distribution.mu.weight"
    kb = "action_model._continuous_distribution.mu.bias"

    if kw not in pol:
        print("ОШИБКА: нет action head (это не continuous-политика?)")
        return 2

    n_out = pol[kw].shape[0]
    if n_out != len(factors):
        print(f"ОШИБКА: выходов {n_out}, а факторов {len(factors)}")
        return 2

    before = pol[kw].clone()   # копия ДО масштабирования (для проверки)
    with torch.no_grad():
        for i, f in enumerate(factors):
            pol[kw][i] *= f
            if kb in pol:
                pol[kb][i] *= f

    print("# факторы по каналам: " + ", ".join(f"{f:.3f}" for f in factors))
    print(f"# это означает: a_new = a_old * {factors[0]:.3f} (бедро), "
          f"{factors[2]:.3f} (колено), {factors[8]:.3f} (стопа)")

    dst_dir = os.path.join(out_dir, behavior)
    os.makedirs(dst_dir, exist_ok=True)
    dst = os.path.join(dst_dir, "checkpoint.pt")
    torch.save(ck, dst)
    print(f"# записано: {dst}")

    # проверка: выход эквивалентен
    chk = torch.load(dst, map_location="cpu", weights_only=False)["Policy"]
    w0 = before
    w1 = chk[kw]
    ratios = [(w1[i] / w0[i]).mean().item() if w0[i].abs().mean() > 1e-9 else float("nan")
              for i in range(n_out)]
    ok = all(abs(r - factors[i]) < 1e-3 for i, r in enumerate(ratios) if r == r)
    print(f"# ПРОВЕРКА: отношения по каналам = {[round(r, 3) for r in ratios]}")
    print(f"# ПРОВЕРКА: соответствуют заданным = {ok}")
    return 0 if ok else 3


if __name__ == "__main__":
    sys.exit(main())
