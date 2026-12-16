using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО РЕАЛЬНО ДЕЛАЮТ МЫШЦЫ ПРИ СТОЙКЕ.
///
/// Заказчик: «она научилась напрягать ВСЕ мышцы и думает, что получится.
/// Я не увидел работы голеней, коленей, бёдер, спины».
///
/// Это проверяемая гипотеза. Биомеханика человека (источники):
///   • в спокойной стойке работают почти ТОЛЬКО голеностопы — камбаловидная
///     мышца (soleus) держит наклон тела вперёд-назад;
///   • колени выпрямлены, но не заблокированы — квадрицепс почти молчит;
///   • бёдра работают только на боковой наклон (отводящие), причём
///     «разгружая» одну ногу и нагружая другую (hip load/unload);
///   • спина и руки практически не участвуют.
///
/// Значит правильная стойка — это НЕ равномерное напряжение, а
/// асимметрия: голеностопы работают, остальное почти нет.
///
/// Меряем по каждому суставу: угол, активацию, момент.
/// </summary>
public static class RoxyMuscleAudit
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/muscle_audit.log";
    const string BrainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Аудит работы мышц")]
    public static void Run()
    {
        R.Clear();
        Line($"# АУДИТ РАБОТЫ МЫШЦ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");
        Line("Биомеханика человека в спокойной стойке:");
        Line("  голеностоп (камбаловидная) — ОСНОВНАЯ работа, ловит наклон вперёд-назад");
        Line("  колено — выпрямлено, квадрицепс почти молчит");
        Line("  бедро — отводящие для бокового наклона, попеременно");
        Line("  спина/руки — практически не участвуют");
        Line("");

        var res = RunStand();

        Line("=== ЧТО ДЕЛАЛА СЕТЬ (среднее за 20 с) ===");
        Line($"{"сустав",-14} | {"угол°",8} | {"±разброс",9} | {"актив%",8} | {"момент",8} | вердикт");
        Line("---------------|----------|-----------|---------|----------|--------");

        foreach (var kv in res.OrderByDescending(k => k.Value.active))
        {
            var (ang, sd, act, torque) = kv.Value;
            string v;
            if (kv.Key.Contains("Foot"))
                v = act > 20f ? "работает (нужно)" : "МОЛЧИТ (должен работать)";
            else if (kv.Key.Contains("Knee"))
                v = act < 30f ? "молчит (норма)" : "ЗАЖАТ (должен молчать)";
            else if (kv.Key == "Left leg" || kv.Key == "Right leg")
                v = act < 35f ? "норма" : "ЗАЖАТО (нужно меньше)";
            else
                v = act < 25f ? "норма" : "ЗАЖАТО (должно молчать)";

            Line($"{kv.Key,-14} | {ang,8:F1} | {sd,9:F2} | {act,8:F0} | {torque,8:F0} | {v}");
        }

        float feetAct = res.Where(k => k.Key.Contains("Foot")).Average(k => k.Value.active);
        float kneeAct = res.Where(k => k.Key.Contains("Knee")).Average(k => k.Value.active);
        float torsoAct = res.Where(k => k.Key == "Spine" || k.Key == "Chest").Average(k => k.Value.active);
        float hipAct = res.Where(k => k.Key.Contains("leg")).Average(k => k.Value.active);

        Line("");
        Line("=== СВОДКА ===");
        Line($"  голеностопы: {feetAct:F0}%  (должны быть главными)");
        Line($"  колени:      {kneeAct:F0}%  (должны почти молчать)");
        Line($"  бёдра:       {hipAct:F0}%");
        Line($"  корпус:      {torsoAct:F0}%  (должен молчать)");
        Line("");
        bool balanced = feetAct > kneeAct * 1.5f && feetAct > torsoAct;
        Line(balanced
            ? "РАСПРЕДЕЛЕНИЕ ПОХОЖЕ НА ЧЕЛОВЕЧЕСКОЕ: голеностоп ведёт"
            : "СЕТЬ ЖМЁТ ВСЁ РАВНОМЕРНО — не человеческий паттерн");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Dictionary<string, (float ang, float sd, float active, float torque)> RunStand()
    {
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
        cord.LoadBrain();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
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
        cord.active = true;

        var acc = new Dictionary<string, (float sumAng, float sumAct, float sumTorque, int n,
                                          float minA, float maxA)>();
        foreach (var nm in MotorJoints)
            acc[nm] = (0f, 0f, 0f, 0, 999f, -999f);

        float hipsMin = rig.pelvis.position.y;
        float hips0 = hipsMin;

        for (int i = 0; i < 1200; i++)
        {
            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);
            hipsMin = Mathf.Min(hipsMin, rig.pelvis.position.y);

            if (i < 30) continue;   // пропустить первые полсекунды

            foreach (var m in mus.All)
            {
                if (!acc.ContainsKey(m.bone)) continue;
                var j = m.joint;
                if (j == null) continue;

                // угол от позы покоя
                float ang = Quaternion.Angle(j.transform.localRotation, Quaternion.identity);
                // активация = доля от максимальной силы этой группы
                float act = m.joint.slerpDrive.maximumForce /
                            Mathf.Max(1f, RoxyMuscles.ForceFor(m.group)) * 100f;
                float torque = m.joint.slerpDrive.maximumForce;

                var cur = acc[m.bone];
                acc[m.bone] = (cur.sumAng + ang, cur.sumAct + act, cur.sumTorque + torque, cur.n + 1,
                               Mathf.Min(cur.minA, ang), Mathf.Max(cur.maxA, ang));
            }
        }

        Line($"высота таза за 20 с: {100f * hipsMin / hips0:F0}%");
        Line("");

        var outp = new Dictionary<string, (float, float, float, float)>();
        foreach (var kv in acc)
        {
            var v = kv.Value;
            if (v.n == 0) continue;
            outp[kv.Key] = (v.sumAng / v.n, v.maxA - v.minA, v.sumAct / v.n, v.sumTorque / v.n);
        }
        return outp;
    }
}