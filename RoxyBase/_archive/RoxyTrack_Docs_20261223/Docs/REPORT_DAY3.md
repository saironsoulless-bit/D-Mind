# RoxyTrack — отчёт (день 2–3): манифест, ретаргет, старт pretrain

Дата: 2026-12-22 (вечер). Рабочая папка: `D:\Mind\SAIRON\RoxyBase\RoxyTrack\`.
`RoxyBase\RoxyProject` не изменялся. Актуатор не изменялся. Один новый ран: **ran_rt01**.

> ⚠️ **ОБНОВЛЕНИЕ 2026-12-23 (важно).** Визуальная проверка (viewer) показала, что ретаргет 148 367 npz
> из `Data\retargeted` **бракованный**: не было зеркалирования X (в BVH-источниках left на +X, у Roxy на −X)
> → руки/ноги скрещены, плечи 169–174° при лимите ±20°. Плюс баг BVH-FK: position-каналы складывались
> с OFFSET (Bandai: наклон 46° вместо 4°, SOMA Hips 201 см вместо 99.9). После исправлений (зеркало X +
> FK) directed визуально корректен; IK на исправленных целях визуально корректен и в лимитах (но directed
> в лимиты не укладывается). Подробности, таблица вердиктов и плитки: **`Docs\RETARGET_VIEWER.md`**.
> `ran_rt01`/`ran_rt02` обучены на зеркальных целях — списать; до пересчёта всех 148k обучение не возобновлять.

---

## 0. TL;DR — где мы

| Пункт плана | Статус | Число |
|---|---|---|
| Структура `RoxyTrack\` (Data/raw, Data/retargeted, Data/splits, Code, Docs, Results) | сделано | 6 каталогов + Data/raw/… |
| `Data/manifest.csv` | сделано | **152 832 строки**, 13 датасетов, 6 форматов |
| Дедупликация локальной анимации/мокапа | сделано | BVH: 9 591 файл → **6 147 уникальных** (−3 444 дубля); FBX/GLB: 2 пары дублей + пара .blend/.blend1 |
| Публичные датасеты (LAFAN1, 100STYLE, CMU, BONES-SEED) | скачано и проверено | LAFAN1 77 BVH (zip 140 МБ через git-lfs), 100STYLE 810 BVH (MD5 Zenodo совпал), CMU 2 548 BVH (2 181 уник.), BONES-SEED: g1.tar.gz 23.5 ГБ + soma_uniform.tar.gz 45.19 ГБ = **142 220 BVH** (78 суставов, 120 fps) |
| AMASS / OMOMO | просканировано то, что уже на диске | AMASS 4 288 npz (ACCAD 252, BMLmovi 1801, DanceDB 153, CMU 2082), 15.95 ч; OMOMO — в `Data/raw/data/` только `.p`+`.npy` объектов, SMPL-поз нет → ретаргет отложен |
| Ретаргет BVH → Roxy | **ПОЛНОСТЬЮ ЗАВЕРШЁН** (0 fail) | **148 367 клипов** в `Data/retargeted/` (npz с 21 костью: local_quat, root_pos, world_quat, world_pos); SOMA-ретаргет завершился 22:56 (142 220/142 220, 3327 с) |
| MuJoCo-модель трекера | сделано | `Code\roxy_track.xml`: 21 звено, 55 qpos, 54 DOF, **48 приводов**, 49 шарниров, 96.74 кг; rest совпадает с Unity-скелетом до 0.000 м; ограничения/жёсткости — из RoxyMuscles (`ankle 100 Н·м`) |
| Reward-компоненты + юнит-тесты до обучения | сделано | `Code\reward_track.py`, `Code\test_reward_track.py`: **23/23 PASS** |
| PPO-трекер (одна политика на всё тело) | **ран ran_rt01 завершён** (150 000 шагов) | 150 000 шагов, 17 509 эпизодов, 1991.5 с (~33 мин); толчки `push_prob=0.02`, рефлекс растяжения всегда в env; финальная оценка: MPJPE **0.243 м**, длина эпизода **9.4 кадра** (0.31 с), tilt 17.7° — политика ОБУЧИЛАСЬ ОЧЕНЬ СЛАБО (см. §5) |
| Fine-tune стиля Roxy, команды `s`, style-latent | **не начато** — до этого нужен работающий pretrained-трекер | — |

**Честно:** день 2–3 (данные + ретаргет + запуск обучения) закрыт полностью: 148 367 ретаргетированных клипов, 0 fail, среда проверена числами. Но **pretrained трекер пока НЕ работает как репертуар**: после 150k шагов PPO средняя длина эпизода 9.4 кадра из 300 (было ~7–12 в начале), MPJPE 0.24 м (на уровне «стоит в rest»), падает через ~0.3 с. Это стартовая недотренированная политика; требуется либо больше шагов/лучший алгоритм (BC-warm-start с референсных углов), либо доработка. Не выдаю желаемое за результат.

---

## 1. Скачанные датасеты (Data/raw/…)

| Датасет | Как скачано | Размер | Проверка | Содержимое |
|---|---|---:|---|---|
| **LAFAN1** (Ubisoft) | `git clone --depth 1` + `git lfs pull` (git-lfs 3.5.1; понадобился `git checkout -f HEAD` из-за защиты от хуков и `GIT_LFS_SKIP_SMUDGE=1` на клоне) | zip `lafan1.zip` 144 051 503 Б (~137 МБ) + распакован | `tar -tf lafan1.zip` → 77 BVH + скрипты; в zip реальные размеры (не LFS-указатели 134 Б) | 77 BVH, 22 сустава, 69 каналов, 30 fps, 496 672 кадров, **4.60 ч** |
| **100STYLE** (Zenodo record 8127870) | `curl.exe -L --retry 5 -o 100STYLE.zip "https://zenodo.org/records/8127870/files/100STYLE.zip?download=1"` | `100STYLE.zip` 1 468 515 354 Б; распаковано `100STYLE/` (810 файлов, 4.5 ГБ) | **MD5 = 3CF627852FD8192024C04A8D0EF49583** — совпал с checksum Zenodo API; `tar -tf` OK | 100 стилей × 5 вариаций (+10?) = **810 BVH**, 23 сустава, 72 канала, 60 fps, 4 779 750 кадров, **22.13 ч**. Второй файл `100Style-Labelled-Data.zip` (14.07 ГБ) не качался — не нужен для BVH-ретаргета |
| **CMU MoCap** | `git clone --depth 1 https://github.com/una-dinosauria/cmu-mocap.git` (зеркало cgspeed/Bruce Hahne; сам `mocap.cs.cmu.edu` с хоста не отвечает — таймаут) | 2 548 BVH, 8.49 ГБ | 2 548 файлов разобраны, 0 ошибок | 31 сустав, 96 каналов, 120 fps, 3 930 461 кадр, **9.10 ч**; уникальных по содержимому **2 181** (354 группы дублей внутри CMU, 367 файлов) |
| **BONES-SEED (g1)** — зеркало `QiqiZHANGAbel/seed-bucket` (bucket API HF, без gating) | `curl -L -C - .../buckets/QiqiZHANGAbel/seed-bucket/resolve/g1.tar.gz` | **23 499 973 647 Б** (23.5 ГБ) | HTTP 200; `tar -tf` → 142 346 записей; извлечён 1 CSV-образец `g1/csv/240918/body_check_001__A548.csv` | G1 CSV: 36 колонок = Frame + 3 root_translate + 3 root_rotate + 30 joint_dof; для ретаргета G1 пока НЕ использовался (другой скелет, Unitree G1) |
| **BONES-SEED (soma_uniform)** — оттуда же | `curl -L -C - .../soma_uniform.tar.gz` | **45 188 088 297 Б** (42.08 ГБ) → распаковано **142 220 BVH** (~90+ ГБ) | HTTP 200; `scan_soma_bvh.py` (12 процессов, 160 с): 142 220 файлов, **0 ошибок**, 78 суставов, 240 каналов, 120 fps (120.0048), 1 037 913 с = **288.3 ч** | `soma_uniform/bvh/<date>/<task>__<actor>[_M].bvh`; **71 088 из 142 220 — `_M` зеркальные (is_mirror=True)**, уникальных движений 71 132 |
| BONES-SEED metadata | `curl .../metadata/seed_metadata_v004.csv` + LICENSE.md + README.md | CSV 146 411 608 Б; LICENSE 21 781 Б | 142 220 строк × 51 колонка, 522 актёра; пакеты: Locomotion 74 488, Communication 21 493, Interactions 14 643, Dances 11 006, Gaming 8 700, Everyday 5 816, Sport 3 993, Other 2 081 | 51 колонка; использовано для инвентаря |
| BONES-SEED второе зеркало `QuestorOS/seed-bucket` | не качалось | — | HF API bucket 200 (541 файл), содержимое то же | достаточно первого зеркала |
| **AMASS** (уже на диске) | — | ACCAD 0.24 ГБ, BMLmovi 1.52, DanceDB 1.88, CMU 8.49 (часть в raw/cmu) | `scan_amass.py`: 4 288 `.npz` (+shape.npz исключены), 0 fail | `poses (T,156)` = 52 сустава × 3 (axis-angle, SMPL-H), `trans (T,3)`, `betas 16`, `dmpls 8`, `mocap_framerate`; 6 426 979 кадров = **15.95 ч**. **Ретаргет НЕ сделан**: нет SMPL-H модели (`.pkl`) на диске |
| **OMOMO** (уже на диске) | `Data/raw/data/` | 22.98 ГБ | — | `train_diffusion_manip_window_120_cano_joints24.p` 1.9 ГБ + 8 145 `.npy` (object BPS); это не SMPL-позы — для трекинга тела не использовано |
| Gated | BONES-SEED на HF `bones-studio/seed` (gated=auto) — **не запрашивалось**; HiPHI — не запрашивалось | — | — | зеркало `QiqiZHANGAbel/seed-bucket` дало g1, soma_uniform, metadata без токена |

