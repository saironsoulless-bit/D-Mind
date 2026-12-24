# Ревизия silent bug: «ран × версия total()»

Дата: 2026-12-24. Источник истины: `git log -S` по `reward_dm.py` / `reward_track.py`.

## Три версии reward и их границы (по git)

| # | версия | период (мск) | что в total() реально входило |
|---|---|---|---|
| A | `reward_track.py` (v2, «tracking 0.65 + vel 0.12 + условный alive») | до 12-23 17:21 | r_pos, r_rot(gate), r_vel, r_alive, r_tilt, r_foot, −r_jerk, **+ root_pos 0.15, root_vel 0.15** (были в total — проверено `git show 8c413159:...`) |
| B | `reward_dm.py` **до фикса** (commit 8c413159 .. 93e98110) | 12-23 17:21 → 12-24 02:07 | r_pose, r_v, r_ee, r_com, r_alive, r_tilt, r_foot, −r_jerk, lam_reg. **НЕ входили: root_pos, root_vel, cp, contact, flight** (components() их не возвращал, total() не суммировал) |
| C | `reward_dm.py` **после фикса** (commit 93e98110+) | с 12-24 02:07 | всё: + root_pos .15, root_vel .15, cp .08, contact .25 (σ.5), flight −.20 |

## Раны по логам (создание/завершение файла = окно рана)

| лог | окно | reward-версия | root | cp | contact/flight |
|---|---|---|---|---|---|
| ppo_train..ppo_train4, ppo_test120k (12-23 13:12–14:01) | BC→PPO v1 | A (reward_track) | да | нет | нет |
| ppo_t5, ppo_t6 (15:23–16:02) | PPO v1b | A | да | нет | нет |
| ppo_t7, ppo_t8 (16:08–16:39) | PPO v1c | A | да | нет | нет |
| ppo_v2, ppo_v3 (16:53–18:23) | PPO v2 (DeepMimic) | **B** | **нет** | **нет** | **нет** |
| ppo_v4..ppo_v16 (18:27–22:17) | PPO v2 итерации | **B** | нет | нет | нет |
| ppo_v17 (12-23 22:24 → 12-24 00:37) | 2.4M ран | **B** | нет | нет | нет |
| ppo_v18, ppo_v19, ppo_v22 (00:51–04:36) | рефлексы/contact-куррикулум/честный ран | **B** до 02:07, затем **C** | B нет / C да | C да | C да |
| ppo_v20, ppo_v21 (02:35–02:52) | contact-куррикулум (2 запуска) | **C** | да | да | да |
| ramp/adapt раны (после 10:00) | ppo_ramp*.py | **C** | да | да | да |

## Вывод для интерпретации прошлых результатов

- Все раны **до 12-24 02:07** (включая 2.4M ран `ppo_v13`, рефлексный ран `ppo_v16`, `ppo_v17`) обучались **без root-pos/root-vel, без CP, без contact/flight** — это надо учитывать, сравнивая их survival/MPJPE.
- С 02:07 (commit 93e98110) reward полный; раны `ppo_v19` (2.6M→3.8M) и далее — с полным total().
- Следствие: «контакт не помогал» — про раны до фикса; после фикса contact/flight уже в total() и в `ppo_v14..v22` контекст другой.
- `test_reward_dm.py` (30 проверок: ключи/формула/mutation/веса) закрывает этот класс ошибок: `total()` обязан учитывать все ключи `components()`.
