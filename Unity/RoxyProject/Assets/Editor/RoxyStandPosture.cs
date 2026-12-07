using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЧТО ДЕЛАЕТ СЕТЬ, КОГДА ДЕРЖИТ 20 СЕКУНД.
///
/// ЗАМЕР: сеть держит стойку 20 с (высота 99%, ЦМ 2.7 см).
/// А клип и баланс падают за 0.4-1.5 с.
///
/// Значит сеть нашла КАКУЮ-ТО ПОЗУ, в которой устойчиво. Надо посмотреть,
/// что это за поза: углы всех 14 суставов и положение ЦМ.
///
/// Гипотеза: она НЕ держит ноги прямо, а ставит их широко и чуть согнув,
/// перенося вес через кости. Клип же требует узкой стойки и прямых ног —
/// и в этом положении равновесие невозможно.
/// </summary>
public static class RoxyStandPosture
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/stand_posture.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    static readonly string[] MotorJoints = {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest",
        "Left Shoulder", "Right Shoulder", "Neck", "Head",
        "Left Toe", "Right Toe",
    };

    [MenuItem("Roxy/Какая поза у стойки")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОЗА СТОЙКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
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
        cord.motorJoints = MotorJoints;
        cord.brainPath = "C:/SAIRON/Roxy/Brain/roxy_brain.json";
        cord.EnsureInit();
        cord.LoadBrain();

        if (cord.brain == null || cord.brain.nIn != cord.SensorCount)
        {
            Line($"размерность: мозг {(cord.brain != null ? cord.brain.nIn : -1)} vs {cord.SensorCount}");
            Finish(); return;
        }

        float h0 = RoxyEpisode.PrepareStance(rig, mus, body);

        // поза покоя
        var rest = new System.Collections.Generic.Dictionary<string, Quaternion>();
        foreach (var mn in MotorJoints)
        {
            var t = RoxyEpisode.Find(root, mn);
            if (t != null) rest[mn] = t.localRotation;
        }

        cord.active = true;
        const float DT = 1f / 60f;

        // 5 секунд
        for (int i = 0; i < 300; i++)
        {
            cord.Think(DT);
            Physics.Simulate(DT);
            Physics.SyncTransforms();
            body.Step(DT);
        }

        Line($"высота таза: {100f * rig.pelvis.position.y / h0:F0}% от стойки");
        Line($"ошибка ЦМ: {body.comError * 100:F1} см");
        Line("");

        Line("=== УГЛЫ СУСТАВОВ В УСТОЙЧИВОЙ ПОЗЕ ===");
        Line($"{"сустав",-14} | {"угол от покоя",13} | {"предел",12}");
        Line("---------------|---------------|------------");
        foreach (var mn in MotorJoints)
        {
            var t = RoxyEpisode.Find(root, mn);
            if (t == null || !rest.ContainsKey(mn)) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            Quaternion d = t.localRotation * Quaternion.Inverse(rest[mn]);
            Vector3 ax = j != null ? j.axis.normalized : Vector3.right;
            float a = 2f * Mathf.Atan2(
                Vector3.Dot(new Vector3(d.x, d.y, d.z), ax), d.w) * Mathf.Rad2Deg;
            if (a > 180f) a -= 360f;
            string lim = j != null ? $"{j.lowAngularXLimit.limit:F0}..{j.highAngularXLimit.limit:F0}" : "-";
            Line($"{mn,-14} | {a,13:F1} | {lim,12}");
        }

        Line("");
        Line("=== ГЕОМЕТРИЯ СТОЙКИ ===");
        var fl = RoxyEpisode.Find(root, "Left Foot");
        var fr = RoxyEpisode.Find(root, "Right Foot");
        var hips = rig.pelvis;
        if (fl != null && fr != null && hips != null)
        {
            float width = Vector3.Distance(fl.position, fr.position);
            Line($"  ширина между стопами: {width * 100:F1} см");
            Line($"  стопа Л: ({fl.position.x:F3}, {fl.position.y:F3}, {fl.position.z:F3})");
            Line($"  стопа П: ({fr.position.x:F3}, {fr.position.y:F3}, {fr.position.z:F3})");
            Line($"  таз:     ({hips.position.x:F3}, {hips.position.y:F3}, {hips.position.z:F3})");
            Line("");
            Line($"  ЦМ над опорой: x={body.com.x:F3}, опора x={(fl.position.x + fr.position.x) * 0.5f:F3}");
        }

        Line("");
        Line("=== СРАВНЕНИЕ С КЛИПОМ ===");
        var gait = RoxyGait.Load("C:/SAIRON/Roxy/Motion/H_Walking.csv");
        if (gait != null)
        {
            Line($"  в клипе ноги: ширина определяется положением стоп");
            Line($"  у стойки:     {Vector3.Distance(fl.position, fr.position) * 100:F1} см");
            Line("");
            Line("Если стойка ШИРЕ клипа — значит клип требует узкой стойки,");
            Line("в которой она не может удержать равновесие.");
        }

        Finish();
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}