Сводка скачиваний: `Data/download_log.csv` (9 строк: url, local_path, status, size, md5, note).

---

## 2. Инвентаризация и дедупликация

### 2.1 BVH (`Data/bvh_inventory.csv`, `bvh_inventory_dedup.csv`, `Data/soma_inventory.csv`)

| Датасет | Файлов | Уникальных по содержимому | Помечено dup_of | fps | суставы / каналы |
|---|---:|---:|---:|---|---|
| LAFAN1 | 77 | 77 | 0 | 30.0003 | 22 / 69 |
| 100STYLE | 810 | 810 | 0 | 59.9988 | 23 / 72 |
| CMU_MoCap | 2 548 | 2 181 | 367 | 120.0 | 31 / 96 |
| BandaiNamco (канон: `D:\Mind\BandaiMocap\dataset`) | 3 079 | 3 079 | 0 | 30.0 | 22 / 132 |
| BandaiNamco_dup (`D:\Mind\Bandai namco\...\master\dataset`) | 3 077 | 3 077 | 3 077 | 30.0 | 22 / 132 |
| SomaUniform (BONES-SEED) | 142 220 | 142 220 | 0 | 120.0048 | 78 / 240 |
| **Итого** | **151 811** | **148 367** | **3 444** | | |

Как считали:
- **BandaiMocap vs Bandai namco.** Одинаковые имена в 3 077 из 3 077. Сырой SHA-256 не совпал ни у одного (3 077 diff), но после нормализации перевода строк (`\r\n → \n`) **3 077/3 077 совпали байт-в-байт** (`A: 256 116 байт с CRLF, B: 255 790 байт с LF, normalized equal: True, diff lines: 0`). То есть `Bandai namco\...\master` — это git-клон с LF-переводом; берём `BandaiMocap` как канон. Уникальные 2 лишних файла только в `BandaiMocap`: `dataset-1_walk_active_002.bvh.fixed.bvh`, `dataset-1_walk_normal_001.bvh.fixed.bvh`.
- **CMU.** 367 файлов помечены `dup_of` (354 группы); пример: `014/14_31.bvh == 014/14_36.bvh`, `063/63_01.bvh == 064/64_01.bvh`.
- **SOMA:** 142 220 BVH, 0 дублей; 71 088 `_M` — зеркальные версии (is_mirror=True по метаданным), 71 132 оригинальных движений.
- **Между датасетами пересечений нет** (разные скелеты/данные). Нормализованный sha256 пишется в `bvh_inventory_dedup.csv` (`norm_sha256`, `dup_of`, `is_dup`).

