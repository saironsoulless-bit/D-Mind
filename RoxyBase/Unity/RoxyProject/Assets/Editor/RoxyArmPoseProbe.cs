using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОДБОР ПОЗЫ РУК: при каком угле рука не съезжает в бедро.
///
/// Замер (arm_hip): при drop=72° зазор падал 21 -> 1.7 см за 1.5 с.
/// Гравитация доворачивает руку к вертикали, и кисть идёт к бедру.
///
/// Проверяем: угол опускания × жёсткость плеча → зазор через 3 секунды.
/// </summary>
public static class RoxyArmPoseProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/arm_pose.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Поза рук")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОЗА РУК  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("drop | abduct | spring | зазор 0с | зазор 1с | зазор 3с | мин зазор | проникн");

        foreach (float drop in new[] { 75f, 80f, 85f })
            foreach (float abd in new[] { 12f, 18f, 25f })
                foreach (float sp in new[] { 250f, 800f, 2000f })
                    RunOne(drop, abd, sp);

        Physics.simulationMode = SimulationMode.FixedUpdate;
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static void RunOne(float drop, float abduct, float shoulderSpring)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        var lh = Find(root, "Left Hand");
        var rh = Find(root, "Right Hand");
        var ll = Find(root, "Left leg");
        var rl = Find(root, "Right leg");

        // поставить руки в нужную позу от T-позы
        var la = Find(root, "Left Arm");
        var ra = Find(root, "Right Arm");
        var le = Find(root, "Left Elbow");
        var re = Find(root, "Right Elbow");

        // вернуть в T-позу (руки в стороны) и опустить
        la.rotation = Quaternion.AngleAxis(drop, Vector3.forward) * la.rotation;
        ra.rotation = Quaternion.AngleAxis(-drop, Vector3.forward) * ra.rotation;
        if (Mathf.Abs(abduct) > 0.1f)
        {
            la.rotation = Quaternion.AngleAxis(-abduct, Vector3.forward) * la.rotation;
            ra.rotation = Quaternion.AngleAxis(abduct, Vector3.forward) * ra.rotation;
        }
        le.rotation = Quaternion.AngleAxis(6f, Vector3.up) * le.rotation;
        re.rotation = Quaternion.AngleAxis(-6f, Vector3.up) * re.rotation;
        Physics.SyncTransforms();

        // жёсткость плеча
        foreach (var m in mus.All)
        {
            if (m.group != "shoulder") continue;
            var j = m.joint;
            var d = j.slerpDrive;
            d.positionSpring = shoulderSpring;
            d.positionDamper = 45f;
            d.maximumForce = 40f;
            j.slerpDrive = d;
            j.targetRotation = Quaternion.identity;
        }

        float G(Transform h, Transform leg)
        {
            Vector3 a = h.position; a.y = 0f;
            Vector3 b = leg.position; b.y = 0f;
            return Vector3.Distance(a, b) * 100f;
        }

        float g0 = Mathf.Min(G(lh, ll), G(rh, rl));
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        float g1 = 0f, g3 = 0f, gmin = 999f, worstPen = 0f;
        for (int i = 0; i < 180; i++)
        {
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            float g = Mathf.Min(G(lh, ll), G(rh, rl));
            if (i == 60) g1 = g;
            if (i == 179) g3 = g;
            gmin = Mathf.Min(gmin, g);

            // проникновение рука<->бедро
            foreach (var an in new[] { "Left Arm", "Left Elbow", "Left Hand",
                                        "Right Arm", "Right Elbow", "Right Hand" })
            {
                var at = Find(root, an);
                if (at == null) continue;
                foreach (var ac in at.GetComponents<Collider>())
                {
                    if (!ac.enabled) continue;
                    foreach (var ln in new[] { "Left leg", "Right leg", "Hips" })
                    {
                        var lt = Find(root, ln);
                        if (lt == null) continue;
                        foreach (var lc in lt.GetComponents<Collider>())
                        {
                            if (!lc.enabled) continue;
                            if (Physics.ComputePenetration(ac, ac.transform.position, ac.transform.rotation,
                                                           lc, lc.transform.position, lc.transform.rotation,
                                                           out _, out float p) && p > worstPen)
                                worstPen = p;
                        }
                    }
                }
            }
        }

        string pen = worstPen > 0.005f ? $"{worstPen * 100:F1} см" : "-";
        Line($"{drop,4:F0} | {abduct,6:F0} | {shoulderSpring,6:F0} | {g0,8:F1} | {g1,8:F1} | " +
             $"{g3,8:F1} | {gmin,8:F1} | {pen}");
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}