# RoxyTrack — статус по трём категориям (2026-12-23 ~02:15)

## работает
- **Yaw root-only.** `yaw_fix=False/True` тест: local_quat детей изменился ≤0.18° (float32-шум),
  меняется только local_quat[0] (Hips=root); wq_new = qy*wq_old для всех 21 кости с ОДНОЙ qy (diff=0).
  Флаг добавлен в `retarget_clip_fixed(..., yaw_fix=True)`.
- **Hider выключен.** Полная модель в viewer: `Viewer\UnityPreview\...\RoxyMeshHider.cs` не вызывается
  из `RoxyTrackViewer.Setup` и `RoxyRetargetPlayer.Awake`. Плитки `Viewer\tiles\` перегенерированы
  (29 шт.), плеер пересобран (Assembly-CSharp.dll 01:48, selftest 14/14, N=826).
- **Полная модель / подошвы**: rest local Foot L/R зеркальны; sole normal y mean: CMU −0.91, SOMA −0.97,
  Bandai −0.82/−0.804, LAFAN1 −0.56; frac up: Bandai 0.5%/2.1%, SOMA 0%. 100STYLE 39% up (брак).

## не работает
- **Toe L/R асимметрия (Bandai walk_normal, 195 кадров).** Угол Toe от rest: L mean **49.4°**, max 91.0°;
  R mean **21.1°**, max 80.6°; corr 0.162; mean|L−R| **32.2°**, max 87.7° (кадр 40);
  **87/195 кадров** |L−R|>30°. Нормаль подошвы: L mean −0.820 / R −0.804 (=0.5%/2.1% up),
  corr −0.379, mean|diff| 0.347 (для шага ожидаема противофаза).
  **Причина: источник.** BVH Bandai Toes_L 49.0/90.5° vs Toes_R 19.3/80.6° (средн./макс. от кадра 0)
  — ретаргет faithfully повторяет. Не зеркало. Локализация: кадр 40 (max diff); первые 10 кадров
  L 1.6→85°, R ~1.6→4.3°.
  Ранее заявленное «Toe L/R симметричны» было артефактом: я мерил local_quat изменение от frame0,
  а не угол от rest; исправлено.
  **GIF обеих стоп крупно — НЕ СДЕЛАН** (нужен sequence-renderer).
- **IK gate**: p95 0.1007, 88/100 bad, continuity 12529 нарушений — блокер. Whole-body IK с DOF корня
  (x,y,z,yaw,pitch,roll) + контактные ограничения стоп + мягкие лимиты — НЕ реализован. Оценка сроков
  — в следующем отчёте.
- **Пальцы рук — расширение схемы npz на фаланги**: НЕ сделано.

## не может работать (и почему)
- **Пальцы рук в Bandai BVH — «данных нет».**
  Измерено: Bandai dataset-1 walk_normal (`22 joints`), dataset-2 (3 файла) — `22 joints`, только
  `Hand_L`, `Hand_R`; finger/thumb-суставов **0**. LAFAN1 — 22 joints / 0; 100STYLE — 23 / 0;
  CMU — 31 / 6 (`LeftFingerBase`, `LeftHandIndex1`, `LThumb` + правые); SOMA — 78 / 48
  (`LeftHandThumb1..`, `LeftHandIndex1..`...).
  Т.е. в **Bandai BVH фаланги не анимируются — их там нет**. Утверждение «в Bandai BVH фаланги
  анимируются» данными не подтверждается. `BandaiNamco_FBX` (31 файл) и `Mixamo_local` (14 FBX) —
  не проверял на finger-кости.
  Поэтому по Bandai пальцы рук источника восстановить нельзя; есть в SOMA (48) и CMU (6) — там можно.
  Категорию «не может работать (данных нет)» для пальцев рук целиком не отзываю: она верна для
  Bandai/Lafan1/100STYLE BVH по факту (0 finger joints). Для SOMA/CMU данные есть — их надо
  маппить (не сделано).
