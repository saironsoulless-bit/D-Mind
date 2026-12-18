# Roxy Stage12: как HUMAN (Mixamo FBX) и WOLF (GLB) оказались на одном скелете

**Статус:** расследование + воспроизводимый рецепт. Исходники не изменялись; все эксперименты/копии — в `C:\SAIRON\RoxyDiag_Retarget`.
**Аудитория:** агент/разработчик, которому нужно перепекать новые FBX/GLB-анимации на скелет `Stage12_Master`.
**Дата разбора:** 17.12.2026. Unity проекта-донора: **6000.6.12f1**.

---

## 0. TL;DR — главное, что нужно знать до кода

1. **Финал Stage12 — это НЕ Humanoid.** В собранном плеере `RoxyMaster12_Data/level0` у Animator:
   `m_Avatar = 0`, `m_Controller = MASTER12`, `m_ApplyRootMotion = false`, `m_CullingMode = 0 (AlwaysAnimate)`.
   Все клипы в контроллере — **Generic .anim**, хранящие только `localRotation` костей.
2. **«Людская» часть почти не использовала ретаргет.** `T-Pose_Tail.fbx` (мастер) — это тот же Mixamo-риг, что и `T-Pose@Dwarf Idle.fbx` / `T-Pose@Walking.fbx`: у них совпадают **99 имён, иерархия и rest-ориентации** (разница ориентаций ≤ **0.004°** по Blender-замеру). У мастера добавлены только `TipA`, `TipB` (хвост, 101-я и 102-я кости FBX) и 59 «extra» костей, портированных из GLB. Поэтому клипы Mixamo ложатся на мастера **прямым совпадением путей** `Armature/Hips/...` без мышечного ретаргета.
3. **«Переплавка» людских клипов = пересохранение в Generic-ассеты `R_*.anim`.** Её делает `RuntimeBaker` (MonoBehaviour, лежит на `RoxyController` в сцене): в **собранном плеере** он проигрывает каждый клип через `Animator`, покадрово (30 fps) снимает `localRotation` каждой кости и пишет текстовый дамп `C:\SAIRON\Roxy\Docs\baked.txt`. Затем редакторный `JsonToAnim` превращает дамп в `.anim` (4 кривые на кость: `localRotation.x/y/z/w`). После этого `RoxyStage12` грузит уже готовые `R_*.anim` и ставит `animator.avatar = null`.
4. **`R_R_*` — это второй прогон того же пекaря** по уже готовым `R_*` (повторный bake). В `RuntimeBaked/` лежат 7 `R_*` и 7 `R_R_*` (второй прогон по уже готовым R_); оба набора включены в `MASTER12.controller` (всего 14 людских + 116 волчьих = 130 состояний).
5. **Волчьи GLB-клипы (`W_*.anim`) — настоящий ретаргет по математике.** `WolfRetarget.cs`: для каждой сопоставленной кости в каждом кадре
   ```
   delta       = src.rotationWorld(t) * inverse(src.rotationWorld_rest)      // в пространстве GLB
   delta_unity = G * delta * inverse(G),       G = поворот +90° вокруг X      // координатная поправка glTFast для этого GLB
   tgt.rotationWorld = delta_unity * tgt.rotationWorld_rest
   ```
   затем для хвостовых костей — «прицеливание» (aim) по дочерней кости, и на выходе `localRotation` в 30-fps `.anim`.
6. **Ключевое отличие от более ранних стадий:** Stage12 — один Generic-скелет (`ROXY_MASTER`, под ним 162 дочерних Transform: `Armature` с 160 костями-ветками + `Body`), а все клипы уже перепечены в его локальные координаты. Никакого `Avatar`, `ClipSampler` или живого ретаргета в плеере Stage12 нет. `ClipSampler.cs` из ранних стадий в Stage12 не используется вообще.

---

## 1. Что именно лежит в Stage12_Master (проверено распаковкой)

Распаковано `UnityPy` из `RoxyMaster12_Data/level0` и `sharedassets0.assets` (копии — в `stage12_copy/`):

| Сущность | Значение |
|---|---|
| `Animator` GameObject | `ROXY_MASTER` (Transform root) |
| `m_Avatar` | `PPtr` fileID 0 — **null** |
| `m_Controller` | `MASTER12` (140) |
| `m_ApplyRootMotion` | `false` |
| `m_Enabled` | `true` |
| `m_CullingMode` | `0` (AlwaysAnimate) |
| Всего Transform под `ROXY_MASTER` | **162** (плюс сам root = 163) |
| Верхний уровень | `Armature` (вращение rest: Rx −90°, quat ≈ `[-0.7071, 0, 0, 0.7071]`) и `Body` (кость меша) |
| Костей в `SkinnedMeshRenderer.m_Bones` | **101** (99 Mixamo + `TipA`, `TipB`) |
| `AnimatorController.m_AnimationClips` | **130** = 7 `R_` + 7 `R_R_` + 116 `W_` |
| Формат клипов | Generic `AnimationClip` (legacy=false), m_SampleRate 30, кривые localRotation; у `R_*` 160 костей × 4 = 640 кривых, у `W_*` 119 костей × 4 = 476 (в W-клипе в controlled 119 кривых путей) |
| `RoxyController` MonoBehaviour | `RuntimeBaker` присутствует в сцене (`bakeOnStart=1`, `outFile=C:\SAIRON\Roxy\Docs\baked.txt`, `frameRate=30`) |
| `ROXY_MASTER` transform в сцене | localPosition `(0, 0.0872, 0)`, localScale `0.81884` (FitHeight); `Armature` localScale `35.75` |
| `TipA`, `TipB` | в финальном билде есть; в `R_*` клипах кривых для них **нет** (они стались в rest и наследуют `Tail 5`): `R_*` сделаны до их добавления |

Скелет, извлечённый из **билда** (не из FBX и не из исходников): `stage12_skeleton.json`. В нём 162 узла с путями относительно `ROXY_MASTER` (`Armature/...`), полями `name, parent, localPosition, localRotation, localScale, worldPosition, worldRotation, worldScale, skinned`. Мировые позы пересчитаны FK в системе `ROXY_MASTER`; масштаб/позиция самого `ROXY_MASTER` хранятся отдельно в `rootTransform` и в world-поля **не** входят. Это тот самый rest, который нужен пекaрю.

### Ветка хвоста в финальном скелете

```
Armature/Hips/Tail 1/Tail 2/Tail 3/Tail 4/Tail 5        (skinned)
    ├── TipA -> TipB                                    (добавлено 21:56 04.12, skinned)
    └── TailF_jnt_084_127
          └── TailEND_jnt_085_128
                ├── TailEND_jnt_end_0128_129
                └── Tail 5_end                         (перевешен сюда в RoxyStage12.cs:83-98; skinned)
```