### 2.2 FBX / GLB (`Code\local_fbx_glb_manifest.json`, Blender 5.3 headless)

- 48 уникальных файлов (Roxy/Animations 14 FBX + 2 GLB/1 GLTF + Roxy/Animations/retargeted + Bandai namco Locomotion/ROXY/Sitt/Talk stand + Roxy.fbx/scene.gltf). **47 импортировались, 1 — нет**: `Bandai namco\Locomotion\scene.gltf` без `scene.bin` (битая ссылка) — отмечено как fail.
- Дубли по SHA-256: `fnaf_help_wanted_2__roxy.glb` в `Roxy/Animations/source` == `Bandai namco/Locomotion/Sitt`; `roxanne_wolf_with_all_of_her_animations.glb` в `Roxy/Animations/source` == `Bandai namco/ROXY/source` (99 755 360 Б); `test_retarget.blend == test_retarget.blend1`.
- Крупные носители анимаций (Blender):
  - `roxanne_wolf_with_all_of_her_animations.glb`: 137 костей, 24 fps, **122 action**, сумма 710.5 с, max 38.9 с;
  - `fnaf_help_wanted_2__roxy.glb`: 136 костей, **22 action**, сумма 66.96 с;
  - `Roxy.fbx`: 135 костей, **106 action**, сумма 846.1 с (max 31.1 с);
  - `scene.gltf`: 53 action (не открылся без bin); Mixamo-локальные FBX — 1 action каждый (jump 1.67 с, strafe/turn ~0.7–1.6 с и т. д.);
  - Bandai namco FBX (Locomotion, Sitting Talking, Standing Arguing, Talking) — 1 action, 30–45 с, 99 костей.

