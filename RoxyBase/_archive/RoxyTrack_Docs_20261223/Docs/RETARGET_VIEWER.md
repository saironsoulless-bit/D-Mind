# RoxyTrack — визуальная проверка ретаргета (RETARGET_VIEWER)

Дата: 2026-12-23 (ночь). Рабочая папка: `D:\Mind\SAIRON\RoxyBase\RoxyTrack\`.
Плеер-эталон: `RoxyBase\Players` (`ROXY_REF_CLIPS`, `ROXY_REF_CAPTURE` → `RoxyBase\Docs\RefCapture`).
Обучение не запускалось. `RoxyProject` не изменялся (рендер — на копии `Viewer\UnityPreview`).

---

## 0. TL;DR — что показал viewer

1. **Ретаргет 148 367 npz (`Data\retargeted`) — брак: зеркально перепутаны лево/право.**
   Во всех BVH-датасетах (LAFAN1, 100STYLE, CMU, Bandai, SOMA) «левая» конечность лежит на **+X**,
   а у Roxy — на **−X** (RefCapture: Left Shoulder x=−0.138, Right +0.089). Ретаргет без зеркалирования
   X скрещивает руки/ноги (в npz `Left Elbow` x=+0.193 при rest −0.201), а у плеч даёт повороты
   169–174° при лимите ±20°. На рендере это видно как скрещённые руки и перекрученный корпус.
2. **Второй баг — BVH-FK: position-каналы суммировались с OFFSET.** У Bandai position-каналы есть у
   всех 22 суставов (равны OFFSET), у SOMA — у Root и Hips. Старый FK складывал их дважды:
   Bandai корпус был наклонён **46.4°** (норма 3.9°), SOMA Hips **201 см** вместо **99.9 см**.
   Исправлено в `Code\bvh_io.py::fk_world` (position-канал ЗАМЕНЯЕТ offset).
3. **После исправлений (зеркало X + FK) направленный ретаргет визуально корректен на всех 7 проверенных
   клипах; IK на исправленных целях — тоже визуально корректен** и, в отличие от направленного,
   соблюдает лимиты суставов (q обрезается в `jnt_range`).
4. **Но directed по-прежнему не в лимитах:** в каждом кадре 9.5–38.6 % шарниров вне `jnt_range`
   (например, руки: Shoulder X/Y/Z до ±145°/±80°/±161° при лимитах ±15/±20/±20; локоть в 58–67 %
   кадров имеет положительный знак при диапазоне [−137°, 0°]; колено аналогично [−131°, 0°]).
   Визуально скин это «съедает», но физически такие цели недостижимы → **для целей трекера нужен IK**.
5. Зарендерено 7 клипов (5 датасетов) × directed (старый) / fixed_directed / fixed_ik + 3 нативных Roxy:
   29 заданий, 5 ключей × 2 ракурса. Плитки — `Viewer\tiles\`.
6. **Следующий шаг (не запускался):** пересчитать все 148 367 клипов заново: зеркало X + FK-фикс →
   IK (`solve_ik`). Оценка: directed ~0.2 с/900 кадров; IK ~83 кадра/с/ядро → 35.48 млн кадров ≈
   119 core-часов ≈ **~10 ч на 12 логических ядрах**. Старые npz — в брак.

---

## 1. Как рендерили

- Копия проекта: `RoxyTrack\Viewer\UnityPreview` (Assets/Packages/ProjectSettings из `RoxyProject`, Library своя).
- Editor-скрипт: `Viewer\UnityPreview\Assets\Editor\RoxyTrackViewer.cs`, метод `RoxyTrackViewer.RunAll`.
- Сцена `Assets/Scenes/StageStance_Measure.unity`, объект `ROXY_MASTER` (скелет 163 Transform, SkinnedMeshRenderer
  `Body`: 101 кость, 51 511 вершин, 3 материала). Все MonoBehaviour/Animator выключены, чужие Renderer/Light — тоже.
- Rest сцены = `Data\roxy_skeleton.json` (проверено ранее: совпадение 0.0–0.1°); контрольный рендер rest —
  `Viewer\logs\rest_control.png`.
- Камера своя: FOV 30, дистанция 4.2 м, мишень `(hips.x, 1.0, hips.z)`, ракурсы **az=30°** и **az=90°**,
  разрешение 420×560. Ключи: **0, 25, 50, 75, 100 %** (N−1)*k/4.
- **directed**: на кости подаются `world_quat` (xyzw) и `root_pos` из npz; каждая кость получает
  `Transform.rotation = q` (сверху вниз), `Hips.position = root`.
- **IK**: `solve_ik(npz)` (MuJoCo, 25 итераций, damped least squares, q обрезается в лимиты), затем FK из
  `ik` (quat/root) — тем же способом, что directed. Проверка: позиции 21 кости в Unity совпадают
  с `world_pos` из npz до 0.001 м (отладочный дамп `Viewer\logs\viewer_debug3.txt`).
- **Важная поправка по рендеру:** в batchmode `SkinnedMeshRenderer` не пересчитывал матрицы к моменту
  `Camera.Render()` — меш отставал на один рендер (выглядело как «наклон/завал» при правильном скелете;
  оверлей скелета на кадр это показал). Исправлено: в `Setup()` включается
  `smr.forceMatrixRecalculationPerRender = true`. После этого меш совпадает со скелетом.
- Эталон Roxy: нативные `.anim` из `RoxyProject\Assets\Roxy\Animations\RuntimeBaked\`
  (`R_Walking`, `R_Fast_Run`, `R_Dwarf_Idle`) — `SampleAnimation`.
  Сверено с захватом `RoxyBase\Docs\RefCapture` (это дамп из `Players\ROXY_REF_CAPTURE`):
  `R_Walking` frame 0: наш `Hips=(−0.021, 0.866, 0.013)`, RefCapture `(−0.021, 0.954, 0.014)` — разница
  ровно на y-сдвиг `ROXY_MASTER` 0.0872; остальные кости совпадают так же. То есть наш рендер = плеер.
  `ROXY_REF_CLIPS` README описывает IDLE (рука к лицу) и WALK — это и видно на `roxy_R_Dwarf_Idle__native` /
  `roxy_R_Walking__native`.
- `W_Roxy_Walk_LOOP` / `Roxy_Idle_LOOP` как `.anim` в проекте отсутствуют (сидят в `Stage12_Master`
  как Mecanim muscle-клипы, извлекались только метаданные) — вместо них взяты `R_Walking` и `R_Dwarf_Idle`.

---

## 2. Таблица вердиктов (10 клипов)

Столбцы: **directed** = то, что лежит в `Data\retargeted` сейчас (старый, до фиксов);
**fixed_directed** = зеркало X + исправленный FK; **fixed_ik** = IK по исправленным целям.

| # | Клип (кадров) | directed (148k) | fixed_directed | fixed_ik | Что не так / комментарий | Тайл |
|---|---|---|---|---|---|---|
| 1 | LAFAN1 `walk1_subject1` (900) | СЛОМАНО | ок | ок | directed: руки накрест, корпус перекручен; 33.6 % суставов вне лимитов | [directed](../Viewer/tiles/LAFAN1_walk1_subject1__directed.png) · [fixed_directed](../Viewer/tiles/LAFAN1_walk1_subject1__fixed_directed.png) · [fixed_ik](../Viewer/tiles/LAFAN1_walk1_subject1__fixed_ik.png) |
| 2 | LAFAN1 `run1_subject2` (900) | СЛОМАНО | ок | ок | directed: зеркало; 38.6 % суставов вне лимитов | [directed](../Viewer/tiles/LAFAN1_run1_subject2__directed.png) · [fixed_directed](../Viewer/tiles/LAFAN1_run1_subject2__fixed_directed.png) · [fixed_ik](../Viewer/tiles/LAFAN1_run1_subject2__fixed_ik.png) |
| 3 | 100STYLE `Neutral_FW` (451) | СЛОМАНО | ок | ок | зеркало; после фикса — обычный шаг (в клипе есть разворот); 30.8 % суставов вне лимитов | [directed](../Viewer/tiles/100STYLE_Neutral_FW__directed.png) · [fixed_directed](../Viewer/tiles/100STYLE_Neutral_FW__fixed_directed.png) · [fixed_ik](../Viewer/tiles/100STYLE_Neutral_FW__fixed_ik.png) |
| 4 | CMU `02_01` walk (86) | СЛОМАНО | ок | ок | зеркало; 20.0 % суставов вне лимитов | [directed](../Viewer/tiles/CMU_02_01_walk__directed.png) · [fixed_directed](../Viewer/tiles/CMU_02_01_walk__fixed_directed.png) · [fixed_ik](../Viewer/tiles/CMU_02_01_walk__fixed_ik.png) |
| 5 | CMU `02_03` run (44) | СЛОМАНО | ок | ок | зеркало; 20.1 % суставов вне лимитов | [directed](../Viewer/tiles/CMU_02_03_run__directed.png) · [fixed_directed](../Viewer/tiles/CMU_02_03_run__fixed_directed.png) · [fixed_ik](../Viewer/tiles/CMU_02_03_run__fixed_ik.png) |
| 6 | Bandai `walk_normal_001` (195) | СЛОМАНО | ок | ок | направленный был ещё и завален на 46° из-за FK-бага position-каналов; 9.5 % суставов вне лимитов | [directed](../Viewer/tiles/Bandai_walk_normal_001__directed.png) · [fixed_directed](../Viewer/tiles/Bandai_walk_normal_001__fixed_directed.png) · [fixed_ik](../Viewer/tiles/Bandai_walk_normal_001__fixed_ik.png) |
| 7 | SOMA `jump_and_land_heavy_001` (225) | СЛОМАНО | ок | ок | направленный искажён двухкратным Hips (201 см вместо 99.9); 23.8 % суставов вне лимитов | [directed](../Viewer/tiles/SOMA_jump_and_land_heavy_001__directed.png) · [fixed_directed](../Viewer/tiles/SOMA_jump_and_land_heavy_001__fixed_directed.png) · [fixed_ik](../Viewer/tiles/SOMA_jump_and_land_heavy_001__fixed_ik.png) |
| 8 | Roxy native `R_Walking` | — | эталон | — | совпадает с RefCapture (см. §1) | [native](../Viewer/tiles/roxy_R_Walking__native.png) |
| 9 | Roxy native `R_Dwarf_Idle` | — | эталон | — | рука к лицу есть (ключи 1–3) | [native](../Viewer/tiles/roxy_R_Dwarf_Idle__native.png) |
| 10 | Roxy native `R_Fast_Run` | — | эталон | — | — | [native](../Viewer/tiles/roxy_R_Fast_Run__native.png) |

Плитка = 5 ключей × 2 ракурса (верх аз30, низ az90); в подписях — kind/ключ/кадр (`frame` — индексация
npz; для N=900 ключи 0/225/450/674/899; рендер берёт (N−1)*k/4 → 0/224/449/674/899, подпись может
отличаться на 1). Исходные PNG — `Viewer\shots\`.

**Визуальные наблюдения (fixed):** вертикальная стойка, левая рука слева (x<0), правая справа, ноги
не скрещены, стопы на земле, у walk/run виден шаг; у SOMA — приземление/сгибание ног; у Bandai после
FK — ровная ходьба (было «лежание»). Fixed_ik внешне не отличается от fixed_directed, но при этом
в лимитах.

---

## 3. Числа

### 3.1 Нарушения лимитов — fixed_directed (100 % кадров имеют хотя бы 1 нарушение)

| клип | суставов вне лимита, % |
|---|---|
| LAFAN1 walk1 | 33.6 |
| LAFAN1 run1 | 38.6 |
| 100STYLE Neutral_FW | 30.8 |
| CMU 02_01 | 20.0 |
| CMU 02_03 | 20.1 |
| Bandai walk_normal_001 | 9.5 |
| SOMA jump_and_land_heavy_001 | 23.8 |

Топ нарушений на LAFAN1 walk1 (кадров из 900): Right_Hand_X 900, Right_Hand_Y 900, Left_Hand_Y 864,
Right_Hand_Z 774, Right_Toe_X 727, Left_Hand_X 669, Left_Toe_X 639, Spine_Y 615, Head_X 605,
Right_Elbow_X 603, Left_Hand_Z 589, Left_Knee_X 531.
Плечи после зеркала всё ещё вне лимитов: Left Shoulder X/Y/Z = −145..142° / −79..80° / −161..12°
при лимитах ±15/±20/±20 (короткая ключичная кость + direction-ретаргет не контролирует twist).

### 3.2 IK на fixed-целях (лимиты соблюдаются по построению) — ошибка позиций костей

| клип | кадров в метрике | mean, м | p95, м | max, м | <5 см, % кадров |
|---|---:|---:|---:|---:|---:|
| 100STYLE Neutral_FW | 451 | 0.0349 | 0.058 | 0.071 | 88.5 |
| Bandai walk_normal_001 | 195 | 0.0399 | 0.0645 | 0.0667 | 61.5 |
| SOMA jump_and_land_heavy_001 | 225 | 0.0735 | 0.121 | 0.1489 | 10.2 |
| LAFAN1 walk1 | 451 | 0.0703 | 0.1061 | 0.125 | 18.2 |
| LAFAN1 run1 | 451 | 0.0898 | 0.1253 | 0.1438 | 0.0 |
| CMU 02_01 | 86 | 0.1094 | 0.1304 | 0.1309 | 1.2 |
| CMU 02_03 | 44 | 0.1125 | 0.1484 | 0.1585 | 2.3 |

(`Viewer\logs\viewer_ik_metrics.json`; LAFAN1-метрики считались на первых 451 кадрах — IK-траектория для
rendered-ключей (до 899) прогнана полностью.)

### 3.3 Совпадение направлений сегментов (fixed_directed vs источник, после зеркала)

LAFAN1 и Bandai — cos 1.00 по всем сегментам. 100STYLE — 0.69–0.94 (кисти/локти), SOMA — 0.64–0.97.
CMU: всё 0.90–1.00, кроме Chest cos 0.0 (направление Spine1→Neck в источнике не совпадает с
Roxy Chest→Neck — отдельный вопрос к маппингу CMU, на остальные сегменты не влияет).
Т.е. как «направленный» ретаргет фиксированный вариант честно повторяет направления; расхождения —
в скрутке вокруг оси (twist) и в лимитах.

---

## 4. Ответы на два вопроса из задания

- **«Shoulder Z 169° при лимите ±20°»** — это следствие зеркала (минимальный поворот из rest-вектора
  в зеркальный + короткая ключичная кость). После зеркала пик ушёл из 169–174°, но плечи всё равно
  вне лимитов (±145° и т.д.): направленный ретаргет не знает про оси/лимиты. Визуально поза при этом
  выглядит нормально, потому что скин не знает про лимиты; в MuJoCo такая цель недостижима.
- **«Elbow sign flip»** — да: после зеркала направленный даёт положительный угол локтя в 58–67 % кадров
  при допустимом [−137°, 0°] (колено — то же, [−131°, 0°]). IK это лечит (q в диапазоне).
- **«IK визуально верен?»** — да, на всех 7 клипах после исправления целей.

---

## 5. Что дальше

1. Пересчитать все 148 367 клипов: `retarget_fixed.retarget_clip_fixed` (зеркало X + новый FK) →
   сохранять в новый каталог (например `Data\retargeted_v2`), затем IK по исправленным целям
   (`solve_ik` уже умеет; тёплый старт с прошлого кадра есть) → сохранять q/actions.
   Оценка: directed ~быстро (0.2 с/900 кадров), IK ~83 кадра/с/ядро — 35 484 597 кадров всего
   ≈ 119 core-ч ≈ **~10 ч на 12 ядрах**.
2. Пока этого не сделано — никаких PPO/BC (ран `ran_rt01`/`ran_rt02` обучались на зеркальных целях — списать).
3. Перейти на IK-референс (в лимитах) и только после этого возобновлять pretrain.
4. `Data\retargeted` (старые npz) пометить как бракованные.

---

## 6. Файлы

- `Code\retarget_fixed.py` — ретаргет с зеркалом X (копия `retarget_bvh` с `pos_s[...,0]*=-1`,
  `rot_s[...,1]*=-1; rot_s[...,2]*=-1`, `q' = (x,−y,−z,w)`).