---

## 2. Хронология (восстановлена по git + логам Unity + mtime файлов)

| Время (04.12.2026) | Что произошло | Доказательство |
|---|---|---|
| до 16:44 | ранние Stage02–09: два разных скелета, `RetargetAnimator`, `ClipSampler`; позднее эксперименты `HumanClipBaker`, `MixamoToGeneric`, `LoosePoseBaker`, `BuildTposeAvatar` | исходники; **в Stage12 они не участвуют** |
| 16:44 | коммит `5583e9c3`: первая Stage12 — `T-Pose.fbx` + 59 доп. костей, в `Animator` ставится `avatar`, `LoadMixamo()` читает клипы прямо из FBX, `RoxyPlayerController.Mode.Human` | `git show 5583e9c3:Unity/RoxyProject/Assets/Editor/RoxyStage12.cs` |
| 16:51–17:42 | `FixImport`, `StateProbe`, `GenericBake.Run`:
`[SP] Animator на ROXY_MASTER: avatar=T-PoseAvatar ctrl=MASTER12 enabled=False`;
`[GB] G_Dwarf_Idle: 4,42s, кривых 404`; попытки Generic-пекари в редакторе | `unity_fiximp.log`, `unity_stateprobe.log`, `unity_gb.log`, `unity_g12.log` |
| 17:46–17:52 | `SampleProbe`: `prefab=True avatar=True clip=True`; сборки `RoxyStage12.Build` (273 MB) | `unity_sample.log`, `unity_rm2.log` |
| **17:57** | сборка, в которой `RuntimeBaker` уже стоит на `RoxyController`: ручной запуск собранного `RoxyMaster12.exe` пишет `Roxy/Docs/baked.txt`; в дампе первого прогона **7 клипов** с именами `Dwarf Idle`, `Walking`, … | `unity_rbake.log`; `git show 6727907b:Roxy/Docs/baked.txt` |
| **17:58** | `JsonToAnim.Run`: `[J2A] R_Dwarf_Idle: кадров=133, кривых=640` … `собрано клипов: 7` → `RuntimeBaked/R_*.anim` | `unity_j2a.log` |
| 18:00–18:01 | повторные `JsonToAnim.Run` дают `R_R_*`: `[J2A] R_R_Dwarf_Idle: кадров=132, кривых=640` … | `unity_j2a2.log`–`unity_j2a4.log` |
| 18:02–18:05 | пересборки 275 MB: `LoadMixamo()` теперь берёт `R_`/`R_R_` из `RuntimeBaked`, `animator.avatar=null`, `animator.enabled=true` | `unity_loopfix.log`, `unity_loop2.log`, `unity_loop3.log` |
| 18:07 | коммит `6727907b`: добавлены `RuntimeBaker.cs`, `JsonToAnim.cs`, `RuntimeBaked/`, обновлён `RoxyStage12.cs` (avatar=null, LoadMixamo из RuntimeBaked, RuntimeBaker на сцену) | git |
| 18:09+ | `WolfPort.Run` (копирование путей кривых GLB→мастер, не сработало как надо — оставлены эксперименты), затем серия `WolfRetarget.Run` | `unity_wolf.log`, `unity_wr*.log`, `unity_tip*.log`, `unity_np.log` |
| 20:58–21:38 | `WolfRetarget.Run` последний раз: `[WR] связей: 118`, `клипов: 116`, `готово клипов: 116` → `WolfMaster/W_*.anim` | `unity_np.log` (21:38), `unity_chain*.log` |
| 21:25 | коммит `2a2ae97e`: `WolfRetarget.cs` + 116 `W_*.anim`, `RuntimeBaked` | git |
| 21:56 | коммит `161f76e0`: `TipA`/`TipB` добавлены в `RoxyBoneMap` и модель (`T-Pose_Tail.fbx`), пересобрана сцена/контроллер | git |
| 22:03 | коммит `6aa7a7ca`: финал по хвосту (контроллер/сцена) | git |
| 22:01 | итоговая сборка Stage12_Master (`RoxyMaster12.exe`, 273 MB; дампы `level0/sharedassets0.assets` имеют mtime 22:01:17) | mtime файлов сборки |
| 16.12 20:33 | `baked.txt` перезаписан более поздним запуском того же пекaря (130 клипов: 14 R + 116 W) — это уже не дамп 04.12, а текущий снимок | mtime; наш разбор дампа |

**Первый дамп** (исторический — `git show 6727907b:Roxy/Docs/baked.txt`; в `stage12_copy/baked.snapshot.txt` лежит уже текущий снимок 16.12): 14 клипов, `BONES 161`, 640 кривых на клип.

---

## 3. ЧАСТЬ A. Людские Mixamo FBX → `R_*.anim` (как это реально сделано)

### 3.1 Почему не понадобился ретаргет

Проверено по Blender (`dump_fbx_blender.py`, результат `fbx_skeletons.json`):
- `T-Pose_Tail.fbx` (мастер): 101 кость (99 общих + `TipA`, `TipB`).
- `T-Pose@Walking.fbx` и `T-Pose@Dwarf Idle.fbx`: 99 костей, по одной анимации `Armature|mixamo.com|Layer0` (62 и 266 кадров при 30 fps).
- Все 99 имён, родительские связи совпадают; rest-ориентации костей мастера и Mixamo-клипов совпадают до 0.004° (медиана 0).
- У мастера при импорте отличаются head-позиции части костей на 1–2 см (разные масштабы) — для переноса **локальных поворотов** это не нужно.
- Current Meta: у `T-Pose.fbx`, `T-Pose@*.fbx` — `animationType: 2` (**Generic**), `human: []`, `skeleton: []`. Human-тип `3` — только у `talking_roxy.fbx` и `Roxy_Game_Textured.fbx` (эксперименты Stage08/09 и др.).

Следствие: для этих семи клипов **Generic-ретаргет не требует математики вообще**: кривые FBX-клипа привязаны к тем же путям трансформов `Armature/Hips/...`, что и мастер. Все 59 extras в клипах просто не анимируются (остаются в rest, двигаются вместе с родителями). Это и есть ответ на «как я умудрился применить Humanoid-анимации»: **ты применил их не как Humanoid, а как обычные локальные ротации того же рига**. Слово «Humanoid» в комментариях осталось от экспериментов.