### 2.3 Stage12_Master (Roxy-нативный стиль)

UnityPy 1.25.4 распаковал плеер `D:\Mind\SAIRON\Roxy\Stage12_Master\RoxyMaster12_Data`: **130 AnimationClip**, все `sample_rate = 30.0`, не legacy, не compressed, суммарно **729.6 с**, min 0.1 с, max 38.87 с; 5 клипов помечены loop. Имена: 116 `W_*` (в т.ч. 38 `W_ROXY_000NN_Anim`, `W_Roxy_Walk_LOOP`, `W_Roxy_Run_LOOP`, `W_Roxy_Idle_LOOP`, Rolls/Intro/PepTalk/Raceway/Search/Stun/Vent) и 14 `R_*` (R_Walking, R_Fast_Run, R_Jumping, R_Dwarf_Idle и их зеркальные R_R_*). Данные в `Data/stage12_clips.json`, запись в `manifest.csv` (роль `roxy_style`, retarget_ok=`native`).

### 2.4 `Data/manifest.csv` (итоговый, пересобран после завершения SOMA)

Колонки: `clip_id, dataset, source_path, format, role, n_frames, fps, duration_s, n_joints, n_channels, n_actions, retarget_ok, retarget_note, dup_of, size_bytes`.

Итого **152 832 строки** (пересобрать: `python Code\make_manifest_v2.py`):

| dataset | строк | role | duration, ч |
|---|---:|---|---:|
| SomaUniform | 142 220 | mocap (78 joints, 120 fps) | 288.32 |
| AMASS_ACCAD / BMLmovi / DanceDB / CMU | 252 / 1 801 / 153 / 2 082 | mocap_smplh | 0.08 / 0.03 / 3.73 / 7.20 |
| CMU_MoCap (BVH) | 2 181 | mocap | 9.10 |
| 100STYLE | 810 | mocap | 22.08 |
| BandaiNamco | 3 079 | mocap | 3.91 |
| LAFAN1 | 77 | mocap | 4.60 |
| Stage12_Master_Roxy | 130 | roxy_style | 0.11 |
| Roxy_source (GLB) / Mixamo_local / BandaiNamco_FBX | 2 / 14 / 31 | roxy_style_or_mixamo | — |
| **всего** | **152 832** | | |