- `Code\bvh_io.py::fk_world` — патч: position-каналы заменяют OFFSET (не складываются).
- `Code\export_viewer_fixed.py` — экспорт fixed_directed / fixed_ik в `Viewer\poses\*.bin` + plan.
- `Code\_make_fixed_npz.py` — 7 fixed npz → `Viewer\fixed_npz\`.
- `Code\_viewer_limits.py`, `Code\viewer_ik_metrics.py`, `Code\_top_viol.py` — числа §3.
- `Code\make_viewer_tiles.py` — сборка плиток (2100×1236) из `Viewer\shots\`.
- `Viewer\UnityPreview\Assets\Editor\RoxyTrackViewer.cs` — рендер (в `Setup()` добавлен
  `forceMatrixRecalculationPerRender = true`).
- `Viewer\tiles\*.png` — 29 плиток; `Viewer\shots\` — 290 сырых кадров;
  `Viewer\logs\viewer_ik_metrics.json`, `viewer_debug3.txt`, `rest_control.png`, `overlay_fixed_directed_k2_v0.png`.
- `Viewer\fixed_npz\*.npz` — 7 исправленных npz (directed).
- `Viewer\viewer_plan.json` — 29 заданий (`directed`/`ik` старые, `fixed_directed`/`fixed_ik`, `native`).

---

## 7. Журнал этой сессии (кратко)

- Добавлен путь `fixed` (зеркало X): рендер показал корректную походку LAFAN1; после — Bandai всё ещё
  «лежит» → найден баг FK (position+offset); после патча `bvh_io` Bandai 3.9° (было 46.4°), SOMA Hips 99.9 (было 201.2).
- Обнаружено, что все предыдущие «плитки» рендерились с отставанием меша на 1 рендер; включён
  `forceMatrixRecalculationPerRender` — все 29 заданий перерендерены (полный прогон ~70 с).
- `python.exe` в `.venv` случайно перезаписан patch-скриптом; восстановлен копированием базового
  интерпретатора 3.10 (`uv\python\cpython-3.10-...\python.exe`), numpy/mujoco/torch/PIL/imageio проверены.

---

## 8. Standalone-плеер (чтобы смотреть живьём, а не по скриншотам)

**`Player\RoxyRetargetViewer\RoxyRetargetViewer.exe`** — окно 1280×720 (Windows x64), 309 МБ.

- 7 клипов × 2 режима: **fixed_directed** (зеркало X + FK-фикс) и **fixed_ik** (IK, в лимитах);
  `1..7` — клип, `Tab` — режим, `Space` — пауза, `←/→` — кадр, `R` — начало, `A/D` — камера,
  `W/S` — зум, `Q/Esc` — выход.
- 30 fps, цикл; позы применяются к костям напрямую (как в editor-viewer), без физики/политики.
- Собрано: `RoxyBuildRetargetPlayer.Build` (StandaloneWindows64, exit 0, result Succeeded).
- Автотест: `RoxyRetargetViewer.exe -batchmode -logFile <log> -selftest <dir>` → 14/14 OK, 28 PNG
  в `Player\ROXY_RETARGET_selftest\`; оконный запуск проверен (процесс живёт, Responding=True).
- README: `Player\README_RETARGET_VIEWER.md`.
- Бинарные позы для плеера — `Viewer\poses\{clip}__fixed_{directed,ik}.bin` (те же, что у редакторного viewer),
  при сборке попали в `StreamingAssets\poses`.

---

## 9. 2026-12-23: дрожание в плеере = физика сцены (исправлено); 100-клиповый пре-флайт

### 9.1 Физика / коллайдеры (viewer)

В сцене `StageStance_Measure` под `ROXY_MASTER`: **154 Collider** (49 на 21 активной кости, **105 на
пассивных** — волосы/хвост/уши/пальцы; Capsule 61, Sphere 56, Mesh 37) и **160 динамических Rigidbody**
(isKinematic=0, useGravity=1), `Physics.simulationMode=FixedUpdate`. В редакторском batch-рендере физика
не шагает, а в standalone-плеере `Update` шагала → риг-коллайдеры сталкивались → «дрожание/сдувает».
**Это не ретаргет.**

- В `RoxyRetargetPlayer.Awake()`: `Physics.simulationMode = SimulationMode.Script;` все Rigidbody →
  isKinematic=true/useGravity=false; все Collider → enabled=false. Плеер пересобран, selftest 14/14 OK.
- `Physics.ComputePenetration` по всем парам в 70 retarget-позах (7 клипов × 10 кадров):
  **19 403 попадания** — active-active 5 648, active-passive 4 907, passive-passive 8 848; топ-пары
  в основном «соседние/свои» коллайдеры (Left Foot↔Left Foot 1540, Right Foot↔Right Foot 1540,
  Knee↔Foot, Toe↔Foot...), т.е. включая нормальные перекрытия рига. Файлы: `Viewer\logs\physics_probe.txt`,
  `colliders_list.csv`, `collider_overlaps.txt`.
- Для MuJoCo-физики/обучения пассивные коллайдеры не нужны — в `roxy_track.xml` их нет.

### 9.2 Пре-флайт 100 клипов (см. `Docs\V2_CHECKS.md`)

Отдельный документ: `Docs\V2_CHECKS.md` (+ `Data\v2_checks\sample100.csv`, `summary.json`).
Кратко: continuity и root/local после фикса — PASS (min dot 0.0024; err 2.6e-6), mirror — PASS
(R err 0, FK 8.5e-14), FK — PASS. **IK — FAIL**: residual p50 0.077 / p95 0.123 / max 0.392 м, 90/100
клипов bad (p95≥0.05); IK continuity — FAIL (11 567 нарушений dot≤0.99, скачки до 180°). Итерации не
помогают; при расширенных лимитах residual →0.011 ⇒ причина — лимиты Roxy, а не сходимость.
Полный пересчёт 148k НЕ запускался (частичные v2-файлы удалены).

