"""eval_torque_shape_stand.py — корректная оценка torque-shaped политики на стойке (TorqueEnv, PD-база gate).

ppo_torque_shape.pt: actor(obs) = residual moment/max_tau (a∈[-1,1]); τ = a·max_tau + PD_gate на каждом подшаге.
"""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np, torch
from torque_env import TorqueEnv
from bc_train_fast import Policy
from ppo_vel import yaw_of
from ppo_torque_shape import TorqueShapeRoll

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')


def main(ckpt, tag='torque_s45_stand', substeps=32):
    env = TorqueEnv(torque_xml=os.path.join(HERE, 'roxy_track_v3_torque_sole.xml'),
                    gains_xml=os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml'))
    env.n_substeps = substeps; env.m.opt.timestep = env.dt_ctrl / substeps
    r = env.ensure_reflex(True, True); r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    ck = torch.load(ckpt, weights_only=False)
    actor = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    actor.load_state_dict({k: v for k, v in ck['state_dict'].items() if not k.startswith('log_std')}, strict=False)
    actor.eval()
    gck = torch.load(os.path.join(BC, 'gate_policy.pt'), weights_only=False)
    gpol = Policy(219, 48, 256)
    gpol.load_state_dict({k: v for k, v in gck['state_dict'].items() if k != 'log_std'}, strict=False); gpol.eval()
    rng = np.random.default_rng(7)
    rows = [{'clip_id': 'stand_work', 'npz': os.path.join(BC, 'stand_work_clip.npz')}]
    roll = TorqueShapeRoll(env, rows, rng, gpol)
    roll.reset(rows)
    vv = []; tt = []; ll = []; alt = 0; last = None; both = 0; n = 0; frames = []
    for k in range(150):
        with torch.no_grad():
            mu = actor(torch.as_tensor(roll.obs[None], dtype=torch.float32)).numpy()[0]
        ob = roll.obs.copy()
        roll.step(np.clip(mu, -1.0, 1.0), ob)
        i = roll.last
        vv.append(i['vfwd']); tt.append(i['tilt']); ll.append(i['foot_h'])
        if i['lc'] and i['rc']: both += 1
        n += 1
        if i['h'] < 0.6 or i['tilt'] >= 25.0: break
    print('%-28s surv %.2f vfwd %.3f tilt %.1f lift %.3f both %d/%d' % (
        os.path.basename(ckpt), n / 30.0, float(np.mean(vv)), float(np.mean(tt)), float(np.max(ll)), both, n))
    print('  (roll.last fields: alt %d, gait_cycle %s, lonly %d, ronly %d)' % (
        roll.n_alt, roll.last.get('gait_cycle'), roll.lonly, roll.ronly))


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(BC, 'ppo_torque_shape_s45.pt'))