`retarget_ok` в манифесте: **`yes` 148 367** (все BVH/SOMA-ретаргеты), `no` 4 288 (AMASS, нужна SMPL-H модель), `native` 130 (Stage12), `raw_source` 47 (FBX/GLB). `manifest_summary.json` содержит разбивки.

---

## 3. Ретаргет BVH → Roxy — ЗАВЕРШЁН полностью

`Code\retarget_bvh.py`, `batch_retarget.py`, `batch_retarget_mp.py`; статус: `Data\retarget_status.csv` (**148 367 строк, ok=1 у всех, fail=0**).

### 3.1 Метод

1. В источнике (BVH) считаем FK: мировые позиции суставов `pos_s[t,j]`, `rot_s[t,j]` (парсер `bvh_io.py`, проверен на LAFAN1/100STYLE/CMU/Bandai/SOMA).
2. Для каждой кости Roxy: rest-вектор `rvec` = (кончик − начало) из `Data/roxy_skeleton.json` (Unity-сцена StageStance_Measure, rest-позиции/кватернионы 167 узлов); исходный вектор `v` = (tip_src − base_src). Минимальный поворот `q_delta: rvec → v`; мировая ориентация Roxy `wq[b] = q_delta * rest_world_quat[b]`.
3. `local_quat[t,b] = wq[parent]⁻¹ · wq[b]`; знак кватерниона непрерывен по времени. Для `Head`/`Hand` (кончик = сам сустав) — `q_rel` от первого кадра.
4. Корень: `root_pos[t]` = позиция таза источника × `scale = roxy_hip_height / median(source hip − min foot y)` (~0.82 м / высота таза источника), с сохранением траектории XZ; Y = (hip − foot_min)·scale + rest foot y.
5. FPS ресемплится к **30** (LAFAN1 30.0003 → 30; 100STYLE 59.9988 → 30; CMU 120 → 30; Bandai 30 → 30; SOMA 120.0048 → 30).
6. **FK Roxy** `world_pos` (T,21,3) считается из `wq` и rest-смещений; `world_quat` (T,21,4).
7. Выход npz: `local_quat`, `root_pos`, `world_quat`, `world_pos`, `fps`, `names`, `scale`, `src_fps`.

### 3.2 Проверка качества

- На LAFAN1 `walk1_subject1` (7840 кадров): `root_pos` Y 0.70–0.91 м, XZ-траектория проходит 0→10 м как исходник; `world_pos` ноги Y 0.08–0.25 м, Z 0→4.36 м (шаги); голова Y 1.25–1.28 м.
- FK против rest-скелета Roxy в MuJoCo: **все 21 тело — ошибка позиций 0.000 м** (§4).
- **Финальный прогон: LAFAN1 77/77, 100STYLE 810/810, CMU_MoCap 2181/2181, BandaiNamco 3079/3079, SomaUniform 142220/142220 — итого 148 367 ok, 0 fail.** SOMA-ретаргет: `batch_retarget_mp.py SomaUniform 10 30`, 10 воркеров, старт 22:04, финиш 22:56, 3327 с.
- Выборочная проверка 200 случайных SOMA npz: 0 bad (local_quat.shape[0]≥1, world_pos (T,21,3)).

### 3.3 Итог по данным (22:56)

| dataset | npz ok | кадров после ретаргета (30 fps) | исходные часы | размер npz |
|---|---:|---:|---:|---:|
| LAFAN1 | 77 | 496 672 | 4.60 | 0.4 ГБ |
| 100STYLE | 810 | 2 390 487 | 22.13 | 1.9 ГБ |
| CMU_MoCap | 2 181 | 983 420 | 9.10 | 0.7 ГБ |
| BandaiNamco | 3 079 | 421 936 | 3.91 | 0.3 ГБ |
| SomaUniform | 142 220 | 31 192 082 | 288.31 | 25.2 ГБ |
| **всего** | **148 367** | **35 094 597 (≈325 ч)** | **≈328 ч** | **≈28.5 ГБ** (Data/retargeted) |

