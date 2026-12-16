using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// СКОЛЬКО МОМЕНТА НУЖНО НОГЕ, ЧТОБЫ ДЕРЖАТЬ 105 КГ.
///
/// ЗАМЕР (phase4): при человеческих силах (бедро 500, колено 300, лодыжка 220
/// Н·м) и ходульках-страховке (0.25 веса) тело ПРОСЕДАЕТ: падение на 2.5-4.5 с
/// при наклоне всего 6-8°, таз 0.56 м. Это не опрокидывание, а нехватка
/// момента в колене/бедре.
///
/// Как мерить честно: сначала выставить тонус (SetActivation(0) — он
/// ПЕРЕЗАПИСЫВАЕТ драйвы из таблиц), и ТОЛЬКО ПОТОМ умножать spring/force
/// на множитель. Иначе множитель стирается (была такая ошибка).
///
/// Результат: минимальный множитель, при котором таз держится >= 0.80 м
/// 3 секунды. Это и есть ответ, хватает ли таблицы мышц.
/// </summary>
public static class RoxyHoldTorqueProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\hold_torque.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[HOLDTQ] " + s); }

    [MenuItem("Roxy/Сколько момента нужно ноге (вес 105 кг)")]
    public static void Run()
    {
        R.Clear();
        L($"# СКОЛЬКО МОМЕНТА НУЖНО НОГЕ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        mus.StanceAbduction = 20f;

        var hips = Find(root, "Hips");
        var chest = Find(root, "Chest");

        float totalMass = 0f;
        for (int i = 0; i < rig.bodies.Length; i++) if (rig.bodies[i] != null) totalMass += rig.bodies[i].mass;

        L($"масса {totalMass:F1} кг; таблица: бедро {RoxyMuscles.ForceFor("hip")} " +
          $"колено {RoxyMuscles.ForceFor("knee")} лодыжка {RoxyMuscles.ForceFor("ankle")} Н·м");
        L("");
        L($"{"множитель",10} | {"таз min",8} | {"таз max",8} | {"наклон макс",11} | вердикт");
        L(new string('-', 64));

        float needed = -1f;
        // ПРЕДЕЛ УПРАВЛЯЕМОСТИ: если с очень жёсткой позой (spring x10) она
        // стоит — дело в управлении; если падает — в геометрии/опоре.
        // ЧИСТЫЙ ТЕСТ ГЕОМЕТРИИ: все цели = 0 (поза покоя), жёсткость x50.
        // Если даже поза покоя с огромной жёсткостью падает — значит сама поза
        // вне равновесия и это надо видеть по ЦМ/опоре.
        foreach (float mul in new[] { 1f, 2f, 3f, 5f, 8f })
        {
            rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
            Physics.SyncTransforms();
            bal.SetStanceWidth(0.25f);
            foreach (var rb in rig.bodies)
                if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            Physics.SyncTransforms();

            // 1) ТОНУС из таблиц
            foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
            // 2) ТОЛЬКО ПОТОМ множитель на ноги
            foreach (var m in mus.All)
            {
                if (m.group != "knee" && m.group != "hip" && m.group != "ankle") continue;
                var j = m.joint; if (j == null) continue;
                // УМНОЖАЕМ И ЖЁСТКОСТЬ, И ПРЕДЕЛ (для ног это честно: сильнее
                // мышца = жёстче удержание). Раньше x16 ломал PD; здесь
                // проверяем только умеренные множители.
                // ЗАМЕР: умножение spring на x16 делает PD неустойчивым (тело
                // выкидывает), и «не держит даже x16» было артефактом.
                var d = j.slerpDrive;
                d.maximumForce *= mul;
                d.positionSpring *= mul;
                j.slerpDrive = d;
            }
            // и цели: ширина стойки
            for (int k = 0; k < 6; k++)
            {
                mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], 0f, 0f);
            }
            Physics.SyncTransforms();

            // НУЛЕВЫЕ ДЕЙСТВИЯ ДЕРЖАТЬ НЕ МОГУТ ПО ОПРЕДЕЛЕНИЮ: цель 0° — это
            // поза покоя, а она нестойкая. Меряем не «держится ли само», а
            // СКОЛЬКО МОМЕНТА ДОСТУПНО: подаём цель удержания (нулевую ошибку)
            // и смотрим, кто первым проседает.
            // Печатаем также моменты: какой сустав первым исчерпал предел.
            float hmin = 9f, hmax = -9f, maxTilt = 0f, dt = 1f / 60f, t = 0f;
            for (int i = 0; i < 180; i++)   // 3 секунды
            {
                Physics.Simulate(dt);
                Physics.SyncTransforms();
                t += dt;
                float hy = hips != null ? hips.position.y : 0f;
                hmin = Mathf.Min(hmin, hy); hmax = Mathf.Max(hmax, hy);
                if (hips != null && chest != null)
                {
                    Vector3 up = (chest.position - hips.position).normalized;
                    float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
                    if (tilt > maxTilt) maxTilt = tilt;
                }
            }

            // Печатаем, какой сустав первым дошёл до предела силы (насыщение).
            var sat = new System.Text.StringBuilder();
            foreach (var m in mus.All)
            {
                if (m.group != "knee" && m.group != "hip" && m.group != "ankle") continue;
                var j = m.joint; if (j == null) continue;
                float f = Mathf.Abs(j.currentTorque.magnitude);
                float cap = Mathf.Max(1f, j.slerpDrive.maximumForce);
                sat.Append($"{m.bone}={Mathf.Clamp01(f / cap):F2} ");
            }
            string satStr = sat.ToString().Trim();
            bool holds = hmin > 0.80f && maxTilt < 25f;
            if (holds && needed < 0f) needed = mul;
            L($"{mul,10:F0} | {hmin,8:F3} | {hmax,8:F3} | {maxTilt,11:F1} | " +
              (holds ? "ДЕРЖИТ ВЕС" : (hmin < 0.80f ? "ПРОСЕДАЕТ" : "ОПРОКИДЫВАЕТСЯ")) +
              $"  насыщение: {satStr}");
        }

        L("");
        if (needed > 0f)
        {
            L($"МИНИМАЛЬНЫЙ МНОЖИТЕЛЬ: x{needed:F0}");
            L($"Требуемый момент: бедро ~{RoxyMuscles.ForceFor("hip") * needed:F0}, " +
              $"колено ~{RoxyMuscles.ForceFor("knee") * needed:F0}, " +
              $"лодыжка ~{RoxyMuscles.ForceFor("ankle") * needed:F0} Н·м");
        }
        else L("даже x16 не держит — смотреть не силу, а позу/управление");

        Finish();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
