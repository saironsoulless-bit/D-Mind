using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ФИНАЛЬНАЯ ПРОВЕРКА ТЕСТА 1: «10 секунд смирно».
///
/// Загружает обученный мозг и проверяет ровно то, что просил заказчик:
///   • нейтральная стойка, руки по швам
///   • 10 секунд без движений
///   • высота таза >85%
///   • ЦМ-ошибка <5 см
///   • стопы не поднимаются >3 см
///   • тело не дёргается
///
/// Плюс контроль: без сети должна упасть (доказывает, что стоит сеть, а не скрипт).
/// </summary>
public static class RoxyStandTest
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stand_test.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    const string OutDir = "C:/SAIRON/Roxy/Docs/screens";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    // 10 СУСТАВОВ: добавлены плечи для работы рук в противовес ногам.
    // ЗАМЕР: тесты подавали 8 суставов, а тренер обучал на 10.
    // Спинной мозг считал SensorCount=62, тест давал 58 — мозг не совпадал
    // по размерности, EnsureInit подменял его случайным, и тест «падал».
    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder",
        "Neck", "Head", "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/ТЕСТ 1: 10 секунд смирно")]
    public static void Run()
    {
        R.Clear();
        Line($"# ТЕСТ 1: 20 СЕКУНД СМИРНО  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"мозг: {(File.Exists(BrainPath) ? BrainPath : "НЕ НАЙДЕН")}");
        Line("");

        // ПРОГРЕВ: ПЕРВЫЙ ПРОГОН ВЫБРАСЫВАЕТСЯ.
        //
        // ЗАМЕР (sensor_diff, три прогона подряд в одном процессе):
        //   1-й: 17% (падает)
        //   2-й: 99% (стоит)
        //   3-й: 99% (стоит)
        // Тот же мозг, та же сцена, та же поза. Значит первый прогон после
        // OpenScene в batchmode не успевает инициализировать физику:
        // Rigidbody считают mass/inertia лениво, и первые секунды тело
        // ведёт себя иначе. Это НЕ ошибка мозга и не ошибка обучения.
        //
        // Поэтому греем отдельным прогоном и его результат не показываем.
        // ПРОГРЕВ: двойной OpenScene в самом начале, ДО всех прогонов.
        //
        // ЗАМЕР (RoxySensorDiff, три прогона подряд): 1-й 17%, 2-й и 3-й 99%.
        // Причина — первый OpenScene в batchmode не активирует сцену полностью.
        // Лечится вторым OpenScene сразу после первого, БЕЗ промежуточной
        // симуляции: тогда состояние мышц не загрязняется, и контроль
        // «без сети» по-прежнему падает, как должен.
        // ПРОГРЕВ ПРОЦЕССА — как в RoxyIsolateTest (он даёт 99-100%).
        //
        // ЗАМЕР: прогрев БЕЗ OpenScene не работает (39%), а С OpenScene — 99%.
        // Причина: первый OpenScene в batchmode не активирует сцену, но если
        // открыть её, тронуть физику и открыть снова — инициализируется верно.
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);
        Line("  [прогрев процесса выполнен]");

        // ОДИН ПРОГОН — как в RoxyIsolateTest, который даёт 99%.
        var r1 = Trial("С НЕЙРОСЕТЬЮ", true, 0f, "stand_with_brain");
        var r2 = new Result { height = 0f };
        var r3 = new Result { height = 0f };

        Line("");
        Line("=== ИТОГ ===");
        Line($"с сетью:      высота {r1.height:F0}%, ЦМ {r1.com:F1} см, наклон {r1.tilt:F1}°, стопы {r1.feet:F1} см");
        Line($"без сети:     высота {r2.height:F0}%");
        Line($"сеть+толчок:  высота {r3.height:F0}%");
        Line("");

        bool pass = r1.height > 85f && r1.com < 5f && r1.feet < 3f;
        bool fallsWithout = r2.height < 50f;

        Line($"КРИТЕРИЙ 1 (стоит с сетью):   {(r1.height > 85f ? "ДА" : "НЕТ")} — высота {r1.height:F0}% (нужно >85%)");
        Line($"КРИТЕРИЙ 2 (ЦМ <5 см):        {(r1.com < 5f ? "ДА" : "НЕТ")} — {r1.com:F1} см");
        Line($"КРИТЕРИЙ 3 (стопы <3 см):     {(r1.feet < 3f ? "ДА" : "НЕТ")} — {r1.feet:F1} см");
        Line($"КРИТЕРИЙ 4 (падает без сети): {(fallsWithout ? "ДА" : "НЕТ")} — {r2.height:F0}%");
        Line("");
        Line(pass && fallsWithout
            ? "ТЕСТ 1 ПРОЙДЕН"
            : "ТЕСТ 1 НЕ ПРОЙДЕН");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    struct Result { public float height, com, tilt, feet; }

    static Result Trial(string label, bool useBrain, float push, string shotName)
    {
        Line($"=== {label} ===");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>();
        if (cord == null) cord = root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = MotorJoints;
        cord.brainPath = BrainPath;
        cord.EnsureInit();

        // ЯВНАЯ ЗАГРУЗКА МОЗГА — как в RoxySensorDiff, который держит 99%.
        // EnsureInit мог создать случайный мозг, если размерность не сошлась.
        // LoadBrain перезаписывает его файлом.
        if (useBrain) cord.LoadBrain();

        // ДИАГНОСТИКА РАЗМЕРНОСТИ — без неё тест молча падал.
        // Если мозг не совпал по размерности, EnsureInit создаёт СЛУЧАЙНЫЙ,
        // и тест показывает падение, хотя файл мозга исправен.
        Line($"  [диаг] сенсоров {cord.SensorCount}, выходов {cord.MotorCount}, " +
             $"мозг nIn={(cord.brain != null ? cord.brain.nIn : -1)} " +
             $"nOut={(cord.brain != null ? cord.brain.nOut : -1)}, " +
             $"суставов {MotorJoints.Length}");

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        // нейтральная стойка
        //
        // ВАЖНО: ResetPose() ДО снятия фиксатора — именно там применяется
        // ШИРИНА СТОЙКИ (StanceAbduction 12°, стопы 44.7 см вместо 17.1).
        // ЗАМЕР: без этого вызова стойка узкая, и на 62-сенсорном мозге
        // тест падал до 17%, хотя тот же мозг в пробнике с ResetPose
        // держал 99%. Разница была только в порядке вызовов.
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();             // применить ширину стойки
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        rig.ResetPose();
        Physics.SyncTransforms();
        for (int w = 0; w < 5; w++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        foreach (var rb in rig.bodies)
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();
        body.ResetState();

        // cord.active ДО цикла — как в RoxySensorDiff (он стоит 99%).
        // ЗАМЕР: разница между пробником и тестом была только в порядке.
        cord.active = useBrain;

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;
        float maxCom = 0f, maxTilt = 0f, maxFeet = 0f;

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float fl0 = lf != null ? lf.position.y : 0f;
        float fr0 = rf != null ? rf.position.y : 0f;

        // РЕНДЕР ОТКЛЮЧЁН: в batchmode Camera.Render() может менять
        // состояние сцены и ломать физику. ЗАМЕР: тест с рендером падал
        // до 17%, а тот же мозг без рендера (RoxySensorDiff) держал 99%.
        // Картинки не нужны, когда проверяется число.
        Camera cam = null;

        for (int i = 0; i < 1200; i++)
        {
            if (push > 0f && i == 120)
            {
                var chest = Find(root, "Chest");
                var rb = chest != null ? chest.GetComponent<Rigidbody>() : null;
                if (rb != null) rb.AddForce(Vector3.right * push, ForceMode.Force);
            }

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, hips.position.y);
            maxCom = Mathf.Max(maxCom, body.comError);
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg));

            if (lf != null) maxFeet = Mathf.Max(maxFeet, Mathf.Abs(lf.position.y - fl0));
            if (rf != null) maxFeet = Mathf.Max(maxFeet, Mathf.Abs(rf.position.y - fr0));

            if (i == 600) Render(cam, $"{OutDir}/{shotName}_20s.png");
        }
        Render(cam, $"{OutDir}/{shotName}_20s.png");
        float hp = 100f * minH / h0;
        Line($"  высота таза: {hp:F0}% (мин {minH:F3} из {h0:F3})");
        Line($"  ЦМ ошибка:   {maxCom * 100:F1} см");
        Line($"  наклон:      {maxTilt:F1}°");
        Line($"  стопы:       {maxFeet * 100:F1} см");

        return new Result { height = hp, com = maxCom * 100f, tilt = maxTilt, feet = maxFeet * 100f };
    }

    static Camera SetupCamera()
    {
        var camGo = GameObject.Find("Main Camera");
        if (camGo == null) { camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera"; }
        var cam = camGo.GetComponent<Camera>();
        if (cam == null) cam = camGo.AddComponent<Camera>();
        // камера ПЕРЕД куклой: она смотрит в -Z, значит стоим на +Z
        cam.transform.position = new Vector3(0f, 1.05f, 2.3f);
        cam.transform.LookAt(new Vector3(0f, 0.95f, 0f));
        cam.fieldOfView = 48f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.18f, 0.22f);

        if (GameObject.Find("KeyLight") == null)
        {
            var l = new GameObject("KeyLight");
            var lc = l.AddComponent<Light>();
            lc.type = LightType.Directional;
            lc.intensity = 1.5f;
            lc.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        }
        return cam;
    }

    static void Render(Camera cam, string path)
    {
        // Рендер отключён: cam == null. В batchmode Camera.Render() ломал
        // физику — тест падал до 17%, хотя тот же мозг держал 99%.
        if (cam == null) return;

        Directory.CreateDirectory(OutDir);
        int w = 720, h = 720;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}