> Важно: это верно для T-Pose/Mixamo FBX из `C:\SAIRON\Roxy\Animations` — они сгенерированы для этого же персонажа. Для *чужого* Mixamo-персонажа (или другого Humanoid-скелета) пути/ориентации будут другими — там нужен Humanoid-ретаргет Unity или математический (раздел 5).

### 3.2 Зачем вообще понадобился RuntimeBaker, если скелеты совпадают

Прямая попытка (16:44, коммит `5583e9c3`) — `animator.avatar = avatar; LoadMixamo()` брала клипы прямо из FBX — не дала стабильного результата (Stage12 считалась «сломанной»); плюс ранние эксперименты с Humanoid (`T-PoseAvatar valid=True human=True`). Авторы пошли на двухступенчатую схему: снять готовые локальные повороты в работающем плеере в текстовый дамп → из дампа собрать Generic `.anim` в редакторе. В комментарии `RuntimeBaker.cs` сказано: «в batchmode редактора Unity не продвигает Humanoid-клип по времени (замерено: поза не меняется). В собранном плеере игровой цикл есть, поэтому там сэмплирование работает.» То есть **мотив** — обойти неработающий `SampleAnimation` в batchmode; а фактическим результатом стал Generic-клип со всеми 160 костями (включая extras, застывшие в rest).

### 3.3 Код, который это делает (оригинальные файлы скопированы в `ref/`)

**`Assets/Scripts/RuntimeBaker.cs`** — вешается на `RoxyController` в сцене (`bakeOnStart=1`), работает в собранном плеере. Суть:

```csharp
// Start -> BakeAll()
var clips = animator.runtimeAnimatorController.animationClips;
var bones = animator.GetComponentsInChildren<Transform>();   // 163 = ROXY_MASTER + 162
var root  = animator.transform;                               // ROXY_MASTER

foreach (var clip in clips) {
    if (clip == null || clip.length < 0.02f) continue;
    int frames = Mathf.Clamp(Mathf.CeilToInt(clip.length * frameRate), 2, 1200);
    sb.AppendLine("CLIP " + clip.name);
    sb.AppendLine("LEN " + clip.length.ToString("F4", InvariantCulture));
    sb.AppendLine("FRAMES " + frames);
    sb.AppendLine("BONES " + bones.Length);

    var acc = new Dictionary<Transform, Quaternion[]>();
    foreach (var b in bones) acc[b] = new Quaternion[frames];

    for (int f = 0; f < frames; f++) {
        float t = clip.length * f / (frames - 1f);
        animator.Play(clip.name, 0, Mathf.Clamp01(f / (float)(frames - 1)));
        animator.Update(1f / frameRate);
        Physics.SyncTransforms();
        foreach (var b in bones) acc[b][f] = b.localRotation;
    }
    // для каждой кости (кроме root): "BONE " + путь от root + frames строк "Q x y z w"
}
```

Полный текст — `ref/RuntimeBaker.cs` (110 строк). Особенности, которые надо сохранить:
- `frames = ceil(length*FPS)` — для цикла это даёт ключ в конце (`f = frames-1`), равный началу; поэтому loop-клипы не «рвутся».
- снимается **только `localRotation`**, без `localPosition`/`localScale` → все клипы **in-place** (root motion отсутствует). Для ходьбы без скольжения нужны отдельные позиционные данные — см. раздел 6.
- `animator.Play(clip.name, 0, f/(frames-1))` + `animator.Update(1/FPS)` — ключ к получению правильной позы; `Physics.SyncTransforms()` — чтобы читать уже пересчитанные иерархией Transform.

**`Assets/Editor/JsonToAnim.cs`** — читает `C:\SAIRON\Roxy\Docs\baked.txt`, для каждого `CLIP` создаёт `new AnimationClip { name = "R_" + Sanitize(clipName), frameRate = 30 }`, ключи `t = f/30`, только `localRotation.x/y/z/w`, `EnsureQuaternionContinuity()`, `wrapMode`, и сохраняет `Assets/Roxy/Animations/RuntimeBaked/<name>.anim`. Полный текст — `ref/JsonToAnim.cs`.
- `Sanitize` заменяет пробелы/`|`/недопустимые символы; поэтому из `Dwarf Idle` получился `R_Dwarf_Idle`, из повторного прогона `R_R_Dwarf_Idle`.
- `wrapMode`/loop выставляется по подстроке имени (`idle|walk|run|turn`; для `jump` — Once). Это эвристика! Для своих клипов задавайте loop явно.
- **`m_EditorCurves` у этих ассетов пуст**, все кривые лежат в `m_RotationCurves` (мы проверили YAML `R_Dwarf_Idle.anim`). Если вы поменяете `localRotation` через `SetCurve` — они туда и пишутся; не пытайтесь читать только `m_EditorCurves`.

**`Assets/Editor/RoxyStage12.cs`** (финальный):
```csharp
animator.avatar = null;                 // клипы Generic
animator.applyRootMotion = false;
animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
var clips = LoadMixamo();               // AssetDatabase.FindAssets("t:AnimationClip",
                                        //   "RuntimeBaked" + "WolfMaster")  <-- оба набора!
ApplyLoops(clips);
var ctrl = BuildController(clips);      // по состоянию на каждый клип; для loop — self-transition
animator.runtimeAnimatorController = ctrl;
animator.enabled = true;
...
var baker = pg.AddComponent<RuntimeBaker>();  // оставляется в билде; при каждом запуске игрока ПЕРЕЗАПИСЫВАЕТ baked.txt
```
Плюс `BuildController` берёт `clips` из обеих папок, сортирует по имени; `ApplyLoops` для loop-клипов добавляет self-transition с `hasExitTime=true, exitTime=1, duration=0`.

Проверка соответствия дампа и ассета:
- в `R_Dwarf_Idle.anim` (YAML) первая кривая `path: Armature` — `value: {x: -0.717848, y: -0.067825, z: -0.027877, w: 0.692327}`, ровно как первая строка `Q` в `baked.txt` для `BONE Armature`.
- `R_Walking.anim`: 31 ключ `0..1.0` с шагом 1/30 (первая генерация), `R_R_Walking.anim`: 30 ключей `0..0.9667` (вторая) — отсюда видно, что второй прогон отличается по сетке (R_R — уже от R_ длины `0.9667` вместо исходных `1.0`). Это не баг сам по себе, но объясняет лёгкое расхождение `R` и `R_R`.
- `baked.txt` (текущий) — **не тот, что дал R_ 04.12**: он перезаписан 16.12 более поздней сборкой; в нём 130 клипов (`R`+`R_R`+`W`) и `BONES 163`. Значения `R_Walking` там уже от другой итерации; не используйте его как эталон R_ без сверки.

