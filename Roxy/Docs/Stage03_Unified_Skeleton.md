# Этап 3 — Единый скелет: и людские, и игровые анимации

## Что сделано

Собран **один мастер-скелет** — игровой GLB (137 костей). В нём сохранены
**все** игровые кости, и на нём проигрываются оба набора анимаций:

| Режим | Источник | Как работает |
|---|---|---|
| **GAME** | GLB, 121 клип | Animator на мастер-скелете, родные клипы |
| **HUMAN** | FBX, 7 клипов | Animator на скрытом FBX-риге → ретаргет вращений на мастер |

## Сохранность игровых костей: 21/21

Проверено программно (`RoxyBoneMap.GameOnlyBones`), отсутствующих нет:

- **Глаза**: `L_EyeALL`, `R_EyeALL`, `L_Eye`, `R_Eye` + веки верхние/нижние
- **Рот**: `Jaw_jnt`, `Jaw_Jiggle_jnt`, `Snout_Jiggle_jnt`
- **Уши**: `L_Ear`, `R_Ear`, `L_EarEND`, `R_EarEND`, `L_Earing`, `R_Earing`
- **Пальцы**: `L/R_PinkyA/B`, `MiddleA/B`, `IndexA/B`, `ThumbA/B`
- **Хвост**: `TailBase`, `TailB…F`, `TailEND`
- **Волосы**: `FrontHairA–D`, `HairB–E`, `HairEND`
- **Jiggle-цепочки**: `HeadMiddle`, `Elbow_Jiggle`, `Shoulder_Jiggle`, `Spine1_Jiggle`, `Knee_Jiggle`, `UpperLeg_Jiggle`, `Root_Jiggle`
- **Прочее**: `L/R_ShoulderPad`, `L/R_Prop`

## Как работает ретаргет

Переносятся **только вращения** — позиции костей не трогаются, поэтому
разные пропорции скелетов не мешают.

Для каждой пары костей (65 пар):

```
delta       = (root⁻¹ · src.rotation) · restArm_src⁻¹
target.wrld = root · delta · restArm_tgt
```

Кости вне маппинга (jiggle, IK-таргеты, хвостовые сегменты) остаются в своей
rest-позе и наследуют движение родителей — поэтому не ломаются.

## Управление плеером

| Клавиша | Действие |
|---|---|
| **Tab** | переключить HUMAN ↔ GAME |
| **1–9** | выбрать клип |
| **Q / E** | предыдущий / следующий |
| **PgUp / PgDn** | ±10 клипов |
| **I** | перейти к IDLE текущего вида |
| **Space** | пауза |
| **F1** | показать рядом FBX-тело в T-позе |
| **F2** | отчёт в консоль |
| **F3** | отрисовать скелет |
| **Z / X** | зум |
| **R** | сброс в T-позу |

## Запуск

```
C:\SAIRON\Roxy\Stage03_Anim_Player\RoxyAnimPlayer.exe
```

При старте открывается **HUMAN → Dwarf Idle**. Нажмите **Tab**, чтобы
увидеть, как тот же скелет играет **GAME → Roxy_Idle_LOOP**.

## Технические детали

- **Мастер-скелет**: GLB через `com.unity.cloud.gltfast` 6.0.0, Generic rig
- **Людской источник**: `T-Pose.fbx`, меши отключены, стоит вне кадра
- **AnimatorController'ы**: `MASTER_GameAnimator` (121 стейт), `HUMAN_FbxAnimator` (7 стейтов)
- **Аддитивный клип** `Roxy_Idle_LOOP_add` отфильтрован — без базовой позы он выглядит перевёрнутым
- **GroundLock**: удерживает ступни на полу, компенсируя вертикальное смещение корня

## Артефакты

| Файл | Назначение |
|---|---|
| `Assets/Scripts/RoxyBoneMap.cs` | Маппинг 65 пар FBX→GLB + список игровых костей |
| `Assets/Scripts/RetargetAnimator.cs` | Математика ретаргета |
| `Assets/Scripts/RoxyAnimPlayer.cs` | Плеер, переключение режимов, HUD |
| `Assets/Scripts/GroundLock.cs` | Привязка к полу |
| `Assets/Editor/RoxyStage03.cs` | Сборка сцены и плеера |
| `Docs/screens/v3_human.png` | HUMAN idle на мастер-скелете |
| `Docs/screens/v3_game.png` | GAME idle на том же скелете |
