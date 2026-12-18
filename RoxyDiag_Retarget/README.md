# Roxy Stage12 retarget — диагностическая папка

Главный результат: **[ROXY_RETARGET_PIPELINE.md](ROXY_RETARGET_PIPELINE.md)** — разбор того, как в Stage12 попали HUMAN (Mixamo FBX) и WOLF (GLB) клипы, формулы, код, проверка, грабли и рецепт для новых клипов.

Коротко:
- **HUMAN (`R_*.anim`)**: НЕ ретаргет. `T-Pose.fbx` имеет тот же 99-костяной Mixamo-риг, что и FBX-клипы (имена, родители, rest-ориентации совпадают; мастер = +TipA/TipB + 59 GLB-extras). `RuntimeBaker` в собранном плеере покадрово снял `localRotation` → `Docs/baked.txt` → `JsonToAnim` собрал Generic `.anim`; `RoxyStage12` играет их с `avatar=null`. `R_R_*` — повторный прогон.
- **WOLF (`W_*.anim`)**: настоящий world-delta ретаргет (`WolfRetarget.cs`): `delta = srcWorld(t)*inv(srcRest)`; `targetWorld = G*delta*G^-1 * targetRest` (для этого GLB `G=Rx(+90°)`); затем tail aim и запись `localRotation` 30 fps.

## Что запустить
```powershell
cd C:\SAIRON\RoxyDiag_Retarget
python stage12_glb_retarget.py --glb roxanne_wolf.glb --list
python stage12_glb_retarget.py --glb roxanne_wolf.glb --clip 1 --out validated_out/test.core.json
python validate_export.py        # сверка с W_*.anim -> validation_report.json
```
Python: `C:\SAIRON\Python\python.exe` (numpy, pygltflib, UnityPy установлены).

## Файлы
- `ROXY_RETARGET_PIPELINE.md` — основной отчёт (начните отсюда).
- `stage12_skeleton.json` — 162 узла скелета из билда Stage12: rest, world FK, parent, skinned. System `ROXY_MASTER` (rootTransform — отдельно).
- `stage12_glb_retarget.py` — pure-Python GLB→Stage12 (ядро world-delta; `--out`, `--unity-format`, `--dump`).
- `validated_out/` — примеры выхода (PounceAntic, Roxy_Idle_LOOP) + `GLB_Retargeted.baked.txt`.
- `validation_report.json` — ошибки против оригинальных `W_*.anim` (54 non-tail mapped костей: PounceAntic max 4.52°, median 1.66°; tail не матчится — AIM).
- `unity/RetargetJsonToAnim.cs` — (новый, не прогонялся в Unity) Editor JSON→Generic .anim.
- `fbx_skeletons.json` + `dump_fbx_blender.py` + `compare_fbx_rest.py` — доказательство совпадения T-Pose/Mixamo ригов.
- `ref/` — копии оригинальных скриптов и логов Stage12 (исходники не изменялись).
- `stage12_copy/` — копии `level0`, `sharedassets0.assets`, текущий снимок `baked.snapshot.txt`.
- `validate_*.py`, `inspect_*.py`, `debug_*.py`, `count_links.py` — рабочие/отладочные скрипты расследования (не все отполированы; основные — `stage12_glb_retarget.py`, `validate_export.py`, `make_stage12_skeleton.py`).

## Ограничения core-скрипта
`stage12_glb_retarget.py` переносит 65 mapped пар `FbxToGlb` (59 extras остаются в rest); не делает tail AIM; не переносит позиции/translation (Stage12 только localRotation). `G=Rx(+90°)` эмпирически верен для этого GLB; для другого источника проверьте/пересчитайте.