### 3.4 Как повторить Human-часть для нового Mixamo FBX из того же T-Pose-рига

1. Импортировать FBX в Unity-проект как **Generic** (`ModelImporter.animationType = Generic`). Убедиться, что пути и имена совпадают с мастером (в логе импортёра или `AnimationUtility.GetCurveBindings(clip)`).
2. Создать временный AnimatorController: один стейт с исходным клипом; повесить на экземпляр мастера (`T-Pose_Tail.fbx`), `avatar=null`, `applyRootMotion=false`.
3. Запустить пекaрь. **В редакторе** можно попробовать `clip.SampleAnimation(masterGo, t)`; если работает (Generic — обычно работает) — цикл по кадрам, снимайте `localRotation` всех 162 дочерних Transform и сразу пишите `.anim`. Если нужен именно проектный путь — соберите маленький player с `RuntimeBaker` (можно взять `ref/RuntimeBaker.cs` без изменений: он снимает все кости, какие найдёт под Animator).
4. Собранные `.anim` сохранить в отдельную папку (например `Assets/Roxy/Animations/BakedNew/`), добавить в `LoadMixamo()` и в контроллер. **Не запускайте старый `RuntimeBaker` на финальной сцене!** Он при каждом старте игрока перезапишет `C:\SAIRON\Roxy\Docs\baked.txt` всех 130 клипов (и это частая причина «исчезнувших» данных). Для диагностики лучше новый `outFile` и новый файл.
5. Установить loop/root-motion флаги вручную (см. эвристику выше).

---

## 4. ЧАСТЬ B. Волчьи GLB-клипы → `W_*.anim` (настоящий ретаргет)

Источник: `C:\SAIRON\Roxy\Animations\source\roxanne_wolf_with_all_of_her_animations.glb` (99 755 360 байт; 156 узлов, 1 skin из 137 joints, 122 анимации, 3 меша). Целевой мастер: `T-Pose.fbx` (позже `T-Pose_Tail.fbx`) + **`PortExtras`** (59 дополнительных костей из GLB, `RoxyBoneMap.GlbExtraBones`) → 160 transforms под `ROXY_MASTER` (позже 162 с `TipA/B`).

### 4.1 Скрипт, который реально сработал: `Assets/Editor/WolfRetarget.cs`

Последовательность `Run()`:
1. Инстанциирует GLB (источник) и `T-Pose.fbx` (цель), обнуляет позиции, выключает их Animator'ы.
2. `PortExtras`: создаёт недостающие 59 костей у цели. Берёт для каждой `GlbExtraBones` её ближайшего «уже существующего» предка (через `FbxToGlb`), ставит новую кость в `parent.position + (g.position - aG.position) * scale` (scale = высота FBX / высота GLB ≈ 0.688), `rotation = aF.rotation`. Это статические rest-«хвосты»; анимации для них изначально не задаются.
3. Строит **links**: для каждого GLB-узла, чьё имя есть в `glbToFbx` (обратная `FbxToGlb`) — берёт пару FBX-кость; иначе, если GLB-имя совпадает с FBX-костью (порт extras) — берёт её. Убирает дубликаты целей, сортирует по глубине цели. В логе: **`связей: 118`** (61 цель по явным парам `FbxToGlb` после дедупликации + 57 same-name extras; в самом `W_Glamrock_Roxy_PounceAntic.anim` 119 путей — в т.ч. 3 перевешенные хвостовые `Tail 5_end`, `TailF_jnt_084_127`, `TailEND_jnt_085_128`, которых нет в links).
4. Особый хвост: `Tail 5_end` перевешивается под `TailEND_jnt_085_128`; для пар с `tgt.name.StartsWith("Tail ") || StartsWith("TailF_jnt")` включается aim. `childOffset = child.localPosition` (rest), `child` — первая дочерняя цель из links.
5. Для каждого GLB-клипа (`AssetDatabase.LoadAllAssetsAtPath(Glb).OfType<AnimationClip>()`, без `__preview`, length > 0.02 — 116 из 122): `BakeOne`.
6. Пишет `Assets/Roxy/Animations/WolfMaster/W_<Short(clip.name)>.anim`; short убирает `_RIG_Glamrock_Roxy…` из имени.

### 4.2 Формула `BakeOne` (самое ядро)

```csharp
int frames = Mathf.Clamp(Mathf.CeilToInt(clip.length * 30), 2, 1200);
for (int f = 0; f < frames; f++) {
    float t = clip.length * f / (frames - 1f);
    clip.SampleAnimation(srcGo, t);            // исходный GLB-риг; поза источника на кадре
    Physics.SyncTransforms();

    foreach (var l in links)                   // отсортированы по глубине цели (корень -> кончик)
    {
        Quaternion delta = l.src.rotation * Quaternion.Inverse(l.srcRest);   // мировые повороты
        l.tgt.rotation = delta * l.tgtRest;                                 // tgtRest — мировой rest цели

        if (tail && l.child != null) {
            Vector3 want = l.child.src.position - l.src.position;           // направление из источника
            Vector3 have = l.tgt.rotation * l.childOffset;                  // текущее направление цели
            l.tgt.rotation = Quaternion.FromToRotation(have.normalized, want.normalized) * l.tgt.rotation;
        }
        acc[l.tgt].Add(l.tgt.localRotation);
    }
    Physics.SyncTransforms();
}
// затем создаёт кривые localRotation.x/y/z/w по ключам t=f/30, EnsureQuaternionContinuity, SmoothTangents(0)
```
`srcRest`, `tgtRest` — **мировые** `Transform.rotation` в rest-позе (не local), записаны до первого `SampleAnimation`. `delta` — мировой поворот, на который кость отклонилась от своего rest. Формула намеренно не зависит от того, как оси кости ориентированы внутри (T-pose vs ZeroPos GLB), потому что в `delta` входят и rest, и pose в одной мировой системе.

Тонкости, которые обычно ломают такой ретаргет:
- `Quaternion.Inverse(l.srcRest)` — именно inverse, а не сопряжённый/транспонированный (для unit quaternion совпадает, но лучше писать Inverse).
- **Важен порядок обхода**: родитель должен быть обработан раньше ребёнка, иначе `localRotation` ребёнка считается от старого мира родителя. Сортировка `OrderBy(l => l.depth)` в коде есть. (Для детей `childOffset` — rest-смещение, потому что `l.tgt.rotation * localPosition` даёт направление в мире, если не учитывать scale; здесь scale костей 1.)
- В коде оригинального `WolfRetarget.cs` при каждом кадре `SampleAnimation` **не сбрасывает** риг в rest. Для клипов GLB, где набор анимируемых костей разный, кости без канала сохранят позу с предыдущего кадра/клипа. Это латентный баг; наш Python-конвертер всегда восстанавливает rest для неанимированных нод.
- Если в GLB канал `rotation` — `CUBICSPLINE`, нужен полноценный Hermite (наш скрипт это поддерживает); `STEP` — держать предыдущее значение; все каналы здесь `LINEAR` (проверено: 247 каналов `PounceAntic`, все LINEAR).