**Сплиты** (`Code\make_splits.py`, train/val/test по 10/10/10% на датасет, без утечки клипов): **train 118 692 / val 14 838 / test 14 837** (`Data\splits\{train,val,test}.csv`). По датасетам: train — LAFAN1 61, 100STYLE 648, CMU 1744, Bandai 2463, SOMA 113 776; val — 8 / 81 / 219 / 308 / 14 222; test — 8 / 81 / 218 / 308 / 14 222.

---

## 4. Среда трекинга и тесты (до обучения)

### 4.1 MuJoCo-модель `Code\roxy_track.xml` (`build_mujoco.py`)

- Источник: `Anatomy_RAN30\inventory.json` (сцена StageStance_Measure) + `Data\roxy_skeleton.json`.
- 21 звено RoxyTrack (Hips — корень `freejoint`; остальные 20 — на шарнирах), **55 qpos, 54 DOF, 48 приводов**, 96.74 кг, 22 тела (мир + 21).
- Оси: primary `m_Axis`, secondary `m_SecondaryAxis` (ортогонализованы), Z = X×Y; лимиты — из сцены: бедро X −120…30°, Y ±120°, Z ±45°; колено X −131…0° (одна ось); стопа X ±15°, Y ±40°, Z ±25°; локоть −137…0°; спина X ±10°, Y/Z ±20°; грудь ±15°/±25°/±25°; шея ±20°/±40°/±40°; голова ±20°/±35°/±35°; плечо/рука — ±15°/±20°/±20° и ±90° по трём осям; Toe −60…5°.
- Гравитация: Y-вниз `gravity="0 -9.81 0"`, пол повёрнут `quat="0.7071068 -0.7071068 0 0"`, коллизионные сферы тел. **Проверка**: qpos0 у всех 21 тел = rest-позиции Roxy, err=0.000 м; qpos0 Hips [0, 0.866, −0.001]; ncon=0; после 50 шагов с нулевым ctrl root.y=0.815 (стоит на полу, ncon=7).
- Приводы: `act_<bone>_X/Y/Z` (48 моторов), ctrlrange = ±maxForce группы (`hip 750, knee 450, ankle 100 (0.4×250), toe 60, torso 350, neck 150, shoulder 90, elbow 60`); в env — PD: `tau = kp*(q_des − q) − kd*qd`, `q_des = action * half_range` (action=0 → rest), клип по ctrlrange.

### 4.2 Reward (`Code\reward_track.py`) и юнит-тесты (`test_reward_track.py`)

- `e_pose = mean_bones 2·arccos(|<q_a,q_b>|)` (рад); `e_pos = mean_bones ||p_a − p_b||` (м); `r_track = exp(−e_pose/σ_pose) · exp(−e_pos/σ_pos)`, σ_pose=0.20 рад (~11.5°), σ_pos=0.10 м; `torso_tilt` — угол up-вектора Chest от вертикали; `r_alive = 1` если `height ≥ 0.80·nominal_h` и `tilt ≤ 65°`, иначе 0.
- В env: `rew = r_track + 0.15·upright + 0.02 − 1e-8·Σctrl²`, при падении −0.5; done при `frame ≥ clip.T−1`, `ep_steps ≥ 300` или падении.
- **23/23 PASS**: identity→e=0, r=1; r∈[0,1] и точная формула; монотонность по позиции/повороту (30/60/90° → ровно rad); симметрия; инвариантность к знаку кватерниона; alive на границах; torso_tilt 0 при yaw, 30° при roll; NaN не глотается; форма (30,).

### 4.3 Окружение трекинга `Code\track_env.py` (`RoxyTrackEnv`)

- 48-мерное действие → целевые углы PD; 30 Гц (подшаги MuJoCo dt=0.004); наблюдение **239**: root pos/quat/lin/ang vel (13), q/qd (96), ref_rel_pos (63), cur_rel_pos − ref_rel_pos (63), phase/sin/cos/прогресс/fps (4); рефлекс растяжения (PD к rest + таргет) **всегда включён**; толчки с первого дня (`push_prob=0.02`, случайный горизонтальный импульс 15 Н·с × U(0.5,1.5) на корень); CPG-фаза в наблюдениях.
- Скорость: 508 шагов/с одиночно; ~75 шаг/с в PPO-ране (4 потока torch).

