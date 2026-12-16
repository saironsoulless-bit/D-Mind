# Покадровый аудит анимаций

Проверка в мировых координатах: сравниваются направления
сегментов конечностей у источника (GLB) и результата (FBX).

Порог поломки: расхождение направления > **25°**.

**Всего клипов:** 115  |  **Сломано:** 3

## Сломанные клипы (расхождение > 25° или ступни под полом)

| Клип | Макс. ошибка | Худший сегмент | Кадр | Ступни Y |
|---|---|---|---|---|
| `RIG_Glamrock_Roxy|Glamrock_Roxy_PounceLand_RIG…` | **162,6°** | L стопа | 1 | 0,396 |
| `RIG_Glamrock_Roxy|Roxy_Play_00_Slow_RIG_Glamro…` | **60,8°** | R кисть | 0 | 0,226 |
| `RIG_Glamrock_Roxy|Roxy_Play_00_RIG_Glamrock_Ro…` | **60,8°** | R кисть | 0 | 0,227 |

## Лучшие клипы

| Клип | Макс. ошибка | Худший сегмент | Ступни Y |
|---|---|---|---|
| `RIG_Glamrock_Roxy|Roxy_Stun_Loop_RIG_Glamrock_…` | 9,4° | L плечо | 0,218 |
| `RIG_Glamrock_Roxy|Roxy_Idle_Thrash_RIG_Glamroc…` | 9,4° | L плечо | 0,221 |
| `RIG_Glamrock_Roxy|Roxy_PepTalk_Idle_RIG_Glamro…` | 9,4° | L плечо | 0,165 |
| `RIG_Glamrock_Roxy|Roxy_Stun_In_RIG_Glamrock_Ro…` | 9,4° | L плечо | 0,171 |
| `RIG_Glamrock_Roxy|Glamrock_Roxy_PounceStun_Loo…` | 9,4° | L плечо | 0,378 |
| `RIG_Glamrock_Roxy|Roxy_Stun_OUT_RIG_Glamrock_R…` | 9,4° | R плечо | 0,221 |
| `RIG_Glamrock_Roxy|Roxy_WalkToStop_L_RIG_Glamro…` | 9,4° | R плечо | 0,189 |
| `RIG_Glamrock_Roxy|Roxy_RunToStop_L_RIG_Glamroc…` | 9,4° | R плечо | 0,189 |
| `RIG_Glamrock_Roxy|Roxy_WalkToStop_R_RIG_Glamro…` | 9,4° | L плечо | 0,188 |
| `RIG_Glamrock_Roxy|Roxy_Search_Locker_RIG_Glamr…` | 9,4° | L плечо | 0,193 |
| `RIG_Glamrock_Roxy|Roxy_Idle_LOOP_RIG_Glamrock_…` | 9,4° | R плечо | 0,260 |
| `RIG_Glamrock_Roxy|Roxy_Scan_Down_Both_RIG_Glam…` | 9,4° | L плечо | 0,153 |
| `RIG_Glamrock_Roxy|Roxy_Idle_ScanRight_RIG_Glam…` | 9,4° | R плечо | 0,257 |
| `RIG_Glamrock_Roxy|Roxy_RunToStop_R_RIG_Glamroc…` | 9,4° | R плечо | 0,184 |
| `RIG_Glamrock_Roxy|Roxy_Walk_LOOP_RIG_Glamrock_…` | 9,4° | R плечо | 0,190 |

## Людские анимации: наклон корпуса и посадка на пол

«Наклон» — угол между осью таз→голова и вертикалью (0° = стоит прямо).

| Клип | Наклон таз→голова | Мин. Y ступней | Мин. Y меша | Статус |
|---|---|---|---|---|
| `Dwarf Idle` | 6,2° | 0,134 | -0,090 | ПОД ПОЛОМ |
| `Fast Run` | 33,3° | 0,133 | -0,090 | НАКЛОН ПОД ПОЛОМ |
| `Jumping` | 43,2° | 0,134 | -0,090 | НАКЛОН ПОД ПОЛОМ |
| `Left Turn` | 7,3° | 0,134 | -0,090 | ПОД ПОЛОМ |
| `Right Turn` | 6,8° | 0,134 | -0,090 | ПОД ПОЛОМ |
| `runJump` | 44,9° | 0,131 | -0,090 | НАКЛОН ПОД ПОЛОМ |
| `Walking` | 7,0° | 0,133 | -0,090 | ПОД ПОЛОМ |
