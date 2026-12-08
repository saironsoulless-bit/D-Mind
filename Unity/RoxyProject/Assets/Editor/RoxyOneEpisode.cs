using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ОДИН ЭПИЗОД В ЧИСТОМ ПРОЦЕССЕ — параметры из командной строки.
///
/// ЗАМЕР (diff_probe): в ОДНОМ процессе три прогона дали 2.2, 2.7, 4.4 с —
/// Unity накапливает состояние между OpenScene. А в ТРЁХ РАЗНЫХ процессах
/// результат ровно 2.03 с КАЖДЫЙ РАЗ. Детерминизм есть только в чистом
/// процессе.
///
/// Поэтому тюнер на 480 эпизодов в одном процессе ВРАЛ (9.7 с вместо 2.0).
/// Здесь — один эпизод на запуск Unity. Медленно, но ЧЕСТНО.
///
/// Запуск:
///   Unity -executeMethod RoxyOneEpisode.Run -roxyGain 0.10 -roxyCom 0.10
/// Результат пишется в C:/SAIRON/Roxy/Docs/one_episode.log
/// </summary>
public static class RoxyOneEpisode
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/one_episode.log";

    static readonly string[] AllJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
    };

    static readonly string[] LegJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot",
    };

    [MenuItem("Roxy/Один эпизод (аргументы)")]
    public static void Run()
    {
        var sb = new StringBuilder();

        // параметры из командной строки
        float gain = 0.10f, comZ = 0.10f;
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-roxyGain") float.TryParse(args[i + 1],
                NumberStyles.Float, CultureInfo.InvariantCulture, out gain);
            if (args[i] == "-roxyCom") float.TryParse(args[i + 1],
                NumberStyles.Float, CultureInfo.InvariantCulture, out comZ);
        }

        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait == null) { Write(sb, gain, comZ, -1f, 0f, 0f, 0f); return; }

        // ЧИСТЫЙ СТАРТ: сцена открывается ОДИН раз в этом процессе
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        for (int q = 0; q < 10; q++) Physics.Simulate(1f / 60f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var body = root.GetComponent<RoxyBalance>();
        var skin = root.GetComponent<RoxySkin>() ?? root.AddComponent<RoxySkin>();
        var cord = root.GetComponent<RoxySpinalCord>() ?? root.AddComponent<RoxySpinalCord>();

        rig.EnsureInit(); mus.EnsureInit(); body.EnsureInit();
        skin.rig = rig; skin.EnsureInit();
        cord.rig = rig; cord.muscles = mus; cord.body = body; cord.skin = skin;
        cord.motorJoints = AllJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();
        cord.clipCorrectionGain = gain;
        body.comTargetOffset = new Vector3(0f, 0f, comZ);

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Write(sb, gain, comZ, -1f, 0f, 0f, 0f);
            return;
        }

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);
        Vector3 start = rig.pelvis.position;

        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        float minFlZ = 999f, maxFlZ = -999f, minFrZ = 999f, maxFrZ = -999f;
        float minFlY = 999f, maxFlY = -999f, minFrY = 999f, maxFrY = -999f;
        float alive = 0f;
        bool fell = false;
        float phase = 0f;
        const float DT = 1f / 60f;

        cord.clipBaseAngle = new System.Collections.Generic.Dictionary<string, float>();
        cord.active = true;

        for (int i = 0; i < 900; i++)   // 15 секунд
        {
            phase += DT;
            float phi = Mathf.Repeat(phase / gait.Duration, 1f);
            gait.Sample(phi * gait.Duration, out var ang);
            if (ang != null)
            {
                for (int k = 0; k < LegJoints.Length; k++)
                {
                    int col = gait.IndexOf(LegJoints[k]);
                    if (col < 0 || col >= ang.Length) continue;
                    cord.clipBaseAngle[LegJoints[k]] = ang[col];
                }
            }

            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);

            float h = rig.pelvis.position.y;
            if (!fell && h < h0 * 0.70f) fell = true;
            if (!fell) alive = (i + 1) * DT;

            if (fl != null)
            {
                float z = fl.position.z - start.z;
                minFlZ = Mathf.Min(minFlZ, z); maxFlZ = Mathf.Max(maxFlZ, z);
                minFlY = Mathf.Min(minFlY, fl.position.y); maxFlY = Mathf.Max(maxFlY, fl.position.y);
            }
            if (fr != null)
            {
                float z = fr.position.z - start.z;
                minFrZ = Mathf.Min(minFrZ, z); maxFrZ = Mathf.Max(maxFrZ, z);
                minFrY = Mathf.Min(minFrY, fr.position.y); maxFrY = Mathf.Max(maxFrY, fr.position.y);
            }
        }

        float fwd = Vector3.Dot(rig.pelvis.position - start, Vector3.forward);
        float step = Mathf.Max(maxFlZ - minFlZ, maxFrZ - minFrZ) * 100f;
        float lift = Mathf.Max(maxFlY - minFlY, maxFrY - minFrY) * 100f;

        Write(sb, gain, comZ, alive, fwd, step, lift);
    }

    static void Write(StringBuilder sb, float gain, float comZ,
                      float alive, float fwd, float step, float lift)
    {
        var inv = CultureInfo.InvariantCulture;
        var line = string.Format(inv,
            "gain={0:F4};com={1:F4};alive={2:F2};fwd={3:F3};step={4:F1};lift={5:F1}",
            gain, comZ, alive, fwd, step, lift);
        sb.AppendLine(line);
        Debug.Log("[ONE] " + line);

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, sb.ToString());

        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}