---

## 5. Ран `ran_rt01` — PPO, одна политика на всё тело (ЗАВЕРШЁН)

- `Code\train_track.py`: MLP 239→128→128→48, tanh, Normal-политика (logstd init −0.7), Adam 3e-4, horizon 128, 2 эпохи, return-to-go по dense `r_track` с λ=0.95, γ=0.99, ent-coef 0.001, clamp grad 0.5.
- Конфиг: `--steps 150000 --clips 16 --seed 0 --push 0.02`; 16 клипов — по 4 случайных из train-сплита каждого LAFAN1/100STYLE/CMU/Bandai. **Один ран** (`Results\ran_rt01`), `policy.pt` каждые 3 обновления, в конце `policy_final.pt`, `train_log.json`, `train_stdout.log`.
- Итог: **150 000 шагов, 17 509 эпизодов, 1991.5 с (~33 мин), ~75 шаг/с**. `mean_len_last20` всё время держится **7–9.8 кадров** (0.23–0.33 с) при max 300; `mean_ret_last20` колеблется 0.44–0.77 без роста. Модель падает (alive=0) почти сразу после старта: стартовая политика не удерживает куклу.
- **Финальная оценка** `eval_track.py` на `policy_final.pt` (val-сплит, 8 клипов, детерминированное среднее μ):
  - MPJPE **0.243 м**; foot clearance 0.087 м; средняя скорость таза 0.796 м/с; tilt 17.68°; длина эпизода **9.4 кадра** (0.31 с); с толчками 9.6 кадра.
  - Для сравнения: нетренированный/промежуточный замер (шаг ~10k): MPJPE 0.269 м, эпизод 11.8 кадра. **Улучшение статистически ничтожно** — это честный результат: PPO со старта (без BC warm-start) на 48-мерных PD-целях за 150k шагов не выучил стойку/трекинг.
- Тест «rest + нулевое действие»: r_track ~0.17, e_pose ~41°, tilt 0.8→9.8°, падение через ~13 кадров. PD-серво без обучения с разными kp (0.02…1.0× spring) на rest тоже падает — гравитация валит модель за 0.2–0.6 с → **нужен либо BC-warm-start с референсных углов, либо существенно больше шагов/лучший алгоритм**.
- Предварительный вывод для недели 1: данные и среда готовы на 100% (148k клипов, 35M кадров), но для «pretrained tracker стоит/ходит/наклоняется» нужно перейти к **BC-warm-start (imitating reference joint angles) + PPO fine-tune** и/или увеличению масштаба; текущий PPO-ран честно не прошёл гейт.

### Гейты

| Гейт | Порог | Факт |
|---|---|---|
| reward юнит-тесты | все PASS | 23/23 PASS ✅ |
| ретаргет без ошибок | fail=0 | 148 367 ok / 0 fail ✅ |
| манифест | ≥100k строк, дедупликация | 152 832 строки, BVH 151 811 → 148 367 уникальных ✅ |
| среда/модель | FK rest err < 1 мм | 0.000 м ✅ |
| MPJPE | < 0.10–0.15 м | 0.243 м ❌ |
| длина эпизода | растёт к сотням кадров | 9.4 кадра ❌ |
| diag < off на ±1 | этап команд | не начато |

**Честный статус:** день 2–3 план выполнен (манифест, ретаргет, запуск pretrain). Pretrained tracker «стоит/ходит/наклоняется как репертуар» **НЕ получен** — gейт MPJPE/длины эпизода не пройден, требуется BC-warm-start/больше обучения. Fine-tune стиля, команды `s` и style-latent не начаты.

---

## 6. Файлы (где что лежит)

