"""survey_sway_reps.py — настоящие 'качание' представители: осциллирующие политики с vmean≈0,
но |v| заметным (движение вперёд-назад/в стороны без прогресса).
Считаем reward v2 (пересчитанные веса) для них — проверить, что качание ниже стояния."""
import sys, os, json
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np
import roxy_model
roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
from track_env import RoxyTrackEnv
import ppo_vel_shape_v2 as P
import reward_v2_arith as A

BC = os.path.join(os.path.dirname(HERE), 'Data', 'bc')
RE = json.load(open(os.path.join(BC, 'reward_v2_arith_reweight.json')))['weights']
P.W_ALIVE = RE['alive']; P.W_VEL = RE['r_vel']; P.W_UP = RE['r_up']; P.W_GAIT = RE['r_gait']
P.W_LIFT = RE['r_lift']; P.W_DS = RE['r_ds']; P.W_SHUF = RE['r_shuf']; P.W_COM = RE['r_com']
P.W_PROG = RE['r_root_prog']; P.W_LOCK = RE['r_lock']; P.W_YAW_RATE = RE['r_yaw_rate']
P.W_STALL = 0.0; P.W_SLIDE = RE['r_slide']; P.W_TIMING = RE['r_timing']
P.LIFT_TARGET = 0.045; P.LIFT_SIGMA = 0.025; P.TILT_LIN_W = 0.4

CAND = ['ppo_vel_shape_3f_ck200k.pt', 'ppo_vel_shape_3e_ck301k.pt', 'ppo_vel_shape_3e.pt',
        'ppo_vel_shape_2b_ck200k.pt', 'ppo_vel_shape_3j_ck200k.pt', 'ppo_vel_shape_3d_ck301k.pt',
        'ppo_vel_shape_2i_ck100k.pt', 'ppo_vel_shape_3a_ck700k.pt', 'distill_policy.pt']


def main():
    env = RoxyTrackEnv(); r = env.ensure_reflex(True, True)
    r.spring *= 0.3; r.damper *= 0.3; r.vest_k *= 0.3
    out = []
    for ck in CAND:
        clip = 'idle' if ck == 'distill_policy.pt' else 'stand'
        try:
            o = A.run(env, ck, clip); o['scenario'] = 'качание'; out.append(o)
            print('%-30s %-5s n %3d rew %+.3f v %+.3f (|v|) single %.2f tilt %.1f' % (
                ck, clip, o['n'], o['rew_mean'], o['vprog_mean'], o['single_frac'], o['tilt_mean']), flush=True)
        except Exception as e:
            print('ERR', ck, str(e)[:120])
    json.dump(out, open(os.path.join(BC, 'reward_v2_arith_sway_reps.json'), 'w'), indent=1)


if __name__ == '__main__':
    main()
