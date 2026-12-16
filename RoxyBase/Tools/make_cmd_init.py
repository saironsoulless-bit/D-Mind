"""
РАСШИРЕНИЕ ЧЕКПОИНТА: 32 наблюдения -> 34 (добавлены две команды).

ЗАЧЕМ. Command-based политика получает в наблюдения команду (скорость и
«в тебя бросают?»). Это две новые размерности в КОНЦЕ вектора наблюдений.
Простого «продолжить обучение» тут мало: старый чекпоинт имеет входной
слой 32x128, и mlagents не загрузит его в сеть с 34 входами — обучение
молча начнётся с нуля, то есть потеряется база «стойка + спасение».

ЧТО ДЕЛАЕТ СКРИПТ. Дописывает во входной слой два НУЛЕВЫХ столбца и в
нормализатор два нулевых средних с единичной дисперсией. При команде
(speed=0, balls=0) нормализованный вход двух новых нейронов равен 0,
поэтому поведение сети в точности прежнее: новый вход ничего не добавляет,
пока команда не отличается от нуля.

ОПТИМИЗАТОР сбрасывается (state очищается): моменты Adam привязаны к
форме параметров, и после расширения слоя они невалидны. param_groups
сохраняются, веса политики и критика — тоже.

Запуск:
    python make_cmd_init.py <in_checkpoint.pt> <out_dir> <behavior_name>
пример:
    python make_cmd_init.py results/save4/RoxyGate/checkpoint.pt results/cmd_init RoxyCmd
"""
import os
import sys
import torch


def expand_matrix(w, add_cols, fill=0.0):
    """(out, in) -> (out, in+add_cols) с нулевыми новыми столбцами."""
    out_f, in_f = w.shape
    nw = torch.full((out_f, in_f + add_cols), fill, dtype=w.dtype)
    nw[:, :in_f] = w
    return nw


def expand_vec(v, add, fill=0.0):
    n = torch.full((v.shape[0] + add,), fill, dtype=v.dtype)
    n[:, ] = 0
    nv = torch.zeros(v.shape[0] + add, dtype=v.dtype)
    nv[: v.shape[0]] = v
    nv[v.shape[0]:] = fill
    return nv


def patch_state_dict(sd, from_obs, to_obs, tag):
    added = 0
    for k in list(sd.keys()):
        v = sd[k]
        if not torch.is_tensor(v):
            continue
        if k == "network_body._body_endoder.seq_layers.0.weight":
            assert v.shape[1] == from_obs, f"{tag}: {k} has {v.shape[1]} inputs, expected {from_obs}"
            sd[k] = expand_matrix(v, to_obs - from_obs)
            added += 1
        elif k.endswith("normalizer.running_mean"):
            assert v.shape[0] == from_obs, f"{tag}: {k} has {v.shape[0]}, expected {from_obs}"
            sd[k] = expand_vec(v, to_obs - from_obs, 0.0)
            added += 1
        elif k.endswith("normalizer.running_variance"):
            assert v.shape[0] == from_obs, f"{tag}: {k} has {v.shape[0]}, expected {from_obs}"
            sd[k] = expand_vec(v, to_obs - from_obs, 1.0)
            added += 1
    return added


def main():
    if len(sys.argv) < 4:
        print(__doc__)
        return 1
    src, out_dir, behavior = sys.argv[1], sys.argv[2], sys.argv[3]
    from_obs, to_obs = 32, 34

    print(f"# загрузка {src}")
    ck = torch.load(src, map_location="cpu", weights_only=False)

    policy = ck["Policy"]
    n1 = patch_state_dict(policy, from_obs, to_obs, "Policy")

    critic = ck.get("Optimizer:critic", {})
    n2 = patch_state_dict(critic, from_obs, to_obs, "critic")

    # оптимизатор: моменты Adam привязаны к форме параметров -> сбрасываем
    opt = ck.get("Optimizer:value_optimizer", {})
    if isinstance(opt, dict) and "state" in opt:
        opt["state"] = {}
    n3 = 0

    print(f"# расширено тензоров: policy {n1}, critic {n2}, оптимизатор сброшен")
    print(f"# вход body: {tuple(policy['network_body._body_endoder.seq_layers.0.weight'].shape)}")
    print(f"# нормализатор: {tuple(policy['network_body.observation_encoder.processors.0.normalizer.running_mean'].shape)}")

    dst_dir = os.path.join(out_dir, behavior)
    os.makedirs(dst_dir, exist_ok=True)
    dst = os.path.join(dst_dir, "checkpoint.pt")
    torch.save(ck, dst)
    print(f"# записано: {dst}")

    # Проверка: контрольные веса старой части не изменились
    again = torch.load(dst, map_location="cpu", weights_only=False)["Policy"]
    old = torch.load(src, map_location="cpu", weights_only=False)["Policy"]
    w_old = old["network_body._body_endoder.seq_layers.0.weight"]
    w_new = again["network_body._body_endoder.seq_layers.0.weight"]
    same = torch.allclose(w_new[:, :from_obs], w_old)
    zero = torch.all(w_new[:, from_obs:] == 0)
    print(f"# ПРОВЕРКА: старые 32 столбца совпадают={same}, новые 2 столбца нулевые={zero}")
    return 0 if (same and zero) else 2


if __name__ == "__main__":
    sys.exit(main())
