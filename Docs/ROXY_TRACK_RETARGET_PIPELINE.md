# RoxyTrack — пайплайн ретаргета BVH → скелет Roxy (v3, рабочий)

Дата: 2026-12-23. Статус: ретаргет LAFAN1 / CMU / Bandai / SOMA / 100STYLE визуально и численно
согласован с эталонными нативными клипами Roxy. IK / пересчёт 148k / BC-PPO НЕ запускались.

## 0. Что есть

- `RoxyBase/Docs/RefCapture/` — эталон: `bones.csv` (163 кости, иерархия), `clips.csv`,
  `world_<id>_<clip>.csv` — по кадрам localRotation (`lx..lw`), world quat (`qx..qw`), world pos (`px..pz`)
  для R_Walking (31 кадр), R_Dwarf_Idle (133), R_Fast_Run (16). Источник — Stage12_Master.
- `RoxyTrack/Data/roxy_skeleton.json` — rest: `worldQuat` / `worldPos` (включая `Armature`).
- `RoxyTrack/Data/raw/` — BVH: LAFAN1, CMU, Bandai, SOMA, 100STYLE (380 ГБ, не для git).
- `RoxyTrack/Data/manifest.csv` — инвентаризация.

## 1. Формат данных плеера (`Assets/StreamingAssets/v2/`)

`.bin`: `int32 N, int32 nb`, далее по-кадрово `nb*4` float кватернионов (xyzw) + `3` float root (Hips world pos).
Формат единый, но смысл кватернионов разный:
- нативные клипы (`R_Walking/R_Dwarf_Idle/R_Fast_Run`, nb=163): **localRotation** (как в RefCapture) — плеер ставит `localRotation` по именам; включая пальцы/thumb;
- конвертированные BVH-клипы (nb=21, `lafan1_names.txt`): **world_quat** — плеер ставит `transform.rotation`; root — Hips world pos.
`bones.txt` — порядок 163 имён; `lafan1_names.txt` — 21 имя Roxy.

## 2. Плеер (`Code/unity` → `RoxyTrackV2.exe`)

- `Code/unity` — копия RoxyProject (Assets/ProjectSettings/Packages) + `Assets/Scripts/RoxyV2Viewer.cs`,
  `Assets/Editor/RoxyV2Build.cs` (сцена `StageStance_Measure` → только ROXY_MASTER + RoxyV2Viewer → `RoxyTrackV2.exe`).
- Полная модель (hider не вызывается), physics=OFF: все коллайдеры disabled, Rigidbody kinematic,
  `Physics.simulationMode = Script` (выставляется в Awake и в Update).
- HUD: `data_version=v2_ref_local`, `clip=...`, `frame=...`, `physics=OFF`, `yaw_delta(Hips)=...`,
  `yaw_delta(Foot)=...` — twist (2*atan2(d.y,d.w)) кватерниона-дельты от кадра 0.
  Внимание: значение заворачивается ±180 — сравнивать разницу по модулю 360 (например, 176.4 и −179.9 → 3.7°).
- Клавиши: 1..9 клипы (0 — 100STYLE), Space пауза, ←/→ кадр, A/D орбита, W/S зум, R с начала, Q выход.
- Клипы в CLIPS: R_Walking, R_Dwarf_Idle, R_Fast_Run, LAFAN1_walk1_subject1, CMU_02_01_walk,
  CMU_02_03_run, LAFAN1_run1_subject2, Bandai_walk_normal_001, SOMA_jump_and_land_heavy_001, 100STYLE_Neutral_FW.
- Headless захват кадра: `RoxyTrackV2.exe -screen-fullscreen 0 -screen-width 1280 -screen-height 720
  -shot out.png -clip <i> -frame <f>` (дамп `-dump file` пишет world-трансформы для отладки).
- selftest: `-selftest <dir>` — 9 кадров, лог `selftest_log.txt`.

## 3. Конвертер `Code/bvh2roxy_v3.py` (финальная формула)

1. Парсинг BVH (channels order, FK) — `Code/bvh2roxy_v2.py` (`parse_bvh`, `fk`, `MAP` датасетов).
2. Зеркало X: pos.x → −x; quat (x,y,z,w) → (x,−y,−z,w).
3. T-префикс: пока средний подъём обеих рук `|elev| < 20°` (elev = asin(−(a.y+b.y)/2) для upper-arm) — кадр
   считается T-позой и выбрасывается (k0). Результат: LAFAN1 walk1 900→825 (k0=75), run1 7135→817 (max_frames 900 → 817),
   CMU 344→86 (k0=1), 174→44 (k0=1), SOMA 900→213 (k0=49), Bandai 195 (0), 100STYLE 3946→3949 без обрезки (elev=69° с f0).
