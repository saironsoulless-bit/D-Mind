# RoxyTrack — viewer после yaw/лимитов: статус раунда (2026-12-23 ~02:05)

Пересчёт 148k НЕ запускался. 100STYLE — исключён из первого pretrain (по приказу).

## 1. Yaw по всей цепочке — проверено, есть у всех

`retarget_clip_fixed` (yaw-fix) — диапазоны yaw по `world_quat` (LAFAN1 walk1, кадры 0..1200):

| кость | yaw span | кость | yaw span |
|---|---:|---|---:|
| Hips | 474.2° | Left leg | 467.2° |
| Spine | 466.0° | Left Knee | 481.1° |
| Chest | 466.0° | Left Foot | 987.9° |
| Neck | 464.7° | Right leg | 467.2° |
| Head | 955.1° | Right Knee | 470.1° |
| Left Arm | 469.5° | Right Foot | 906.7° |
| Left Elbow | 494.5° | Left Hand | 954.0° |
| Right Arm | 468.1° | Right Elbow | 474.9° |
| Right Hand | 987.4° | Left Toe / Right Toe | 940.3° / 931.1° |

Т.е. yaw у проксимальных (Hips, Spine, Chest, leg) меняется так же, как у Hips (≈466–474°),
у дистальных больше за счёт twist. `world_quat[child] == world_quat[parent] * local_quat[child]` —
проверено (root/local max err 2.6e-6). Баг «yaw только у Hips» не подтверждён.
LAFAN1 run1: Hips 421°, Spine 418°, Chest 418°, leg 420° — та же картина.

## 2. Плитки перегенерированы (7 fixed + 3 native, 29 jobs)

- Пересчитаны 7 fixed npz (yaw-фикс + trim T-позы), `Viewer\poses\*.bin`, затем `RoxyTrackViewer.RunAll`
  и `make_viewer_tiles.py`. Плитки в `Viewer\tiles\` (last write ~02:0x), 2100×1236.
- На LAFAN1 walk1 теперь видно, что персонаж реально поворачивается по ходу клипа
  (k0 facing, k2/k3 — вбок/спиной), чего не было до yaw-фикса (персонаж всегда «смотрел в камеру»).
- T-поза: k0 больше не T-поза (кадры сдвинуты после трима).
- **Hider**: `RoxyMeshHider.Apply` — считает вес вершин на скрытых костях
  (toe/index/middle/pinky/ring/thumb/hair/tail/ear) и выкидывает треугольники с весом >0.01.
  Итог: hidden bones 66/101, verts 21 814/51 511, tris 46 343/82 078; сабмеши/материалы сохранены
  (первая версия схлопывала в 1 submesh → белый цвет; исправлено `GetTriangles/SetTriangles`).
  Остались 1–2 маленьких обрывка (вес <0.01) — не критично.
- Плеер пересобран (hider + physics off + новые бины): `Player\RoxyRetargetViewer\RoxyRetargetViewer.exe`,
  selftest 14/14 OK, N=826 (LAFAN1 walk1) — старые N=900 ушли.

## 3. Toe L выломан — viewer-баг закрыт скрытием

Toe исключён из отображения вместе с пальцами/волосами/хвостом/ушами (см. hider). В npz Toe остаётся
(21 имя: список 19 + 2 Toe) — по решению п.7: совместимость с MuJoCo (Toe для контакта), в обучении Toe
не цель (только контакт). Пальцы — passive/rest, в ретаргет не входят.

## 4. 100STYLE — брак для первого pretrain

Исключаем (как приказано). По датасетам gate (после yaw+лимитов+трима):

| dataset | p50 | p95 | max | bad/20 | IK-viol |
|---|---:|---:|---:|---:|---:|
| LAFAN1 | 0.072 | 0.143 | 0.257 | 20 | 4069 |
| CMU_MoCap | 0.065 | 0.099 | 0.226 | 18 | 1902 |
| BandaiNamco | 0.060 | 0.084 | 0.173 | 16 | 1254 |
| SomaUniform | 0.045 | 0.086 | 0.179 | 16 | 762 |
| 100STYLE | 0.045 | 0.092 | 0.257 | 18 | 4542 |

Итог по 100 клипам: p50 0.0574, p95 0.1007, max 0.2568; bad 88/100; continuity 12 529 нарушений
(dot≤0.99), min dot −0.445, max скачок 255°.
**Ни один из LAFAN1/CMU/Bandai/SOMA не даёт p95 < 0.05 → gate FAIL, пересчёт не запускался.**

## 5. CMU T-поза — трим

Генеральный трим: если в начале клипа у ОБЕИХ рук |elevation|<20° (руки горизонтально) и (кисть
почти неподвижна ИЛИ это 1 кадр) → выкинуть этот префикс.
- CMU 02_01: 86→85 (1 кадр), 02_03: 44→43 (1 кадр).
- заодно LAFAN1 walk1: 900→826 (74 кадра T-позы), run1: 900→819 (81);
- SOMA jump_and_land: 225→213 (12); 100STYLE и Bandai — без изменений (0).

## 6. Пальцы — скрыты (hider). В 21-костном ретаргете их нет.

## 7. Toe — оставлен 21 (MuJoCo совместимость), в viewer скрыт. В обучении — не цель, только контакт.

## 8. GATE

- continuity: PASS (min dot 0.00464, 0 отриц.)
- rootlocal 2.6e-6 / FK 1.8e-6: PASS
- mirror: PASS (R err 0, FK 8.5e-14, axis X+45→+45, Y/Z→−45)
- yaw: PASS (по всей цепочке)
- IK residual: **FAIL** — p95 0.1007 (>0.05), 88/100 bad
- IK continuity: **FAIL** — 12 529 нарушений (dot≤0.99), max step 255°

## Изменённые файлы

- `Code\retarget_fixed.py` — yaw-fix (q_y по оси таза), T-pose trim.
- `Code\roxy_track.xml` — человеческие лимиты (30 шарниров); override добавлен в `Code\build_mujoco.py`.
- `Viewer\UnityPreview\Assets\Scripts\RoxyMeshHider.cs` — hider (submesh-safe).
- `Viewer\UnityPreview\Assets\Editor\RoxyTrackViewer.cs` — вызов hider в Setup.
- `Viewer\UnityPreview\Assets\Scripts\RoxyRetargetPlayer.cs` — hider + physics off.
- `Viewer\fixed_npz\*.npz`, `Viewer\poses\*__fixed_*.bin` — новые (yaw+trim).
- `Player\RoxyRetargetViewer\` — пересобран.
- `Data\v2_checks\summary_after_yawlimits_pre_trim.json` — предыдущий gate; `summary.json` — после трима.
