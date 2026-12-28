# ROLLBACK TO MVP — рабочее состояние = stage2e (коммит d9a50780)

Дата: 2026-12-28 20:30 (EET/MSK). Приказ: откат до MVP, без ранов.

## Что откатили

- **Целевой коммит: `d9a50780`** (27.12.2026 18:56, «STATUS ход 59 — stage2e ck200k критерий выполнен — ФИНАЛЬНОЕ ДЕМО»).
  Это состояние **до приказов (9)–(16)**: stage2e-версия `ppo_vel_shape.py`, `roxy_track_v3_g1gain_sole.xml`,
  4-эпизодное демо, gate .181.
  - Примечание: в приказе был указан `d079008`, но проверка показала, что это коммит 25.12 «PPO σ=.005…» —
    в нём **нет** stage2e, gain-фикса и `ppo_vel_shape.py` (gate там .107). По согласованию выбран `d9a50780`.
- **Отменено 39 коммитов** (`git log --oneline d9a50780..HEAD` — приказы 9–16, всё после MVP):
  stage2g–2j (CoM margin), phase-based 3a–3p, slide-фикс 3o/3p, recov1/recov2, leg-only (Диагностика 1),
  scaleg1 (Диагностика 2), свипы mass05/force2/gain10, curriculum 3k и др.
- Предыдущее состояние сохранено тегом **`pre_rollback_20261228`** (на 3687d916) и бэкапом
  `RoxyBase/_archive/_pre_rollback_state_20261228/`.
- Рабочее дерево `RoxyBase/RoxyTrack` теперь **идентично `d9a50780`** (`git diff d9a50780 -- RoxyBase/RoxyTrack` = 0).

### Что физически сделано

1. `git checkout d9a50780 -- ...` для 2 изменённых файлов: `Code/ppo_vel_shape.py`, `Docs/STATUS_STEP0_STEP1.md`.
2. 158 добавленных после MVP файлов (86 Code, 63 Docs/artifacts, 9 Docs) **перенесены в архив**
   `RoxyBase/_archive/ROXY_RL_PHASE_20261228/{Code,Docs,Data/bc}` (не удалены).
3. 62 файла данных из `Data/bc` (recov/legonly/scaleg1/sweep/phase-eval/gif/diag/peek) → в архив `Data/bc`.
4. Stray `RoxyTrack/STATUS_STEP0_STEP1.md` → `_archive/.../STATUS_STEP0_STEP1_root_stray.md`.
5. Плеер пересобран (он в `.gitignore`, поэтому вручную): `demo_showcase.json` c `meta.data_version=stage2e_mvp`
   и честными подписями; `roxy_player.html` показывает `data_version`; `demo_investor.html` восстановлен из
   MVP-артефакта `d9a50780:Docs/artifacts/demo_investor.html` и подписан «переступания/качание — не ходьба».
6. Тег `pre_rollback_20261228` + коммит «ROLLBACK to MVP».

## Что теперь эталон (не тронуто)

| роль | файл | метрика |
|---|---|---|
| стоит | `Data/bc/distill_policy.pt` | idle 12.03 с, MPJPE .009–.012, ncon 6/6 |
| velocity gate | `Data/bc/gate_policy.pt` | WALKING .181, STAND 5.00, frozen 0 |
| **эталон «stage2e»** | `Data/bc/ppo_vel_shape_2e_ck200k.pt` | **3.77 с, .204 м/с, .777 м, alt 4, lift .045, gait 1.00, tilt 11.8** |
| (история) | `Data/bc/ppo_vel_shape_2b.pt` | 3.73 с, .74 м, alt 3, lift .032 |
| (финал 2e) | `Data/bc/ppo_vel_shape_2e.pt` | 3.17 с, .253, .814 м, alt 4, lift .048 |

Честно: **это не ходьба** — «стоит 12 с; переступания/качание на .8 м» (root до 2.5 с лишь .152 м;
.78 м набегают в падении tilt 25–31°, подъём стопы 2–5 см, slide .045).
**Ходьбы нет.** Всё после MVP — в архиве, флаги off.

## Конфиг stage2e (сверено с логом `Data/bc/ppo_vel_shape_2e.log`, НЕ по памяти)

Заголовок лога: `W_VEL 1.20 W_UP 0.60 W_ALIVE 0.50 W_GAIT 0.40 W_LIFT 1.70 W_DS 0.40 | tilt_term 25 | clip stand`.
- `W_VEL 1.20`, `W_UP .60`, `W_ALIVE .50`, `W_GAIT .40` (непрерывный single-support), `W_LIFT 1.70`, `W_DS .40`,
  `tilt_pen = −2·max(0, tilt−20°)`, `tilt_term = 25°`, `LIFT_TARGET .045`, `LIFT_SIGMA .025`, `W_SHUF .25`, `w_lift 1.7`
- init stage2d ck100k, 400k, clip_mode stand, `stand_work_clip.npz` (5 с), obs 219.
- **Всё post-MVP отсутствует в коде** (проверено grep: w_slide/soft_term/leg_only/w_prog/w_lock/w_rec/com_mode/
  gait_mode/w_head/phase_T/term_margin/hard_phase = 0 вхождений в `ppo_vel_shape.py`).
