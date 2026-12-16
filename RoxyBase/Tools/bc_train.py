"""BC-претрейн сети на датасете стабилизатора.

Вход:  Docs/dataset/stab_dataset.csv  (episode,t, o0..o83, a0..a19)
Выход: results/bc1/RoxyStance/checkpoint.pt  — чекпоинт в формате mlagents
       (сеть 84 -> 128 -> 128 -> 20, linear mu, log_sigma=-2.3)

Нормировка целей: команды стабилизатора — в ГРАДУСАХ; сеть выдаёт действия
в [-1,1], которые агент умножает на размахи: бедро 20, колено 30, стопа 8,
корпус 8, шея 6, бок 12 (см. RoxyStanceAgent.CapFwd / legSideDeg).
"""
import numpy as np
import torch
import torch.nn as nn

CSVS = [r"C:\SAIRON\RoxyBase\Docs\dataset\stab_dataset2.csv",
        r"C:\SAIRON\RoxyBase\Docs\dataset\dagger1.csv",
        r"C:\SAIRON\RoxyBase\Docs\dataset\dagger2.csv",
        r"C:\SAIRON\RoxyBase\Docs\dataset\dagger3.csv",
        r"C:\SAIRON\RoxyBase\Docs\dataset\dagger4.csv"]
OUT = r"C:\SAIRON\RoxyBase\results\bc11\RoxyStance\checkpoint.pt"
INIT = r"C:\SAIRON\RoxyBase\results\obs85_init\RoxyStance\checkpoint.pt"

N_OBS, N_ACT = 84, 20


def load():
    xs, ys, eps = [], [], []
    for CSV in CSVS:
        with open(CSV, "r", encoding="utf-8") as f:
            f.readline()
            for line in f:
                p = line.rstrip("\n").split(",")
                if len(p) < 2 + N_OBS + N_ACT:
                    continue
                v = [float(x.replace(",", ".")) for x in p[2:2 + N_OBS + N_ACT]]
                xs.append(v[:N_OBS]); ys.append(v[N_OBS:]); eps.append(p[0])
    return np.asarray(xs, np.float32), np.asarray(ys, np.float32), np.asarray(eps)


def action_caps():
    # порядок каналов: на сустав (fwd, side); суставы: leg, leg, knee, knee, foot, foot, spine, chest, neck, head
    fwd = [20, 20, 30, 30, 8, 8, 8, 8, 6, 6]
    caps = []
    for c in fwd:
        caps += [c, 10.0]  # legSideDeg = 10 в агенте
    return np.asarray(caps, np.float32)


def main():
    X, Ydeg, E = load()
    print("data", X.shape, Ydeg.shape)
    caps = action_caps()
    # ONNX ML-Agents делит выход на 3: act = clip(mu,-3,3)/3. Значит цель
    # обучения должна быть mu = 3 * (команда/размах), иначе сеть в движке
    # командует втрое слабее (замер: 5.5-7.5° ошибки при точных весах).
    # ЦЕЛЬ — ДЕЙСТВИЕ в [-1,1] (как раньше): в C# act = clip(mu,-3,3)/3*3 = mu,
    # то есть mu должен быть равен действию. Масштаб ×3 здесь НЕ нужен
    # (замер: с ×3 сеть командует втрое сильнее и падает за 0.9-1.7 с).
    Y = np.clip(Ydeg / caps, -1.0, 1.0)

    # ВАЛИДАЦИЯ ПО ЭПИЗОДАМ (без утечки по соседним кадрам)
    uniq = np.unique(E)
    rng = np.random.RandomState(0)
    va_eps = set(uniq[rng.rand(len(uniq)) < 0.1])
    va = np.array([i for i in range(len(X)) if E[i] in va_eps])
    tr = np.array([i for i in range(len(X)) if E[i] not in va_eps])
    print("val episodes", len(va_eps), "rows train/val", len(tr), len(va))
    Xtr, Ytr = torch.from_numpy(X[tr]), torch.from_numpy(Y[tr])
    Xva, Yva = torch.from_numpy(X[va]), torch.from_numpy(Y[va])

    # нормализация входов (как в mlagents)
    # НОРМИРОВКУ УБИРАЕМ: в движке normalizer-слой может примениться дважды
    # (encoder + processors), и сеть получает другой вход, чем при обучении.
    # Наблюдения уже в [-1,1], поэтому mean=0, var=1 — нормировка тождественна.
    mean = np.zeros(N_OBS, np.float32)
    var = np.ones(N_OBS, np.float32)
    MEAN_T = torch.from_numpy(mean)
    VAR_T = torch.from_numpy(var)

    class Net(nn.Module):
        def __init__(self):
            super().__init__()
            self.b1 = nn.Linear(N_OBS, 128)
            self.b2 = nn.Linear(128, 128)
            self.mu = nn.Linear(128, N_ACT)

        def forward(self, x):
            xn = (x - MEAN_T) / torch.sqrt(VAR_T)
            # SWISH — как в ONNX-графе ML-Agents (Sigmoid+Mul), иначе веса не
            # соответствуют экспортированной сети (замер: tanh-веса + swish-граф = 7.5°).
            h = self.b1(xn); h = h * torch.sigmoid(h)
            h = self.b2(h); h = h * torch.sigmoid(h)
            return self.mu(h)

    net = Net()
    opt = torch.optim.Adam(net.parameters(), lr=1e-3)
    lossf = nn.MSELoss()
    ntr = len(Xtr)
    for ep in range(1, 61):
        perm = torch.randperm(ntr)
        tot = 0.0
        for i in range(0, ntr, 4096):
            b = perm[i:i + 4096]
            opt.zero_grad()
            loss = lossf(net(Xtr[b]), Ytr[b])
            loss.backward()
            opt.step()
            tot += loss.item() * len(b)
        if ep % 5 == 0 or ep == 1:
            with torch.no_grad():
                pv = net(Xva)
                mse = ((pv - Yva) ** 2).mean().item()
                mae_deg = (torch.abs(pv - Yva) * torch.from_numpy(caps)).mean().item()
            print(f"ep {ep:2d} train_mse {tot / ntr:.5f} val_mse {mse:.5f} val_MAE {mae_deg:.2f} deg")

    # --- собираем чекпоинт в формате mlagents ---
    ck = torch.load(INIT, map_location="cpu", weights_only=False)
    pol = ck["Policy"]
    pol["network_body.observation_encoder.processors.0.normalizer.running_mean"] = torch.from_numpy(mean)
    pol["network_body.observation_encoder.processors.0.normalizer.running_variance"] = torch.from_numpy(var)
    pol["network_body.processors.0.normalizer.running_mean"] = torch.from_numpy(mean)
    pol["network_body.processors.0.normalizer.running_variance"] = torch.from_numpy(var)
    pol["network_body._body_endoder.seq_layers.0.weight"] = net.b1.weight.detach().clone()
    pol["network_body._body_endoder.seq_layers.0.bias"] = net.b1.bias.detach().clone()
    pol["network_body._body_endoder.seq_layers.2.weight"] = net.b2.weight.detach().clone()
    pol["network_body._body_endoder.seq_layers.2.bias"] = net.b2.bias.detach().clone()
    pol["action_model._continuous_distribution.mu.weight"] = net.mu.weight.detach().clone()
    pol["action_model._continuous_distribution.mu.bias"] = net.mu.bias.detach().clone()
    pol["action_model._continuous_distribution.log_sigma"] = torch.full((1, N_ACT), -2.3)
    import os
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    torch.save(ck, OUT)
    print("saved", OUT)


if __name__ == "__main__":
    main()
