"""
ИНИЦИАЛИЗАЦИЯ «КАК БУДТО СЕТЬ ВЫКЛЮЧЕНА».

ЗАЧЕМ. Требование заказчика: на этапе стойки политика должна вести себя
1:1 как при выключенной сети. Но:
  • необученная сеть выдаёт СЛУЧАЙНЫЕ действия (std≈1), а при размахе
    команд ±25° это физически валит куклу за 2-3 с;
  • обученная ранее политика имеет σ≈0.65-0.87 (замер чекпоинта stand8),
    то есть даже её «средний» выход хорош, а сэмплы — нет.

ЧТО ДЕЛАЕМ. Берём существующий чекпоинт (нужные формы входов/выходов и
нормализатор) и правим только action head:
  • mu.weight = 0, mu.bias = 0  -> детерминированное действие РОВНО 0,
    то есть в точности «сеть выключена»;
  • log_sigma = -2.3           -> σ ≈ 0.10: исследование есть, но 0.6°
    при размахе 6° — это не падение.

Тогда обучение начинается из доказанной стойки, а не из случайного шума,
и налоги (скольжение/поза/ширина/величина действия) удерживают оптимум
в этой же точке.

Запуск:
    python make_stance_zero_init.py <in.pt> <out_dir> <behavior>
пример:
    python make_stance_zero_init.py results/stand16/RoxyStance/checkpoint.pt results/stance_zero_init RoxyStance
"""
import os
import sys
import torch


def main():
    if len(sys.argv) < 4:
        print(__doc__)
        return 1
    src, out_dir, behavior = sys.argv[1], sys.argv[2], sys.argv[3]
    sigma_target = -2.3

    ck = torch.load(src, map_location="cpu", weights_only=False)
    pol = ck["Policy"]

    key_w = "action_model._continuous_distribution.mu.weight"
    key_b = "action_model._continuous_distribution.mu.bias"
    key_s = "action_model._continuous_distribution.log_sigma"

    for k in (key_w, key_b, key_s):
        if k not in pol:
            print(f"ОШИБКА: нет ключа {k} (это не continuous-политика?)")
            return 2

    before_w = float(pol[key_w].abs().mean())
    with torch.no_grad():
        pol[key_w].zero_()
        pol[key_b].zero_()
        pol[key_s].fill_(sigma_target)

    print(f"# mu.weight: |w|_mean {before_w:.4f} -> 0.0")
    print(f"# mu.bias   -> 0.0")
    print(f"# log_sigma -> {sigma_target} (sigma = {torch.exp(torch.tensor(sigma_target)):.3f})")
    print(f"# детерминированное действие при любом входе = 0 -> стойка как без сети")

    dst_dir = os.path.join(out_dir, behavior)
    os.makedirs(dst_dir, exist_ok=True)
    dst = os.path.join(dst_dir, "checkpoint.pt")
    torch.save(ck, dst)
    print(f"# записано: {dst}")

    # проверка
    chk = torch.load(dst, map_location="cpu", weights_only=False)["Policy"]
    w_zero = torch.all(chk[key_w] == 0)
    b_zero = torch.all(chk[key_b] == 0)
    sig = chk[key_s].flatten().tolist()
    print(f"# ПРОВЕРКА: mu.weight нулевой={w_zero}, mu.bias нулевой={b_zero}, "
          f"log_sigma={[round(s, 2) for s in sig][:4]}...")
    return 0 if (w_zero and b_zero) else 3


if __name__ == "__main__":
    sys.exit(main())
