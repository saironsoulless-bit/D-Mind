using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА: НЕ АРТЕФАКТ ЛИ ФИТНЕС 0.997.
///
/// Обучение дало 0.997 с первого поколения — все компоненты идеальны.
/// Это подозрительно: либо детерминизм вылечил всё, либо поза покоя
/// «залипла» и кукла просто стоит в захваченной позе без реальной работы.
///
/// Проверяем:
///   1. реально ли сеть что-то делает (меняются ли выходы)
///   2. падает ли она БЕЗ сети (контроль)
///   3. стоит ли она, если подтолкнуть
///   4. какие силы реально подаются
/// </summary>
public static class RoxyFitnessVerify
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/fitness_verify.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
    };

    [MenuItem("Roxy/Проверка фитнеса")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПРОВЕРКА ФИТНЕСА  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        var brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        Line($"мозг: {(File.Exists(brainPath) ? "есть" : "НЕТ")}");

        // --- 1. С СЕТЬЮ ---
        Line("");
        Line("=== 1. С НЕЙРОСЕТЬЮ (10 с) ===");
        RunTrial(true, 0f);

        // --- 2. БЕЗ СЕТИ (контроль) ---
        Line("");
        Line("=== 2. БЕЗ СЕТИ (контроль, должна упасть) ===");
        RunTrial(false, 0f);

        // --- 3. С СЕТЬЮ + ТОЛЧОК ---
        Line("");
        Line("=== 3. С СЕТЬЮ + ТОЛЧОК 200 Н вбок ===");
        RunTrial(true, 200f);

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void RunTrial(bool useBrain, float pushForce)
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
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();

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

        cord.active = useBrain;

        var hips = rig.pelvis;
        float h0 = hips.position.y;
        float minH = h0;
        float maxCom = 0f, maxTilt = 0f;

        // статистика по выходам сети
        float outMin = 999f, outMax = -999f;
        float forceSum = 0f; int forceN = 0;

        for (int i = 0; i < 600; i++)
        {
            if (pushForce > 0f && i == 180)
            {
                var chest = Find(root, "Chest");
                if (chest != null)
                {
                    var rb = chest.GetComponent<Rigidbody>();
                    if (rb != null) rb.AddForce(Vector3.right * pushForce, ForceMode.Force);
                }
            }

            cord.Think(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            body.Step(1f / 60f);

            minH = Mathf.Min(minH, hips.position.y);
            maxCom = Mathf.Max(maxCom, body.comError);
            maxTilt = Mathf.Max(maxTilt, Mathf.Abs(body.tiltFwdDeg) + Mathf.Abs(body.tiltSideDeg));

            if (useBrain && cord.lastMotor != null)
            {
                foreach (var v in cord.lastMotor)
                {
                    outMin = Mathf.Min(outMin, v);
                    outMax = Mathf.Max(outMax, v);
                }
                // сумма реальных сил приводов
                foreach (var m in mus.All)
                {
                    forceSum += m.joint.slerpDrive.maximumForce;
                    forceN++;
                }
            }
        }

        float hPct = 100f * minH / h0;
        Line($"  высота: {hPct:F0}%   ЦМ макс: {maxCom * 100:F1} см   наклон макс: {maxTilt:F1}°");
        if (useBrain)
        {
            Line($"  выходы сети: от {outMin:F2} до {outMax:F2} (диапазон {outMax - outMin:F2})");
            Line($"  средняя сила привода: {(forceN > 0 ? forceSum / forceN : 0f):F0} Н·м");
        }
        Line($"  ВЕРДИКТ: {(hPct > 85f ? "СТОИТ" : "УПАЛА")}");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}