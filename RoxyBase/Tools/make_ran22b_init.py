"""RAN 22b: инициализация от RAN 21c (138 наблюдений) под новую сеть 179 наблюдений.

Как и make_bc8_init_v3: первый слой 128x138 расширяем до 128x179 нулями справа
(новые 41 канал = 39 целей + 2 флага команды), значит старая политика работает
как раньше, пока новые входы не начнут обучаться. mu не масштабируем (тело то же).
"""
import torch, os

SRC = r"C:\SAIRON\RoxyBase\results\_ARCHIVE\RAN21c_stance\RoxyStance_ran21c_10M.onnx"
CKPT = r"C:\SAIRON\RoxyBase\results\ran21c\RoxyStance\RoxyStance-9999981.pt"
OUT = r"C:\SAIRON\RoxyBase\results\ran22b_init\RoxyStance\checkpoint.pt"
OLD, NEW = 138, 179

os.makedirs(os.path.dirname(OUT), exist_ok=True)
ck = torch.load(CKPT, map_location="cpu", weights_only=False)
pol = ck["Policy"]
key = "network_body._body_endoder.seq_layers.0.weight"
W = pol[key]
assert W.shape == (128, OLD), W.shape
new = torch.zeros(W.shape[0], NEW, dtype=W.dtype)
new[:, :OLD] = W
pol[key] = new
# нормализаторы (на случай если normalize когда-то включат)
for k in list(pol.keys()):
    if "normalizer.running_mean" in k:
        v = pol[k]; nv = torch.zeros(NEW, dtype=v.dtype); nv[:OLD] = v[:OLD]; pol[k] = nv
    if "normalizer.running_variance" in k:
        v = pol[k]; nv = torch.ones(NEW, dtype=v.dtype); nv[:OLD] = v[:OLD]; pol[k] = nv
print("first layer:", tuple(pol[key].shape), "| zeros in new cols:", int(pol[key][:, OLD:].abs().sum()))
# состояние тренера не переносим (новый ран): в RAN21c оптимизатор имеет тензоры
# 138-й размерности -> Adam падает на шаге обновления (size of tensor a (138) must
# match 179). Удаляем ВСЕ ключи оптимизатора, тренер создаст их заново.
for k in list(ck.keys()):
    if k.startswith("Optimizer"):
        del ck[k]
print("keys left:", list(ck.keys()))
torch.save(ck, OUT)
print("saved", OUT)
