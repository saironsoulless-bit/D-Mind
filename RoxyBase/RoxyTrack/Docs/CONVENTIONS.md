# Конвенции RoxyTrack (источник истины по форматам)

Дата: 2026-12-24. Подтверждено контрольным кватернионом (`test_quat_convention.py`).

## Кватернионы

| где | порядок | компоненты |
|---|---|---|
| npz `dataset_v4`: `local_quat` (T,21,4), `world_quat` (T,21,4) | **xyzw** | [x,y,z,w] |
| `Data/roxy_skeleton.json`: `worldQuat` | **xyzw** (Unity) | [x,y,z,w] |
| Unity `Quaternion(x,y,z,w)` в bin | **xyzw** | [x,y,z,w] |
| MuJoCo `MjData.xquat`, `qpos[3:7]` | **wxyz** | [w,x,y,z] |
| `Roxy.qpos_seq(npz)` → Q[:,3:7] | **wxyz** (конвертировано) | |
| `track_env.ref_state()` / `model_state()` → quat | **wxyz** | |
| `player_data.json` → q | **wxyz** | |
| bin-файлы StreamingAssets/v2 (`*_subject*.bin`, `Bandai_*`, `Roxy_*`, `SOMA_*`, `100STYLE_*`) | **xyzw** | [x,y,z,w] |

Правило: в npz и Unity-JSON — xyzw; всё, что выходит из MuJoCo (xquat/qpos) — wxyz.

## Бинарные клипы StreamingAssets/v2

Формат: `int32 N, int32 nb`; затем `N` строк по `stride = nb*4 + 3` float32:
`nb` кватернионов xyzw (для 163-костных — локальные; для 21-костных world-mode — мировые) + 3 float root pos.

## Скелет

- 21 тело (NAMES в roxy_model.py): Hips, Spine, Chest, Neck, Head, L/R Shoulder, Arm, Elbow, Hand,
  leg, Knee, Foot, Toe.
- `roxy_skeleton.json`: 167 костей, 163 в Unity-скелете, 30 фаланг (Left/Right × Thumb/Index/Middle/Ring/Pinky × 1..3).
- Родитель `Hips` в json — `Armature`; в модели MuJoCo иерархия обрезается: Hips → world.
- BandaiNamco BVH (датчики v4) — 22 сустава, пальцев нет; пальцы есть в BandaiNamco_FBX (31) и Mixamo_local (14).

## Reward / версии total()

Версия C (фиксированная, `reward_dm.total()`): см. `REWARD_TOTAL_AUDIT.md` и `REWARD_C_VERIFY.md`.