4. `rest_s = pos[k0]` — референс-поза источника. **Нулевые локальные вращения BVH ≠ T-поза**: на f0
   q_src_world не identity (напр. Hips ~120°), поэтому дельта берётся от rest-кадра, а не от «нуля».
5. Для каждой кости Roxy b (21 кость, `NAMES/PARENTS/CHILD`):
   - `sb` = сустав источника (`MAP[dataset][b]`);
   - `v` = направление на дочернюю кость (rest); для листьев (Toe/Hand/Head) — «родитель→кость»;
   - `ref` — `up=[0,1,0]`, если `|v_y|<0.7`; иначе (вертикальные spine-кости) — `forward` из rest таза:
     `cross(up, left−right)`; `up` для Hips — первая ненулевая точка из Spine/Chest/Neck/Head
     (в CMU LowerBack совпадает с Hips → иначе нулевой вектор);
   - `F = frame(v, ref) = [v, u, w]` (ортонорм.); `R_b = F_src @ F_tgt^T` (переводит rest-фрейм цели в rest-фрейм источника);
   - `C_b = inv(q_src_world_rest[b]) * R_b * q_tgt_rest_world[b]`
     (q_tgt_rest_world — из roxy_skeleton.json);
   - **`world_tgt_b(t) = q_src_world_b(t) * C_b`** — перенос мировой ориентации с rest-нормировкой;
     на rest даёт target rest-фрейм, направления костей совпадают с источником на всех кадрах.
6. Локальные: Hips `inv(Armature_rest_world) * world_hips`; дети `inv(world_parent) * world_child`;
   `world = Armature*local` для Hips, `world = parent*local` для остальных — иерархия даёт yaw от Hips, без qy-хаков.
7. Root: x,z = (hips_src − hips_src[0]) * scale + rest hips; y = (hips_src.y − min_feet_y) * scale + rest floor;
   scale = rest_hip_height / median(src hip height above feet).
8. Sign-alignment (dot(q_prev,q_curr)>0) до ресемплинга и после; ресемплинг 120→30 fps (CMU, SOMA) по FPS из BVH.
9. World positions — FK от rest-офсетов target; возврат: names, local_quat, root_pos, world_quat, world_pos,
   fps, frames, scale, src_fps (npz). Бин пишут `_gen_gate_bins.py` / `_write_lafan_bin_v3.py` / `_gen_100style_bin.py`.

### Маппинг датасетов (`MAP` в bvh2roxy_v2.py)

- LAFAN1: Spine, Spine2(=Chest), Neck, Head; LeftUpLeg/LeftLeg/LeftFoot/LeftToe...
- CMU: LowerBack(Spine), Spine1(Chest), Neck, Head; LeftToe**Base**/RightToe**Base** (исправлено — в старой карте было LeftToe).
- SOMA: Spine1, Chest, Neck1; леги `LeftLeg / LeftShin / LeftFoot / LeftToeBase` (исправлено — было LeftUpLeg/LeftLeg/LeftToe).
- Bandai: Hips, Spine, Chest, Neck, Head; UpperArm_L/LowerArm_L/Hand_L, UpperLeg_L/LowerLeg_L/Foot_L/Toes_L...
- 100STYLE: Chest, Chest4, Neck, Head; LeftCollar/LeftShoulder/LeftElbow/LeftWrist; LeftHip/LeftKnee/LeftAnkle/LeftToe.

### Найденные и исправленные баги (что «ломало» и почему)

1. **Нативные клипы падали в v2-плеере** (f15/f30 лежит). Экспорт писал `[все кадры local][все кадры root]`,
   а плеер читал `[local+root]` по-кадрово → кадры ≥1 брали мусор. Фикс: по-кадровая интерливка в export_ref_local.py.
2. **Модель лежала** после переноса: мир = `Armature_world * Hips_local`; я пересобирал world от local без Armature (−90°X).
   Фикс: `wq_out[Hips] = ARM_W * local[Hips]`.
3. **Нулевая локальная поза BVH ≠ T-поза** (q_src_world(f0) не identity). Сначала я маппил «от входа» → поза ломалась
   (Head 0.94 при Hips 0.89). Фикс: дельта от rest-кадра.
4. **q_from_two-«направленный» ретаргет** и qy-хаки убраны: они давали расфазировку yaw/рук. Заменено формулой п.5.
5. **T-pose префикс**: walk1 первые ~75 кадров — T-поза, не ходьба; критерий — elev<20°.
6. **Листовые кости (Toe/Hand/Head) R=identity**: Toe L/R были асимметричны (49/19°) и «выламывало» правую стопу.
   Фикс: R для листьев по направлению «родитель→кость». Результат: Toe L/R 25.1°/27.1° (симметрично), направления = источник.
