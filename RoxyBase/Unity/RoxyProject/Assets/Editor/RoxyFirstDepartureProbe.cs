using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// КТО ИМЕННО ПЕРВЫМ ВЫХОДИТ ИЗ РАВНОВЕСИЯ.
///
/// ЗАМЕР: после всех фиксов (коллизия, ширина, тонус, оси) и при
/// референсной человеческой позе стойка с нулевыми действиями падает за
/// 1.5 с при наклоне 6-8° и тазе 0.56 — то есть ПРОСЕДАЕТ, а в раунде 6
/// показано, что сила тут не при чём (x16 не помогает, колени насыщены 5%).
/// Пока непонятно, КАКОЙ СУСТАВ первым уходит из позы — колено, бедро,
/// лодыжка или таз.
///
/// Здесь: держим референсную позу тонусом и печатаем через 0.15 с фактические
/// углы каждого управляемого сустава против цели (0 = совпало) и высоту таза.
/// Видно, что «сдаётся» первым — это и есть место, где решение неверное.
/// </summary>
public static class RoxyFirstDepartureProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\first_departure.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[FIRST] " + s); }

    static readonly string[] Joints =
    {
        "Left leg", "Right leg", "Left Knee", "Right Knee",
        "Left Foot", "Right Foot", "Spine", "Chest", "Neck", "Head",
    };

    [MenuItem("Roxy/Кто первым уходит из позы стойки")]
    public static void Run()
    {
        R.Clear();
        L($"# КТО ПЕРВЫМ УХОДИТ ИЗ ПОЗЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        foreach (var jn in AllJoints) mus.SetActivation(jn, 0f);
        ApplyRef(mus);

        var hips = Find(root, "Hips");
        float y0 = hips != null ? hips.position.y : 0f;

        L($"{"t",5} | {"таз",6} | " + string.Join(" | ", Array.ConvertAll(Joints, j => j.Length > 9 ? j.Substring(0, 9) : j)));
        L(new string('-', 130));

        for (int i = 0; i <= 300; i++)
        {
            if (i % 9 == 0)
            {
                var parts = new StringBuilder();
                foreach (var jn in Joints)
                {
                    var tr = Find(root, jn);
                    float deg = 0f;
                    if (tr != null)
                    {
                        var j = tr.GetComponent<ConfigurableJoint>();
                        if (j != null)
                        {
                            // угол от ЦЕЛИ (targetRotation), а не от identity
                            Quaternion tgt = j.targetRotation;
                            Quaternion cur = tr.localRotation;
                            // в локальных координатах ребёнка: цель задаётся относительно позы покоя
                            Quaternion d = tgt * Quaternion.Inverse(cur); // приблизительно
                            deg = Quaternion.Angle(tgt, cur);
                        }
                    }
                    parts.Append($"{deg,6:F1}");
                }
                L($"{i * 1f / 60f,5:F1} | {(hips != null ? hips.position.y - y0 : 0f),6:F3} | {parts}");
            }

            ApplyRef(mus);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
        }

        L("");
        L("Столбец — угол между текущей позой сустава и его целью, градусы.");
        L("Кто растёт первым / быстрее всех — тот и «сдаётся» первым.");

        Finish();
    }

    static void ApplyRef(RoxyMuscles mus)
    {
        for (int k = 0; k < 6; k++)
        {
            float side = k == 0 ? mus.StanceAbduction : (k == 1 ? -mus.StanceAbduction : 0f);
            float fwd = 0f;
            if (k == 0 || k == 1) fwd = 6f;
            if (k == 2 || k == 3) fwd = 8f;
            if (k == 4 || k == 5) fwd = 12f;
            mus.SetTarget2D(RoxyStanceAgent.LegJoints[k], fwd, side);
        }
        foreach (var v in new[] { "Spine", "Chest", "Neck", "Head" })
            mus.SetTarget2D(v, 0f, 0f);
    }

    static readonly string[] AllJoints = RoxyStanceAgent.AllJoints;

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