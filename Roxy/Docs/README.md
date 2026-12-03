# Roxy Simulation — Spine Engine

**Цель проекта:** создать симуляцию мира, в котором будет жить сознание/личность Roxy.

**Текущий этап: спинной мозг (spine engine).**
Разум не двигает ногами напрямую — он отдаёт намерение («идти туда»), а спинной мозг
превращает намерение в конкретные углы суставов, стабилизируя центр масс.
Это тот же принцип, что в биологии: кора ставит задачу, спинной мозг исполняет паттерн.

## Дорожная карта

| Этап | Содержание | Статус |
|------|-----------|--------|
| 0 | Инфраструктура: Unity, Blender, Python, Git | ✅ |
| 1 | Сцена + проверка физики проекта (эталон: куб лежит, не пружинит) | 🔄 |
| 2 | Два тела в T-позе (FBX + GLB), сравнение скелетов, разница | ⬜ |
| 3 | Ретаргет 122 анимаций GLB → скелет FBX | ⬜ |
| 4 | Плеер анимаций: Human / Wolf (Tab), Idle / Walk / Run / Jump / RunJump | ⬜ |
| 5 | Рэгдолл: капсулы, массы, суставы с человеческими лимитами | ⬜ |
| 6 | Калибровка суставов (колени не гнутся назад, локти не переразгибаются) | ⬜ |
| 7 | Обучение стоять (баланс ЦМ, напряжение ног и спины) | ⬜ |
| 8 | Коридорное обучение имитации походки по анимациям | ⬜ |

## Ассеты

### Модель
- `Roxy/Model/T-Pose.fbx` — тело в T-позе, целевой скелет для ретаргета.

### Анимации
- `Roxy/Animations/T-Pose@*.fbx` — 7 базовых анимаций (Idle, Walk, Run, Jump, runJump, Left/Right Turn).
- `Roxy/Animations/source/roxanne_wolf_with_all_of_her_animations.glb` — игровая модель
  со всеми 122 анимациями. Источник для ретаргета.

### Выходы этапов (то, что можно запустить глазами)
- `Roxy/Stage01_Physics_Player/RoxyPlayer.exe` — проверка физики.
- `Roxy/Stage02_Animation_Player/` — плеер анимаций.

## Инструменты

| Инструмент | Путь |
|-----------|------|
| Unity Hub | MSIX-пакет `UnityTechnologies.UnityHub` |
| Unity Editor | ставится через Hub |
| Blender 3.6.23 | `C:\SAIRON\Blender\Blender3.6\blender.exe` |
| Python 3.12 | `C:\SAIRON\Python\python.exe` |
| Git | `C:\Program Files\Git\cmd\git.exe` |

## Unity-проект

`C:\SAIRON\Unity\RoxyProject` — проект с автоматической сборкой:

```powershell
pwsh -File C:\SAIRON\Unity\RoxyProject\Build-Stage01.ps1
```

Скрипт создаёт сцену, собирает Windows-плеер и кладёт его в `Roxy/Stage01_Physics_Player`.

## Анализ ассетов

```powershell
# GLB: скелет, анимации, материалы
C:\SAIRON\Python\python.exe C:\SAIRON\Roxy\Docs\analyze_glb.py

# Сравнение скелетов FBX vs GLB (через Blender)
C:\SAIRON\Blender\Blender3.6\blender.exe --background --factory-startup `
  --python C:\SAIRON\Roxy\Docs\analyze_skeletons.py -- C:\SAIRON\Roxy\Docs\skeleton_report.json
```