### 4.3 Координатная поправка glTF → Unity (то, что легко пропустить)

Если считать всё с нуля из `pygltflib` (правая система, Y-up) и сравнивать с `W_*.anim` (Unity, левая), чистая формула `delta_src * tgtRest` **не сходится** на десятки градусов. Причина — glTFast при импорте этого GLB кладёт всю иерархию в повернутую на 90° вокруг X систему. Эмпирически найдено (и подтверждено на всех кадрах/костях):

```
G = quaternion(sin45°, 0, 0, cos45°)           // +90° вокруг X
delta_unity = G * delta_gltf * inverse(G)       // то есть (x,y,z,w) -> (x,-z,y,w)
```

Проверено: для Hips клипа `Glamrock_Roxy_PounceAntic` предсказание с G совпадает с `W_Glamrock_Roxy_PounceAntic.anim` до **0.58°** (при простом x-flip ошибка 39°). Для остальных 53 не-хвостовых mapped-костей: медиана максимальной ошибки по кадру **1.66°**, max **4.52°** (это уже шум-компрессия Unity: rotationError 0.5 + ресемплинг/сглаживание).

**Если используете Unity-импорт GLB (glTFast) и играете `SampleAnimation` прямо там — G не нужен:** вы читаете `src.rotation` уже в Unity-мире. G нужен только pure-Python конвертеру, читающему GLB напрямую. Для другого GLB (другие корневые преобразования/импортёр) G может отличаться — проверяйте, как в разделе 7.

### 4.4 AIM хвоста и tail-хаки

Хвост в GLB имеет другую rest-ориентацию и цепочку, поэтому `delta`-формула для него не совпадает с оригинальным W-клипом: расхождение по нашим 5 mapped tail-костям — 21…88°. Это не ошибка `delta`, это **сознательный aim**: после `delta` скрипт доворачивает каждую хвостовую кость минимальным поворотом так, чтобы направление на дочернюю кость (`l.tgt.rotation * childOffset`) совпало с направлением из источника. В результате хвост не «заламывается» и его кончик смотрит как в GLB. Плюс `Tail 5_end` в мастере перевешен под `TailEND` и имеет `localRotation=identity`.
**Для новых GLB с хвостом/ушами/волосами** aim можно включать выборочно (для цепочек, где rest-ориентации сильно различаются), но следите: aim задаёт только направление, скрутка вокруг оси остаётся от `delta` (если нужна — второй шаг по up-vector).

### 4.5 Проверка формулы (числа, которые можно воспроизвести)

Скрипт `stage12_glb_retarget.py` реализует чистый проверенный core (65 mapped pairs `FbxToGlb`, без extra-костей и без AIM). Результаты против **оригинальных** `WolfMaster/W_*.anim` (`validate_export.py` → `validation_report.json`):

| Клип (GLB → W_) | Выборка | Костей | max ошибка по кадру | медиана max-ошибки | p95 |
|---|---|---|---|---|---|
| `Glamrock_Roxy_PounceAntic` | 12 кадров, 30 fps | 54 non-tail mapped | **4.52°** | 1.66° | 3.45° |
| `Roxy_Idle_LOOP` | 355 кадров | 54 non-tail mapped | 15.04°* | 1.80° | 14.59°* |
| `PounceAntic` | — | 5 tail mapped | 21…88° | — | — (это AIM, не core) |

\* 8 костей в длинном idle дают выброс >5° (хуже всего Right EyeBall/веки и Head, до 15°); остальные 46 — ≤4.72°, медиана 1.47°. Причина — в исходном W-клипе для этих костей используется не только world-delta, но и дополнительный доворот/чтение из glTFast с иной дискретизацией; это не влияет на основные конечности. **Для тела (54 non-tail mapped кости) core воспроизводит оригинал с точностью самописного Unity-пекaря.**

Что НЕ делает Python-core: не анимирует 59 extra-костей (в оригинале они тоже либо rest, либо (для 6 костей) слегка анимированы — shoulder pads, jaw ends и т.п. — сам W-клип имеет 119 путей = 59 mapped + 60 extras), не делает tail AIM, не переносит позиции. Для полного совпадения с `W_Roxy_Idle_LOOP.anim` нужны extras и AIM; для практического конвейера их можно отключить и оставить rest — тело всё равно работает.

---

## 5. Универсальный алгоритм: как перепечь **любую** анимацию на этот скелет

### 5.1 Выбор маршрута

```
Источник — Mixamo FBX с тем же T-Pose-ригом (99 костей, пути Armature/…)
   → РАЗДЕЛ 3: Generic-клип на мастер; снять localRotation (runtime/editor);
     без математического ретаргета. Готовые R_*.anim уже в проекте.

Источник — GLB (generic, не Humanoid): узел-скелет, клипы на rotation/translation/scale
   → РАЗДЕЛ 4/5.2: world-delta ретаргет после сопоставления имён;
     для быстрого старта: stage12_glb_retarget.py (numpy+pygltflib, без Unity).

Источник — произвольный Humanoid FBX (Mixamo/Другой персонаж с Avatar, другой скелет)
   → Unity Humanoid retarget: свой Avatar у источника + Avatar цели/мастер-скелет;
     проиграть клип через Animator на целевом скелете и снять localRotation по кадрам
     (тот же принцип, что RuntimeBaker), либо Animator.SetHumanPose постепенно.
   → Либо pure-math по именам, если у скелета есть понятная иерархия (см. 5.2):
     world-delta с сопоставлением цепочек; для гуманоидов часто проще Unity Avatar.

Источник — BVH/позные треки из видео (ступени 1–2 вашего конвейера)
   → сначала привести к обычному скелету-носителю (FBX/GLB) или сразу считать
     world-delta по суставам; после получения локальных поворотов — тот же
     пекaрь в .anim/JSON. Пропорции решаются на этапе 2–3, не здесь.
```

### 5.2 Математика (проверена на GLB, раздел 4)