```
RoxyBase\RoxyTrack\
  Data\
    manifest.csv                 152 832 строки, 15 колонок
    manifest_summary.json
    bvh_inventory.csv / bvh_inventory_dedup.csv   (9 591 BVH LAFAN1+100STYLE+CMU+Bandai → 6 147 уникальных; SOMA — отдельно в soma_inventory.csv)
    soma_inventory.csv           142 220 BVH (78 суставов, 120 fps, 288.3 ч)
    amass_inventory.csv          4 288 npz (ACCAD/BMLmovi/DanceDB/CMU, 15.95 ч)
    stage12_clips.json           130 клипов Stage12_Master
    roxy_skeleton.json           167 узлов Roxy (rest world pos/quat)
    download_log.csv             9 строк (url, status, size, md5)
    dedup_summary.json / retarget_summary.json / retarget_status.csv
    splits\train.csv, val.csv, test.csv  (118 692 / 14 838 / 14 837)
    raw\lafan1, 100style, cmu, bones_seed (g1.tar.gz, soma_uniform.tar.gz, soma_uniform\bvh\…), ACCAD, BMLmovi, DanceDB, data (OMOMO)
    retargeted\{lafan1,100style,cmu,bandai,soma_uniform}\*.npz  (148 367 npz, ~28.5 ГБ)
  Code\
    bvh_meta.py, bvh_io.py        BVH парсер + FK
    extract_stage12_clips.py      UnityPy: 130 клипов из Stage12_Master
    extract_roxy_skeleton.py      Roxy rest из сцены
    build_manifest_blender.py (Blender 5.3), local_fbx_glb_manifest.json
    scan_bvh_inventory.py, scan_soma_bvh.py, scan_amass.py, dedup_bvh.py
    retarget_bvh.py, batch_retarget.py, batch_retarget_mp.py, rerun_retarget.py
    make_manifest.py, make_manifest_v2.py, make_splits.py, write_docs_assets.py, write_summaries.py, sum_retarget.py
    build_mujoco.py → roxy_track.xml
    track_env.py, reward_track.py, test_reward_track.py, train_track.py, eval_track.py
  Docs\REPORT_DAY3.md             этот файл
  Results\ran_rt01\              policy.pt, policy_final.pt, train_log.json, train_stdout.log, eval_mid.json, eval_final.json
  Results\smoke_rt01\             короткий 4k-смоук
```

**Команды для воспроизведения:**
```
uv venv Code\.venv --python 3.10
uv pip install --python Code\.venv\Scripts\python.exe numpy scipy mujoco
uv pip install --python Code\.venv\Scripts\python.exe torch --index-url https://download.pytorch.org/whl/cpu
python Code\scan_bvh_inventory.py ; python Code\dedup_bvh.py ; python Code\scan_amass.py ; Code\.venv\Scripts\python.exe Code\scan_soma_bvh.py
Code\.venv\Scripts\python.exe Code\batch_retarget_mp.py SomaUniform 10 30
python Code\make_manifest_v2.py ; python Code\make_splits.py
Code\.venv\Scripts\python.exe Code\test_reward_track.py
Code\.venv\Scripts\python.exe Code\train_track.py --steps 150000 --clips 16 --seed 0 --push 0.02 --out Results\ran_rt01
Code\.venv\Scripts\python.exe Code\eval_track.py --policy Results\ran_rt01\policy_final.pt --split val --clips 8 --out Results\ran_rt01\eval_final.json
```

**Известные ограничения / не сделано:**
- G1-CSV BONES-SEED (142 220 строк, 36 каналов) в ретаргет НЕ пущен — другой скелет (Unitree G1).
- AMASS: ретаргет невозможен без SMPL-H модели (`.pkl`) — только инвентаризирован (4 288 npz, 15.95 ч); OMOMO — только объектные .npy/.p (нет SMPL-поз для тела).
- **Pretrained-трекер не получен**: ran_rt01 завершён, но MPJPE 0.243 м / эпизод 9.4 кадра — не проходит гейт; next step — BC warm-start с референсных локальных углов + PPO.
- Fine-tune стиля (Stage12_Master + источник), команды `s`, style-latent/AMP — не начаты (по плану после рабочего pretrain).
- Актуатор (RoxyMuscles/joints) не менялся; `RoxyProject` не тронут (проверено: файлы Scripts/*.cs не изменялись после 20:00).