7. **CMU: нулевой Chest→Neck** (позиции совпали) → NaN в R. Фикс: fallback к следующей кости цепочки.
8. **CMU: Hips-up = Spine−Hips = 0** (LowerBack совпадает с Hips) → произвольная ось → гиперлордоз таза.
   Фикс: первый ненулевой из Spine/Chest/Neck/Head. Наклон таза 4.9° vs 2.8° в источнике.
9. **100STYLE: одно плечо вперёд, другое назад** (постоянный перекос торса ~60°): rest-поза источника повёрнута
   по вертикали ~70°, а для вертикальных костей ref=[0,0,1] (мировая ось) терял yaw rest-фрейма.
   Фикс: для вертикальных — `forward` из rest таза. Shoulder-vs-hip 1–18° (источник 1–5°).
10. **После п.9 стопы стали под углом** (roll поменялся для всех, т.к. ref сменился и для стоп): реф стал
    условным — `up` для невертикальных, `forward` только для вертикальных. Подошвы вернулись вниз (см. числа).
11. **HUD-«развёртка»** on-step накоплением atan2 давала мусор на swing стопы (Foot 88.9° при Hips −2.7°).
    Вернул прямой twist от кадра 0 (значение по модулю 360 сравнивать).
12. 100STYLE после фиксов п.6–10 проходит: подошва вниз 100% (было 39% вверх), плечи без перекоса.

## 4. Проверки (числа)

- Направления костей (arm/leg/shoulder) в target = source: ошибка **0.0°** на всех датасетах.
- Подошва (нормаль −Y rest, после дельты): up% 0.00, meanY: walk1 −0.93; CMU walk −0.91/−0.88; CMU run −0.77/−0.80;
  run1 −0.94; Bandai −0.82/−0.81; SOMA −0.97; 100STYLE −0.93/−0.92.
- Bandai Toe L/R mean 25.1° / 27.1° (симметрично); max до фикса 90.5/80.6, после ~91.8/89.3.
- CMU Hips tilt 4.9° vs источник 2.8°; 100STYLE shoulder-vs-hip mean 6.3° max 18.3° (источник 1–5°).
- LAFAN1 walk1 T-prefix trim 75; run1 83; CMU 1; SOMA 49; Bandai 0; 100STYLE 0.
- HUD-дельты (сэмплы): LAFAN1 walk1 f412 Hips 178.5 / Foot 179.1; CMU walk f43 −7.0/−1.4, f85 −16.7/1.7;
  CMU run f22 3.2/1.7; run1 f408 −174.4/−164.7, f816 141.4/171.9; Bandai f97 −2.8/−2.7, f194 −2.5/−3.0;
  SOMA f106 −1.0/−0.0, f212 5.8/−15.0; 100STYLE f1974 26.3/1.7.

## 5. Как воспроизвести

1. `python RoxyBase/RoxyTrack/Code/export_ref_local.py` — нативные клипы RefCapture → StreamingAssets/v2.
2. `python _gen_gate_bins.py` (CMU/run1/Bandai/SOMA), `python _write_lafan_bin_v3.py` (walk1),
   `python _gen_100style_bin.py` (100STYLE) — конвертация bvh2roxy_v3 → .bin/.npz.
3. Unity: `Unity.exe -batchmode -quit -projectPath .../RoxyTrack/Code/unity -executeMethod RoxyV2Build.Build
   -logFile .../Viewer/build_v2.log` → `RoxyTrack/Player/RoxyTrackV2.exe`.
4. Запуск: `RoxyTrackV2.exe -shot out.png -clip <i> -frame <f>` (без -shot — интерактивный плеер).
   Порядок клипов: 0 R_Walking, 1 R_Dwarf_Idle, 2 R_Fast_Run, 3 LAFAN1 walk1, 4 CMU_02_01_walk, 5 CMU_02_03_run,
   6 LAFAN1 run1, 7 Bandai, 8 SOMA, 9 100STYLE.

## 6. Что дальше (не сделано)

- IK gate (p95 < 0.05), пересчёт 148k, BC warm-start + PPO — не запускались.
- Пальцы рук: в Bandai/LAFAN1/100STYLE BVH нет finger-костей; в SOMA/CMU есть (в конвертер не входят, только 21 кость).
- Toe/пальцы в мотор-prior не добавлять. 100STYLE ранее исключался, сейчас проходит проверку подошвы.