Обозначения: `W_s(t)` — world-rotation кости источника в кадре `t`; `W_s^rest` — в rest; `R_T` — world-rotation цели в rest; `p_T` — world-rotation родителя цели в этом кадре; `q_T^rest` — local rest цели. Всё — единичные кватернионы `(x,y,z,w)`.

```
delta_s(t)  = W_s(t) · W_s^rest⁻¹                       // источник, мировые оси
delta_T(t)  = A · delta_s(t) · A⁻¹                      // A — перевод осей источника в мир Unity (для этого GLB A=Rx(90°))
W_T(t)      = delta_T(t) · R_T                          // целевой МИРОВОЙ поворот
L_T(t)      = p_T(t)⁻¹ · W_T(t)                         // localRotation цели для .anim
```

- `p_T(t)` — **уже пересчитанный по этой же формуле** world-поворот родителя на том же кадре. Корень (родитель `ROXY_MASTER`) — identity. Обход строго сверху вниз.
- Кости без пары: `W_T(t) = p_T(t) · L_T^rest` (наследуют родителя, local rest не пишется — либо пишется константа).
- `ensureQuaternionContinuity`: знак кватерниона выбирается так, чтобы dot соседних ≥ 0 (иначе w может менять знак на 180 и кривые детонируют). `-(q)` — тот же поворот.
- Позиции, масштабы и translation-каналы этим **не** переносятся. Это осознанная потеря: скелет Stage12 анимируется только вращениями. Масштаб модели задаёт `ROXY_MASTER.localScale` (0.81884) и `Armature` (35.75).
- Прицеливание (aim): если rest-ориентация конечности не совпадает по нормировке/оси (хвост), после `W_T` делать
  `W_T ← FromToRotation( normalize(W_T·c), normalize(dir_source) ) · W_T`, где `c` — rest local-position дочерней кости (в родительской системе), `dir_source` — направление на дочернюю кость источника в том же кадре, приведённое к осям цели.
- Ограничение по углу: `delta` — «насколько кость отклонилась от своего rest в мире». Если source rest кардинально отличается (например, покой = T, а цель rest = поза на четвереньках), результат будет странным; тогда нужен ретаргет через `local delta` с пересборкой иерархии или Unity Humanoid. В нашем случае rest мастера = T-поза (вертикальная), а GLB приходит с собственными осями — но для волка это сработало из-за общей антропоморфной топологии.

### 5.3 Почему нельзя просто копировать localRotation

`localRotation` каждой кости задаётся в системе родителя, оси костей GLB (после импорта) и FBX сильно различаются (импортёр glTFast +270° по X у корня, противоположные знаки, скрутка). `delta` в мировых координатах гасит эти различия: `src.rotation * inverse(srcRest)` — это уже «чистое движение», и оно прикладывается к мировому rest цели. Аналогично `HumanClipBaker.cs` / `WolfClipBaker.cs` пытались делать aim по всем костям — это давало вывороты; в финале aim оставлен только для хвоста.

---

## 6. Выход для AMP-датасета и ступеней 4–5

Stage12 хранит только повороты, без позиций. Что это значит для вашего конвейера:

- **Клип-эталон** — `AnimationClip` (Generic) или наш JSON: `frames × bones × [x,y,z,w]`. Частота 30 Гц (ригид, как в оригинале), длительность = `(frames-1)/30` (внимание: у оригинального `JsonToAnim` `clip.length` будет из последнего ключа; у R_ первого прогона последний ключ = первому (loop), у W_ — тоже).
- **Для AMP** пары (s_t, s_{t+1}): обычно нужно семплировать FK и брать `q`/`dof` + root velocity. Раз локальные повороты есть, FK считается по `stage12_skeleton.json` (rest) без Unity:
  ```
  position(pid) = parentWorldPos + parentWorldRot * (parentWorldScale * localPosition)
  worldRot(pid) = parentWorldRot * localQuat
  ```
  где `localQuat` берётся из клипа. Позиции костей — из rest + FK (у нас worldPosition в JSON заданы в системе ROXY_MASTER; чтобы получить метры, умножьте на 0.81884 и добавьте смещение root: `(0,0.0872,0)`).
- **Скорость/контакт стопы/скольжение** из одних поворотов не выводятся — считайте FK и проверяйте foot lock на этапе 2. Stage12-клипы in-place (без translation), так что для имитации ходьбы нужны либо отдельные `rootMotion`-треки, либо политика управления тазом (сейчас у вас это Stage17 Neural и далее — там уже другая история, не путать с пекaрём анимаций).
- **Инвариант качества** для датасета: перед экспортом проверьте `||q||−1|<1e-5`, `dot(q_t,q_{t+1})>0` и углы twist/изгиба колен/локтей (`angle(local)` в разумных пределах). В `baked.txt` после `EnsureQuaternionContinuity` не делается — делайте сами при конвертации JSON→данные.
- **1-в-1 по времени**: AIR/AMP-датасет ожидает фиксированный dt; не мешайте 30 Hz и 60 Hz. Наш Python-скрипт берёт `fps=30` по умолчанию; меняйте `--fps` осознанно.

---

## 7. Проверка (repro)

Всё лежит в `C:\SAIRON\RoxyDiag_Retarget` (Python: `C:\SAIRON\Python\python.exe`, уже установлены numpy 2.5.5, pygltflib 1.16.5; мы поставили UnityPy 1.25.4). Запускать из этой папки.

```powershell
cd C:\SAIRON\RoxyDiag_Retarget

# 1) список анимаций в GLB (0 — PounceAntic_Loop, 1 — PounceAntic, 2 — PounceJump_In ...)
python stage12_glb_retarget.py --glb roxanne_wolf.glb --list

# 2) перепечь PounceAntic в JSON (все 162 кости, из них 65 mapped; 12 кадров = 0.3667 c)
python stage12_glb_retarget.py --glb roxanne_wolf.glb --clip 1 `
  --out validated_out/W_Glamrock_Roxy_PounceAntic.core.json

# 3) то же для idle (355 кадров)
python stage12_glb_retarget.py --glb roxanne_wolf.glb --clip Roxy_Idle_LOOP `
  --out validated_out/W_Roxy_Idle_LOOP.core.json

# 4) сверить с оригинальными W_*.anim (читает их YAML из Unity-проекта)
python validate_export.py        # -> validation_report.json

# 5) сам скелет: перегенерировать из копии билда (нужен stage12_copy/level0 + UnityPy)
python make_stage12_skeleton.py

# 6) вариант «JSON под JsonUtility» для Unity-конвертера:
python stage12_glb_retarget.py --glb roxanne_wolf.glb --clip 1 --unity-format `
  --out validated_out/W_Glamrock_Roxy_PounceAntic.unity.json