- Аргументы stage2e-версии: steps, rollout, epochs, minibatch, lr, lr_floor, lr_max, ent, sigma, kl_target,
  reflex_scale, init, out, prefix, seed, eval_every, eval_ep, clip_mode, w_up, w_gait, w_lift, w_ds, w_vel, w_shuf,
  lift_target, lift_sigma. Никаких новых флагов.

## Флаги, которые теперь OFF по умолчанию (их больше нет в коде)

После отката в `ppo_vel_shape.py` **отсутствуют** (не просто off, а удалены из кода; остались в архиве):
`--w_slide`, `--slide_term`, `--soft_term`, `--push`, `--w_rec`, `--leg_only`, `--w_prog`, `--w_lock`,
`--w_yaw_rate`, `--w_stall`, `--com_mode`, `--w_com`, `--gait_mode`, `--phase_T`, `--v_target`, `--w_head`,
`--term_margin`, `--hard_phase`, `--hard_statue`, `--phase_tol`, `--w_up` default .6 (как в stage2e).
→ **любое значение по умолчанию = stage2e**. Phased/root-progress/slide/one-sided/recовери/leg-only/scale —
выключены и в архиве.

## Проверка отката (артефакты)

- `git diff d9a50780 -- RoxyBase/RoxyTrack` = **0 строк** (рабочее дерево = MVP-коммит).
- Headless Edge (`Code/rollback_player_check.py`), скриншоты в `Player/rollback_shots/`:
  `pageerrors: []`, meta = `4 эпизод(а) · 51 костей · data_version=stage2e_mvp · сборка make_demo_showcase.py`;
  idle HUD (кадр 60): `t 2.03s · MPJPE 0.011 · ncon 6 · h 0.863`;
  stage2e HUD (кадр 60): `t 2.00s · MPJPE 0.000 · ncon 3 · h 0.880 · v 0.152 · tilt 12.7° · alt 3`.
- GIF на месте: `Data/bc/gif_distill_idle_best.gif` (12.67 с, не переписан), `gif_stage2e_ck200k_stand.gif`
  (3.77 с, sha256 EB3611520DD68D13…), `gif_stage2b_stand.gif`, `gif_stage2e_final_stand.gif`.
- `Player/demo_showcase.json`: 4 эпизода (idle 380 кадров, stage2b 112, stage2d 111, stage2e 113),
  `meta.data_version=stage2e_mvp`, `meta.rollback_commit=d9a50780`.

## Где архив

`RoxyBase/_archive/ROXY_RL_PHASE_20261228/` — 397 файлов, ~150 МБ:
`Code/` (86), `Docs/` (9 отчётов: PHASE_BASED_GAIT_REPORT, REWARD_ARITH_ONEsided, ROOT_PROGRESS_3G_REPORT,
SLIDE_METRIC_AND_FIX_REPORT, RECOVERY_RUN_REPORT, RECOVERY_RUN2_REPORT, PROPORTIONS_AND_LEGONLY_REPORT,
GAIT_CRITERION_AND_FALL_DIAGNOSIS, MVP_FINAL_AND_RL_ARCHIVE), `Data/bc/` (все 3a–3p, 2g–2j, recov1/2, legonly,
scaleg1, sweep, gif/eval/diag), `Player/` (phase3*.json, legonly/scaleg1/recov2).
Плюс `_archive/_pre_rollback_state_20261228/` — бэкап 4 изменённых плеер/код-файлов перед откатом.

## Запрещено до нового приказа

- **Никаких ранов** (recovery, phase, slide, leg-only, scale и т.д.).
- Не менять модель/массу/CoM/obs/датасет.
- Не называть это «ходьбой»; подпись: «стоит 12 с; переступания/качание — не ходьба».
- Не включать post-MVP флаги без отдельного приказа.

## Дополнение (после отката): корректные GIF — подписи пересобраны

- В stage2e/stage2b GIF-подпись была «shaped stand-clip (walking)» — **неверно**. Исправлено в
  `Code/eval_shape_stand_gif.py`: подпись верхней строки → `stage2e MVP: perestupaniya/kachanie - NE HODBA`,
  `clip` → `stage2e MVP: perestupaniya (ne hodba)`, meta → `data_version: stage2e_mvp`.
- GIF пересобраны из тех же чекпоинтов (это eval, не ран): `gif_stage2e_ck200k_stand.gif` (38 кадров),
  `gif_stage2b_stand.gif`, `gif_stage2e_final_stand.gif`. Метрики совпали точно:
  stage2e ck200k — surv 3.77, vfwd .204, dist .777, tilt 11.8, lift .045, alt 4 (как в eval_stage2e_ck200k_stand.json).
- `gif_distill_idle_best.gif` не пересобирался (idle 12 с, MPJPE .009, ncon 6/6).
- Кадры-скриншоты: `Player/rollback_shots/` (rollback_full, rollback_idle_f60, rollback_stage2e_f60,
  _peek_stage2e_gif_first, _peek_stage2e_mid, _peek_distill_idle_first).
- Проверка: HUD плеера `data_version=stage2e_mvp`; meta 4 эпизода; idle HUD t 2.03s MPJPE .011 ncon 6;
  stage2e HUD t 2.00s v .152 tilt 12.7 alt 3 (кадр 60).
- **Никаких ранов** (только eval_end GIf из готовых чекпоинтов).
