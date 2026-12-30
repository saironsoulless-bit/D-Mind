"""diag_policy_deadcheck.py — «заморожен ли выход сети»: вариабельность действия по разным obs,
величина последнего слоя, реакция на возмущение наблюдения."""
import sys, os, json, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
import ppo_capture_step as C

BC = C.BC


def sens(env, pol, name):
    # соберём obs в траектории (без push) и посчитаем разброс выхода по эпизоду
    env._cache.clear(); env.set_clip(C.CLIP); env.reset(frame=0)
    OBS = []; ACT = []
    for k in range(120):
        with torch.no_grad():
            a = pol(torch.as_tensor(env.obs()[None], dtype=torch.float32)).numpy()[0]
        OBS.append(env.obs().copy()); ACT.append(a.copy())
        env.step(np.clip(a, env.lo, env.hi))
        if env.d.qpos[1] < .6: break
    OBS = np.array(OBS); ACT = np.array(ACT)
    # разброс выхода по траектории (среднее по суставам std, градусы)
    std_traj = math.degrees(float(ACT.std(0).mean()))
    # отклик на возмущение obs: подать OBS[0] и OBS[0]+noise(0.1*std obs)
    with torch.no_grad():
        mu0 = pol(torch.as_tensor(OBS[0][None], dtype=torch.float32)).numpy()[0]
        mu1 = pol(torch.as_tensor(OBS[-1][None], dtype=torch.float32)).numpy()[0]
        # реакция на смену кадра: |a(obs_t) - a(obs_0)|
    react = math.degrees(float(np.abs(mu1 - mu0).mean()))
    # веса последнего слоя
    net = pol.net if hasattr(pol, 'net') else None
    wl = None
    if net is not None:
        for m in net.modules():
            if isinstance(m, torch.nn.Linear): wl = m.weight.detach().numpy(); bl = m.bias.detach().numpy()
    # разброс действия внутри эпизода (macroscopically: max-min)
    rng = math.degrees(float((ACT.max(0) - ACT.min(0)).mean()))
    return dict(name=name, n=len(ACT), std_deg=round(std_traj, 3), range_deg=round(rng, 3),
                react_obs_deg=round(react, 3), lastW_mean_abs=(round(float(np.abs(wl).mean()), 4) if wl is not None else None),
                lastB_mean_abs=(round(float(np.abs(bl).mean()), 4) if bl is not None else None),
                mu_abs_mean_deg=round(math.degrees(float(np.abs(ACT).mean())), 2))


if __name__ == '__main__':
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= .3; r.damper *= .3; r.vest_k *= .3
    out = []
    for f in ('ppo_capture_t3d.pt', 'ppo_capture_t3c.pt', 'ppo_capture_t1b_ck151k.pt',
              'ppo_capture_step.pt', 'ppo_vel_shape_2e_ck200k.pt', 'distill_policy.pt'):
        pol, _ = load_policy(os.path.join(BC, f))
        o = sens(env, pol, f); out.append(o); print(o, flush=True)
    json.dump(out, open(os.path.join(BC, 'diag_policy_deadcheck.json'), 'w'), indent=1)