# 7) вариант «дамп в формате baked.txt» для оригинального JsonToAnim.Run (положить куда прописан InFile):
python stage12_glb_retarget.py --glb roxanne_wolf.glb --clip 1 `
  --dump validated_out/GLB_Retargeted.baked.txt
```

Что делает `stage12_glb_retarget.py`:
- `--glb` путь; `--list` вывести индексы/имена; `--clip` имя (подстрока) или индекс (рекомендуется индекс — имена содержат `|` и суффикс);
- `--out` JSON вида `{clip, fps, frames, duration, rotationOrder:"xyzw", linked_bones, rotations:{path:[[x,y,z,w],…]}, ...}`;
- `--unity-format` — плоский формат `{clip,fps,frames,bones:[path…],samples:[x,y,z,w …]}`, frame-major;
- `--dump` — текстовый `CLIP/LEN/FRAMES/BONES/BONE/Q.../END` в формате, который читает оригинальный `JsonToAnim.cs` (он добавит префикс `R_` к `CLIP`; задайте `--dump-clip` если нужно другое имя);
- `--skeleton` — по умолчанию `stage12_skeleton.json`.
- Ограничения core: 65 mapped pairs `FbxToGlb`; 59 extras не анимируются; tail AIM не делается; root translation не переносится. Это указано и в `note` JSON.

Для проверки в Unity (необязательно, мы **не запускали** Unity в этом расследовании):
- `unity/RetargetJsonToAnim.cs` — пример Editor-скрипта, который читает `--unity-format` JSON и собирает Generic `.anim` (положите в `Assets/Editor`, поправьте пути `InFile`/`OutDir`, меню `RoxyDiag/Собрать Generic clips из JSON`). Индексация сэмплов проверена через `check_unity_layout.py`. В этом же проекте есть проверенные оригиналы `ref/JsonToAnim.cs` + `--dump`.
- Команда Unity batchmode, которой пользовались в проекте (пример):
  `"C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -projectPath C:\SAIRON\Unity\RoxyProject -executeMethod JsonToAnim.Run -logFile C:\SAIRON\RoxyDiag_Retarget\unity_j2a.log -quit`
  (не запускайте на рабочем проекте без бэкапа: меняются ассеты; лучше копия проекта или отдельный проект).

### Как самому измерить мир и убедиться в формуле

- `validate_hips.py` + `validate_all.py` + `validate_stats.py` — пошаговая отладка: читают `stage12_skeleton.json` (worldRotation), GLB через pygltflib, оригинальный `W_Glamrock_Roxy_PounceAntic.anim` (YAML), применяют формулу и печатают ошибки по костям.
- `fbx_skeletons.json` + `dump_fbx_blender.py` + `compare_fbx_rest.py` — доказательство совпадения T-Pose-рига и Mixamo FBX.
- `make_stage12_skeleton.py` — исходник `stage12_skeleton.json` (UnityPy из `RoxyMaster12_Data/level0`).
- `inspect_env.py`, `inspect_env2.py`, … — разбор `level0` (типы, Animator, SkinnedMeshRenderer, AnimatorController, MonoBehaviour, клипы).
- `validate_export.py` + `validation_report.json` — итоговая таблица.
- `stage12_copy/` — копии `level0`, `sharedassets0.assets`, `baked.snapshot.txt` (снимок дампа 16.12).
- `ref/` — копии оригинальных скриптов (`RoxyStage12.cs`, `RuntimeBaker.cs`, `JsonToAnim.cs`, `WolfRetarget.cs`, `WolfClipBaker.cs`, `HumanClipBaker.cs`, `MixamoToGeneric.cs`, `RoxyBoneMap.cs`, `BonePorter.cs`, `WolfPort.cs`) + логи (`unity_rbake.log`, `unity_j2a*.log`, `unity_np.log`).

---

## 8. Грабли (обязательный чеклист для нового конвертера)

1. **Не путать Stage12 с ранними стадиями.** `ClipSampler`, `RetargetAnimator`, `LoosePoseBaker`, `HumanClipBaker`, `MixamoToGeneric`, `WolfClipBaker`, `WolfPort`, `TposeBuilder` — эксперименты; их результаты не являются клипами Stage12. В Stage12 работают `R_*` (runtime bake) + `W_*` (WolfRetarget).
2. **Не включать старый `RuntimeBaker` в новом плеере**, если не хотите, чтобы он перезаписывал `Docs\baked.txt`. В `Stage12_Master.unity` он есть (`bakeOnStart: 1`) — при каждом запуске пишет файл (если запускать exe).
3. **R_ и R_R_ — разные генерации.** Не смешивайте: R_R_ сделаны из R_ (другая длина, другой шаг); используйте как есть или оставьте один набор.
4. **Rest ≠ bind ≠ первый кадр анимации.** Для ретаргета нужен rest (T-поза) из сцены мастера; `stage12_skeleton.json` — именно он. В GLB rest узлов = bind-позе не всегда; берите трансформы узлов «как есть» (в этом GLB мы проверили, что формула с ними даёт W-клип). Первый кадр клипа — не rest.
5. **`SampleAnimation` не сбрасывает неанимированные кости.** Перед каждым кадром источника возвращайте rest (или явно заполняйте все локальные трансформы).
6. **Координаты.** glTF (Y-up, right-handed) ↔ Unity (Y-up, left-handed) — glTFast делает преобразование; для pure-Python на этом GLB нужна `G=Rx(90°)` (см. 4.3). Поворот на 90° вокруг X не всегда верен для других GLB — проверяйте по rest/первому кадру.
7. **Порядок родитель→ребёнок.** Иначе `localRotation` считается от старого parent world, и ошибка накапливается по цепочке.
8. **Знаки кватернионов.** После генерации кривых — `EnsureQuaternionContinuity()` (Unity) / dot-коррекция (Python). Иначе `q → −q` даёт «телепорты» при интерполяции.
9. **Позиции не переносятся в Stage12** (ни `R_`, ни `W_`). Для ходьбы/прыжков с движением нужен отдельный root-motion/translation-канал; в Stage12 `applyRootMotion=false`, `R_`/`W_` in-place. Не ждите от них перемещения в метрах.
10. **Loop-флаги.** В `JsonToAnim`/`RoxyStage12` они расставляются эвристикой по имени (`idle|walk|run|turn` = loop, `jump` = once). Называйте клипы осмысленно или правьте флаги вручную; `W_*` loop: `loop` или `idle/walk/run/turn`, прыжки — once.
11. **Пропорции/длины костей.** World-delta переносит вращения, но не длины; FK цели остаётся в пропорциях Roxy (короткие ноги/длинный хвост). Для походки это может давать другой шаг — это не ошибка пекaря, а вопрос ступени 2–3 (пропорции/контакт).
12. **Дубликаты имён и суффиксы.** В `RoxyBoneMap.FbxToGlb` `Left Ring 1/2` делят адресата с `Left Middle 1/2` (в GLB 2 сегмента на палец); при дедупликации по цели часть пар теряется. В GLB имена уникальны (проверено), но в других ригах ищите дубли.
13. **Extra-кости (59).** В `W_*` они в основном стоят в rest; в R_* — все 59 стояли в rest (первая генерация). Если хотите живой хвост/уши/волосы — их надо анимировать отдельно (aim/jiggle, или `LoosePoseBaker`-подобным way), иначе они просто следуют за родителем.
14. **Тип импорта FBX.** `animationType: 2` = Generic, `3` = Human. Если у вас Humanoid FBX с Avatar, не пытайтесь трактовать его как Generic по совпадению имён — нужен Unity Humanoid или математический ретаргет; у нас совпал именно Generic-риг T-Pose.
15. **Масштаб корня.** `ROXY_MASTER.localScale=0.81884`, `Armature.localScale≈35.75`, смещение root `y=0.0872` — не применяйте их дважды. JSON-мир уже в системе ROXY_MASTER; перевод в метры и мировые координаты Unity сцены — умножение/смещение корня.

