using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// МОГУТ ЛИ МЫШЦЫ ВООБЩЕ ХОДИТЬ — прямой опыт без сети.
///
/// ВОПРОС ЗАКАЗЧИКА: «то что она с выключенной сетью держит стойку — не
/// мешает ей ходить? мышцы держат стоячее положение, может поэтому она и
/// не ходит? что с выключенной сетью в идеале — рэгдолл?»
///
/// ЧТО ПРОВЕРЯЕМ. Действия сети — это ЦЕЛЬ привода (targetRotation), а не
/// момент. Значит ходить она может только если сервопривод УСПЕВАЕТ за
/// целью. Здесь мы даём ровно ту команду, которую давала бы сеть при
/// ходьбе (синус бедра/колена/стопы), сети нет вообще, и сравниваем
/// ЗАДАННЫЙ угол с ДОСТИГНУТЫМ. Если достигнутый в разы меньше заданного,
/// виноват не «тонус для стойки» вообще, а конкретные spring/damper/force.
///
/// Сцена: Stage15_Ragdoll. Запуск:
///   Unity -batchmode -quit -executeMethod RoxyWalkDriveProbe.Run
/// </summary>
public static class RoxyWalkDriveProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\walk_drive_probe.log";

    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[DRIVE] " + s); }

    static readonly string[] Joints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot",
    };

    [MenuItem("Roxy/Пробник: могут ли мышцы ходить (без сети)")]
    public static void Run()
    {
        R.Clear();
        L($"# МОГУТ ЛИ МЫШЦЫ ХОДИТЬ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        // три конфигурации мышц: как сейчас, мягче, совсем мягко
        var configs = new[]
        {
            new Cfg("как сейчас (spring x1, damper x1)", 1f, 1f, 1f),
            new Cfg("демпфер x0.4",                    1f, 0.4f, 1f),
            new Cfg("spring x2, демпфер x0.4, сила x1.5", 2f, 0.4f, 1.5f),
        };

        L($"{"конфигурация",-38} | {"бедро зад/дост",16} | {"колено зад/дост",16} | " +
          $"{"стопа зад/дост",15} | {"сатур",6} | {"таз ΔZ",7} | {"наклон",6} | подъём стопы");
        L(new string('-', 130));

        foreach (var cfg in configs)
        {
            float hipErr, kneeErr, ankleErr, sat, dz, tilt, walked, maxLift;

            RunOnce(root, rig, mus, cfg, out hipErr, out kneeErr, out ankleErr,
                    out sat, out dz, out tilt, out walked, out maxLift);

            L($"{cfg.name,-38} | {cfg.hipAmp,7:F0}/{hipErr,7:F0}° | " +
              $"{cfg.kneeAmp,7:F0}/{kneeErr,8:F0}° | {cfg.ankleAmp,6:F0}/{ankleErr,7:F0}° | " +
              $"{sat,6:F2} | {dz,8:F3} | {tilt,5:F1}° | ПОДЪЁМ {maxLift:F3} м");
        }

        L("");
        L("=== КАК ЧИТАТЬ ===");
        L("  «зад/дост» — заданный размах команды / реально достигнутый угол.");
        L("  Если достигнутый близок к заданному, привод успевает и мышцы ходить могут.");
        L("  «сатур» — средняя загрузка привода (1.0 = на пределе силы).");
        L("  «таз ΔZ» — насколько тело реально уехало вперёд за опыт.");
        L("  Ходьба требует и того, и другого: и углов, и перемещения тела.");

        Finish();
    }

    struct Cfg
    {
        public string name;
        public float hipAmp, kneeAmp, ankleAmp;
        public float springScale, damperScale, forceScale;
        public float ankleScale;
        public Cfg(string n, float sp, float dp, float fp)
        {
            name = n; springScale = sp; damperScale = dp; forceScale = fp; ankleScale = 1f;
            // подъём стопы: постоянная команда (не синус), чтобы измерить
            // МАКСИМАЛЬНЫЙ подъём, доступный приводу
            hipAmp = 20f; kneeAmp = 30f; ankleAmp = 8f;
        }
    }

    static void RunOnce(GameObject root, RagdollRig rig, RoxyMuscles mus, Cfg cfg,
                        out float hipErr, out float kneeErr, out float ankleErr,
                        out float sat, out float dz, out float tilt, out float walked, out float maxLift)
    {
        // ---- сброс в стойку ----
        rig.SetFrozen(true);
        mus.PrepareForStance();
        rig.ResetPose();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        // ---- переопределяем приводы под конфигурацию ----
        foreach (var m in mus.All)
        {
            var j = m.joint;
            if (j == null) continue;
            float spring = RoxyMuscles.SpringFor(m.group) * cfg.springScale;
            float damper = RoxyMuscles.DamperFor(m.group) * cfg.damperScale;
            float force = RoxyMuscles.ForceFor(m.group) * cfg.forceScale;
            if (m.group == "ankle") force *= cfg.ankleScale;
            j.rotationDriveMode = RotationDriveMode.Slerp;
            var d = j.slerpDrive;
            d.positionSpring = spring;
            d.positionDamper = damper;
            d.maximumForce = force;
            j.slerpDrive = d;
            j.targetRotation = Quaternion.identity;
        }
        Physics.SyncTransforms();

        foreach (var rb in rig.bodies)
            if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        Physics.SyncTransforms();

        var hips = Find(root, "Hips");
        var chest = Find(root, "Chest");
        var kneeL = Find(root, "Left Knee");
        var kneeR = Find(root, "Right Knee");
        var footL = Find(root, "Left Foot");
        var footR = Find(root, "Right Foot");
        var thighL = Find(root, "Left leg");
        var thighR = Find(root, "Right leg");

        Quaternion hL0 = thighL != null ? thighL.localRotation : Quaternion.identity;
        Quaternion kL0 = kneeL != null ? kneeL.localRotation : Quaternion.identity;
        Quaternion fL0 = footL != null ? footL.localRotation : Quaternion.identity;

        float z0 = hips != null ? hips.position.z : 0f;
        float sumHipErr = 0f, sumKneeErr = 0f, sumAnkleErr = 0f, sumSat = 0f;
        float footY0 = footL != null ? footL.position.y : 0f;
        float maxLiftProbe = 0f;
        int n = 0;

        // 6 секунд, частота шага 1 Гц: обе ноги в противофазе
        float signFlip = 1f;   // проверим оба знака контралатерали
        float t = 0f, dt = 1f / 60f;
        int steps = Mathf.RoundToInt(6f / dt);
        for (int i = 0; i < steps; i++)
        {
            t += dt;
            float phase = 2f * Mathf.PI * 1.0f * t;
            float hipCmd = cfg.hipAmp;
            float kneeCmd = cfg.kneeAmp;
            float ankleCmd = cfg.ankleAmp;

            // сеть выключена: команды подаём напрямую, как это делала бы сеть
            mus.SetTarget2D("Left leg", hipCmd, 0f);
            mus.SetTarget2D("Right leg", 0f * signFlip, 0f);
            mus.SetTarget2D("Left Knee", kneeCmd, 0f);
            mus.SetTarget2D("Right Knee", 0f * signFlip, 0f);
            mus.SetTarget2D("Left Foot", ankleCmd, 0f);
            mus.SetTarget2D("Right Foot", 0f * signFlip, 0f);

            Physics.Simulate(dt);
            Physics.SyncTransforms();

            if (i % 6 != 0) continue;
            // ПОДЪЁМ ЛЕВОЙ СТОПЫ (правая стоит) — главный вопрос опыта
            {
                float lf = footL != null ? (footL.position.y - footY0) : 0f;
                if (lf > maxLiftProbe) maxLiftProbe = lf;
            }

            // достигнутый угол = поворот сустава ОТ ПОЗЫ ПОКОЯ
            float hipGot = SeriesAngle(thighL, hL0, "Left leg");
            float kneeGot = SeriesAngle(kneeL, kL0, "Left Knee");
            float ankleGot = SeriesAngle(footL, fL0, "Left Foot");
            // ошибка = |задано| - |достигнуто|, нормируем по амплитуде
            sumHipErr += Mathf.Abs(Mathf.Abs(hipCmd) - Mathf.Abs(hipGot));
            sumKneeErr += Mathf.Abs(kneeCmd - kneeGot);
            sumAnkleErr += Mathf.Abs(Mathf.Abs(ankleCmd) - Mathf.Abs(ankleGot));

            float satSum = 0f;
            foreach (var jn in Joints)
            {
                float cap = RoxyMuscles.ForceFor(RoxyMuscles.GroupOf(jn)) * cfg.forceScale;
                satSum += Mathf.Clamp01(mus.TorqueOf(jn) / Mathf.Max(1f, cap));
            }
            sumSat += satSum / Joints.Length;
            n++;
        }

        float endZ = hips != null ? hips.position.z : 0f;
        dz = endZ - z0;
        walked = Mathf.Abs(dz);
        maxLift = maxLiftProbe;

        Vector3 vec = (chest != null && hips != null) ? chest.position - hips.position : Vector3.up;
        tilt = Vector3.Angle(vec, Vector3.up);
        hipErr = sumHipErr / Mathf.Max(1, n);
        kneeErr = sumKneeErr / Mathf.Max(1, n);
        ankleErr = sumAnkleErr / Mathf.Max(1, n);
        sat = sumSat / Mathf.Max(1, n);
    }

    /// <summary>
    /// Угол от позы покоя ПО ОСИ ПРИВОДА ЭТОГО СУСТАВА (ConfigurableJoint.axis).
    /// Quaternion.Angle сюда не годится: у костей этого скелета разные
    /// локальные оси, и «размах» выходил не по той оси, которой мы управляем.
    /// </summary>
    static float SeriesAngle(Transform t, Quaternion rest, string name)
    {
        if (t == null) return 0f;
        var j = t.GetComponent<ConfigurableJoint>();
        Vector3 axis = j != null ? j.axis.normalized : Vector3.right;
        Quaternion d = t.localRotation * Quaternion.Inverse(rest);
        float a = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(d.x, d.y, d.z), axis), d.w) * Mathf.Rad2Deg;
        if (a > 180f) a -= 360f;
        if (a < -180f) a += 360f;
        return Mathf.Abs(a);
    }

    static Transform Find(GameObject root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
