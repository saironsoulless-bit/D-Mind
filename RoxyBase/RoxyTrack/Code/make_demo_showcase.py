"""make_demo_showcase.py — ROLLBACK-to-MVP: демо-плеер «стоит 12 с + stage2e ck200k (3.77 с, .78 м)».

Собирает Player/demo_showcase.json из готовых эпизодов:
  1) distill_idle_best.json        — MVP «стоит»: 12.67 с (MPJPE .009, ncon 6)
  2) stage2b_stand.json            — stage2b: 3.73 с, .197 м/с, .74 м, alt 3, lift .032
  3) stage2d_ck100k_stand.json     — stage2d ck100k: 3.70 с, .208, .759 м, alt 4, lift .041
  4) stage2e_ck200k_stand.json     — ЭТАЛОН stage2e ck200k: 3.77 с, .204, .777 м, alt 4, lift .045
Формат — тот же, что у roxy_player.html (bones/order/episodes/frames).
meta.data_version = 'stage2e_mvp'  (откат к MVP-коммиту d9a50780).
Запуск: python make_demo_showcase.py
"""
import json, os

ROOT = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack'
P = os.path.join(ROOT, 'Player')
DATA_VERSION = 'stage2e_mvp'
MVP_COMMIT = 'd9a50780'


def main():
    idle = json.load(open(os.path.join(P, 'distill_idle_best.json'), encoding='utf-8'))
    walk_b = json.load(open(os.path.join(P, 'stage2b_stand.json'), encoding='utf-8'))
    walk_d = json.load(open(os.path.join(P, 'stage2d_ck100k_stand.json'), encoding='utf-8'))
    walk_e = json.load(open(os.path.join(P, 'stage2e_ck200k_stand.json'), encoding='utf-8'))
    assert idle['order'] == walk_b['order'] == walk_d['order'] == walk_e['order'] and idle['bones'] == walk_b['bones'] == walk_d['bones'] == walk_e['bones'], 'order/bones mismatch'
    ie = dict(idle['episodes'][0]); we = dict(walk_b['episodes'][0]); wd = dict(walk_d['episodes'][0]); wf = dict(walk_e['episodes'][0])
    ie['ckpt'] = 'MVP distill_policy — СТОИТ 12 с'
    ie['clip'] = 'СТОЙКА (A073, 12 с): наклон вперёд ~9.6°, покачивание ±1° (затухает к ~2.5 с)'
    ie['summary'] = {'survival_s': 12.67, 'mpjpe': 0.009, 'flight': 0.0}
    we['ckpt'] = 'stage2b — переступания/качание (не ходьба)'
    we['clip'] = 'со стойки (3.73 с, .74 м)'
    we['summary'] = {'survival_s': 3.73, 'vfwd': 0.197, 'dist_m': 0.74, 'gait_cycle': 1.0, 'alt': 3, 'lift': 0.032}
    wd['ckpt'] = 'stage2d ck100k — переступания/качание (не ходьба)'
    wd['clip'] = 'со стойки (3.70 с, .759 м)'
    wd['summary'] = {'survival_s': 3.70, 'vfwd': 0.208, 'dist_m': 0.759, 'gait_cycle': 1.0, 'alt': 4, 'lift': 0.041}
    wf['ckpt'] = 'stage2e ck200k — ЭТАЛОН (переступания/качание, не ходьба)'
    wf['clip'] = 'со стойки (3.77 с, .777 м)'
    wf['summary'] = {'survival_s': 3.77, 'vfwd': 0.204, 'dist_m': 0.777, 'gait_cycle': 1.0, 'alt': 4, 'lift': 0.045}
    out = {'bones': idle['bones'], 'order': idle['order'], 'episodes': [ie, we, wd, wf],
           'meta': {'built': 'make_demo_showcase.py', 'data_version': DATA_VERSION,
                    'rollback_commit': MVP_COMMIT,
                    'note': 'ROLLBACK to MVP (d9a50780): стоит 12.03 с (distill) + stage2e ck200k 3.77 с/.78 м — '
                            'переступания/качание, НЕ ходьба. Всё после MVP — в архиве, флаги off.'}}
    json.dump(out, open(os.path.join(P, 'demo_showcase.json'), 'w'), separators=(',', ':'))
    print('demo_showcase.json: episodes', [e['ckpt'] for e in out['episodes']],
          '| frames', [len(e['frames']) for e in out['episodes']], '| data_version', DATA_VERSION)
    txt = '''Roxy demo (ROLLBACK to MVP, data_version=stage2e_mvp)
=====================================================

КАК ОТКРЫТЬ ПЛЕЕР:
  file:///D:/Mind/SAIRON/RoxyBase/RoxyTrack/Player/roxy_player.html?data=demo_showcase.json
  (или: python -m http.server 8931 в папке Player → http://localhost:8931/roxy_player.html?data=demo_showcase.json)

ЧТО В ПЛЕЕРЕ (MVP, коммит d9a50780):
  Эпизод 1: «MVP distill_policy — СТОИТ 12 с»    12.67 с   MPJPE .009, ncon 6/6
  Эпизод 2: stage2b — переступания/качание        3.73 с    v .197 м/с, .74 м, alt 3, lift .032
  Эпизод 3: stage2d ck100k — переступания         3.70 с    v .208, .759 м, alt 4, lift .041
  Эпизод 4: stage2e ck200k — ЭТАЛОН               3.77 с    v .204, .777 м, alt 4, lift .045

  ВАЖНО: это НЕ ходьба. Честно: «стоит 12 с; переступания/качание на .8 м».
  Слева POLICY (жёлтый), справа REFERENCE (голубой). HUD: t, v, tilt, ncon, h, alt.
  Управление: мышь — вращение, колесо — масштаб, Пробел — пауза, ←/→ — кадр, селект эпизода.

GIF (для презентации):
  gif_distill_idle_best.gif   — стоит 12 с (distill MVP)
  gif_stage2e_ck200k_stand.gif — stage2e ck200k (3.77 с, .78 м)
  gif_stage2b_stand.gif         — stage2b 3.73 с

ЧЕКПОИНТЫ MVP: Data/bc/distill_policy.pt, gate_policy.pt, ppo_vel_shape_2e_ck200k.pt
МЕТРИКИ: Data/bc/eval_stage2e_ck200k_stand.json
ОТКАТ: Docs/ROLLBACK.md
'''
    open(os.path.join(P, 'DEMO_README.txt'), 'w', encoding='utf-8').write(txt)
    print('wrote DEMO_README.txt')


if __name__ == '__main__':
    main()