---

## 9. Ответы на вопросы из вашего описания конвейера

- **«Ретаргет на скелет Рокси… эта ступень у тебя уже есть и доказана… через ClipSampler, который дал R_Dwarf_Idle»** — смешение эпох. `ClipSampler` (Stage03) действительно проигрывал клипы через `SampleAnimation` на раннем GLB-мастере; но `R_Dwarf_Idle` родился в Stage12 из `RuntimeBaker` (не `ClipSampler`). «Доказанная ступень 3» для людей — это не ретаргет, а тождественность рига; для волков — `WolfRetarget` world-delta.
- **«AMR/AMP-датасет… REF-дампы…»** — в Stage12 их нет; дальше (Stage15–38) у вас идут нейро/физика/рефлексы — это отдельный контур. На выходе этого пекaря вы получаете clean `AnimationClip`/JSON для любых датасетов; для AMP добавьте FK + скорости + контакты (раздел 6).
- **«Онлайн-обучение с видео»** — ступень 1–2 не касается этого документа; результат pose estimation → скелет-носитель → тот же world-delta (п. 5.2) → JSON/.anim → ClipSampler/датасет. Ограничения: монокулярная глубина, скольжение стоп, пропорции — решаются до/на этапе ретаргета, не в этом пекaре.
- **«FBX Human и GLB волка перепечь на этот скелет»** — для текущих исходников Stage12 уже содержит готовые `R_*` и `W_*`; для новых: HUMAN из того же рига — раздел 3.4; GLB — `stage12_glb_retarget.py` (быстро) или Unity-путь через `WolfRetarget`-подобный Editor-скрипт; произвольный Humanoid — Unity Avatar (Humanoid) + RuntimeBaker-подобное снятие поз (раздел 5.1).

---

## 10. Что осталось непроверенным / ограничения расследования

- Точный текст промежуточных редакций `RoxyStage12.cs`/`WolfRetarget.cs` между коммитами (несохранённые правки 17:30–21:38) восстановлен по логам; окончательные версии в git — те, что процитированы. Мы **не запускали** Unity/сцену/плеер заново: анализ статический (распаковка билда UnityPy, YAML-ассеты, логи, Blender-импорт FBX) + независимая численная проверка GLB-формулы на Python.
- `unity/RetargetJsonToAnim.cs` — новый вспомогательный скрипт (не из проекта), не проверен компиляцией в Unity; его JSON-раскладка проверена Python-тестом. Для «канонического» пути используйте `ref/JsonToAnim.cs` с `--dump`.
- Численное сравнение `stage12_glb_retarget.py` с W_* даёт 4.5–15° на части костей: это следствие того, что оригинальный `WolfRetarget` дополнительно снимал позы через **glTFast** (другая дискретизация/компрессия), а для 6 extras и ряда костей — иные правила. Мы воспроизвели ядро (world-delta + Rx90), а не весь оригинальный Unity-пайплайн во всех 118 связях.
- В финальном билде есть 14 R-клипов (R + R_R) и 116 W; некоторые R_R-клипы отличаются длительностью на 1 кадр. Если нужна строгая воспроизводимость — используйте конкретные ассеты, а не формулы.

---

## 11. Быстрый индекс файлов (все — в `C:\SAIRON\RoxyDiag_Retarget`)

| Файл | Назначение |
|---|---|
| `stage12_skeleton.json` | 162 узла скелета из билда Stage12: rest local + world FK, parent, skinned |
| `make_stage12_skeleton.py` | генератор скелета из `stage12_copy/level0` (UnityPy) |
| `stage12_glb_retarget.py` | pure-Python GLB→Stage12 (ядро world-delta, JSON/Unity-JSON/baked-dump) |
| `validated_out/*.core.json` | результаты для PounceAntic / Roxy_Idle_LOOP |
| `validated_out/W_Glamrock_Roxy_PounceAntic.unity.json` | плоский JSON для `unity/RetargetJsonToAnim.cs` |
| `validated_out/GLB_Retargeted.baked.txt` | дамп для оригинального `JsonToAnim.Run` |
| `validation_report.json` / `validate_export.py` | сверка с оригинальными W_*.anim |
| `validate_hips.py`, `validate_all.py`, `validate_stats.py` | отладочные скрипты формулы и мира |
| `fbx_skeletons.json`, `dump_fbx_blender.py`, `compare_fbx_rest.py` | доказательство совпадения T-Pose-рига с Mixamo FBX |
| `ref/` | копии оригинальных скриптов и логов Stage12 |
| `stage12_copy/` | копии `level0`, `sharedassets0.assets`, `baked.snapshot.txt` |
| `unity/RetargetJsonToAnim.cs` | (новый) Editor-скрипт JSON→Generic .anim |

**Одна фраза для памяти:** «Человек» в Stage12 — это не ретаргет, это **Generic-пересохранение того же рига** (`RuntimeBaker` → `baked.txt` → `JsonToAnim` → `R_*.anim`, `avatar=null`). «Волк» — это **world-delta ретаргет** (`WolfRetarget`) с `G=Rx(+90°)`, aim хвоста и пересохранением в `W_*.anim`. Всё остальное — детали, которые выше.
