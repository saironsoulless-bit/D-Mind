"""make_demo_showcase.py — приказ (8) п.1: демо-плеер «стоит 12 с + ходит 3.73 с».

Собирает Player/demo_showcase.json из двух готовых эпизодов:
  1) distill_idle_best.json  — MVP «стоит»: 12.67 с (стоит 12 с, MPJPE .009, ncon 6)
  2) stage2b_stand.json      — демо-ходьба: 3.73 с, .197 м/с, .74 м, gait 1.00, alt 3, lift .032
Формат — тот же, что у roxy_player.html (bones/order/episodes/frames).
Запуск: python make_demo_showcase.py
"""
import json, os

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
P = os.path.join(ROOT, 'Player')


def main():
    idle = json.load(open(os.path.join(P, 'distill_idle_best.json'), encoding='utf-8'))
    walk_b = json.load(open(os.path.join(P, 'stage2b_stand.json'), encoding='utf-8'))
    walk_d = json.load(open(os.path.join(P, 'stage2d_ck100k_stand.json'), encoding='utf-8'))
    walk_e = json.load(open(os.path.join(P, 'stage2e_ck200k_stand.json'), encoding='utf-8'))
    assert idle['order'] == walk_b['order'] == walk_d['order'] == walk_e['order'] and idle['bones'] == walk_b['bones'] == walk_d['bones'] == walk_e['bones'], 'order/bones mismatch'
    ie = dict(idle['episodes'][0]); we = dict(walk_b['episodes'][0]); wd = dict(walk_d['episodes'][0]); wf = dict(walk_e['episodes'][0])
    ie['ckpt'] = 'MVP distill_policy — СТОИТ'
    ie['clip'] = 'СТОЙКА (A073, 12 с)'
    ie['summary'] = {'survival_s': 12.67, 'mpjpe': 0.009, 'flight': 0.0}
    we['ckpt'] = 'stage2b (ppo_vel_shape_2b.pt) — ХОДИТ'
    we['clip'] = 'ХОДЬБА со стойки (3.73 с, 3 шага, .74 м)'
    we['summary'] = {'survival_s': 3.73, 'vfwd': 0.197, 'dist_m': 0.74, 'gait_cycle': 1.0, 'alt': 3, 'lift': 0.032}
    wd['ckpt'] = 'stage2d ck100k — ХОДИТ (лучшее демо)'
    wd['clip'] = 'ХОДЬБА со стойки (3.70 с, .208 м в с, .759 м, 4 шага, lift .041)'
    wd['summary'] = {'survival_s': 3.70, 'vfwd': 0.208, 'dist_m': 0.759, 'gait_cycle': 1.0, 'alt': 4, 'lift': 0.041}
    wf['ckpt'] = 'stage2e ck200k — ХОДИТ (лучшее демо)'
    wf['clip'] = 'ХОДЬБА со стойки (3.77 с, .204 м в с, .777 м, 4 шага, lift .045)'
    wf['summary'] = {'survival_s': 3.77, 'vfwd': 0.204, 'dist_m': 0.777, 'gait_cycle': 1.0, 'alt': 4, 'lift': 0.045}
    out = {'bones': idle['bones'], 'order': idle['order'], 'episodes': [ie, we, wd, wf],
           'meta': {'built': 'make_demo_showcase.py', 'note': 'Roxy demo: стоит 12.67 s (distill MVP) + ходит 3.73 s / 3 шага / .74 м (stage2b) + 3.70 s /.208/.759 м / 4 шага / lift .041 (stage2d ck100k)'}}
    json.dump(out, open(os.path.join(P, 'demo_showcase.json'), 'w'), separators=(',', ':'))
    print('demo_showcase.json: episodes', [e['ckpt'] for e in out['episodes']],
          '| frames', [len(e['frames']) for e in out['episodes']])
    # short demo README with usage
    txt = '''Roxy demo — «стоит + ходит»
================================

КАК ОТКРЫТЬ ПЛЕЕР:
  file:///<ROOT>/Player/roxy_player.html?data=demo_showcase.json
  (или запустить локальный сервер: python -m http.server 8931 в папке Player, затем
   http://localhost:8931/roxy_player.html?data=demo_showcase.json)

ЧТО В ПЛЕЕРЕ:
  Эпизод 1: «MVP distill_policy — СТОИТ»     12.67 с   MPJPE .009, ncon 6/6
  Эпизод 2: «stage2b — ХОДИТ»                 3.73 с    v .197 м/с, .74 м, gait 1.00, alt 3, lift .032
  Слева POLICY (жёлтый), справа REFERENCE (голубой). HUD: t, v, tilt, ncon, h, alt.
  Управление: мышь — вращение, колесо — масштаб, Пробел — пауза, ←/→ — кадр, селект эпизода.

GIF (для презентации):
  gif_distill_idle_best.gif   — стоит 12 с (distill MVP)
  gif_stage2b_stand.gif       — ходит 3.73 с (stage2b)
  gif_stage2b_walk_*          — лучшие/медианные эпизоды на walk-клипах (не показатель)

ЧЕКПОИНТ stage2b: Data/bc/ppo_vel_shape_2b.pt
МЕТРИКИ: Data/bc/eval_stage2b_stand.json, Docs/STAGE_2B_AND_TORQUE_REPORT.md
'''
    open(os.path.join(P, 'DEMO_README.txt'), 'w', encoding='utf-8').write(txt)
    print('wrote DEMO_README.txt')


if __name__ == '__main__':
    main()
