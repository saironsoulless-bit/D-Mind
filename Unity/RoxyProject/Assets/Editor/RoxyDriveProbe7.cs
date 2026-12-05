using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ДИАГНОСТИКА 7: почему в полной сцене не держится.
/// Проверяет: сила приводов, роль каждой группы мышц, стартовое положение ЦМ.
/// </summary>
public static class RoxyDriveProbe7
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe7.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 7")]
    public static void Run()
    {
        R.Clear();
        Line($"# ДИАГНОСТИКА 7  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        Line($"шарниров: {root.GetComponentsInChildren<ConfigurableJoint>(true).Length}");
        Line($"приводов: {mus.Count}");

        // ---------- A. стартовое положение ЦМ ----------
        Line("");
        Line("=== A. СТАРТОВОЕ ПОЛОЖЕНИЕ ===");
        rig.SetFrozen(true);
        Physics.SyncTransforms();
        bal.Step(1f / 60f);
        Line($"  ЦМ = ({bal.com.x:F3}, {bal.com.y:F3}, {bal.com.z:F3})");
        Line($"  опора = ({bal.supportCenter.x:F3}, {bal.supportCenter.y:F3}, {bal.supportCenter.z:F3})");
        Line($"  ошибка ЦМ = {bal.comError * 100:F2} см");
        var hips = Find(root, "Hips");
        Line($"  таз Y = {hips.position.y:F3}");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        Line($"  стопа L = ({lf.position.x:F3}, {lf.position.y:F3}, {lf.position.z:F3})");
        Line($"  стопа R = ({rf.position.x:F3}, {rf.position.y:F3}, {rf.position.z:F3})");

        // ---------- B. нарастающая сила ----------
        Line("");
        Line("=== B. НАРАСТАЮЩАЯ СИЛА ПРИВОДОВ (10 с) ===");
        foreach (float mult in new[] { 1f, 10f, 100f })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            // умножить силу
            foreach (var m in mus.All)
            {
                var d = m.joint.slerpDrive;
                d.positionSpring = m.spring * mult;
                d.positionDamper = m.damper * mult;
                d.maximumForce = m.maxForce * mult;
                m.joint.slerpDrive = d;
            }
            bal.enabledBalance = true;
            bal.weightLeft = 0.5f;
            Physics.SyncTransforms();
            float h0 = hips.position.y;
            float minH = h0;
            for (int i = 0; i < 600; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                minH = Mathf.Min(minH, hips.position.y);
            }
            Line($"  сила x{mult,5:F0}: таз {h0:F3} -> {hips.position.y:F3} (мин {minH:F3}), " +
                 $"осталось {100f * hips.position.y / h0:F0}%");
        }

        // ---------- C. по одной группе ----------
        Line("");
        Line("=== C. ВКЛАД ГРУПП (сила x1) ===");
        foreach (var only in new[] { "ankle", "knee", "hip", "ankle+knee+hip" })
        {
            rig.ResetPose();
            rig.SetFrozen(false);
            mus.RestoreAll();
            // расслабить всё кроме нужной группы
            foreach (var m in mus.All)
            {
                bool on = only == "ankle+knee+hip"
                    ? (m.group == "ankle" || m.group == "knee" || m.group == "hip")
                    : m.group == only;
                var d = m.joint.slerpDrive;
                d.positionSpring = on ? m.spring : 0f;
                d.positionDamper = on ? m.damper : 0f;
                d.maximumForce = on ? m.maxForce : 0f;
                m.joint.slerpDrive = d;
            }
            bal.enabledBalance = true;
            Physics.SyncTransforms();
            float h0 = hips.position.y;
            for (int i = 0; i < 300; i++)
            {
                bal.Step(1f / 60f);
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
            }
            Line($"  только {only,-14}: таз {h0:F3} -> {hips.position.y:F3} " +
                 $"({100f * hips.position.y / h0:F0}%)");
        }

        // ---------- D. что делает ЦМ в первые кадры ----------
        Line("");
        Line("=== D. ПЕРВЫЕ КАДРЫ (сила x1, все мышцы) ===");
        rig.ResetPose();
        rig.SetFrozen(false);
        mus.RestoreAll();
        bal.enabledBalance = true;
        Physics.SyncTransforms();
        for (int i = 0; i < 12; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();
            Line($"  кадр {i,2}: таз Y={hips.position.y:F4} ЦМ=({bal.com.x:F3},{bal.com.z:F3}) " +
                 $"ошибка={bal.comError * 100:F2} см  команды: голL={bal.ankleCmdL:F1}° голR={bal.ankleCmdR:F1}° " +
                 $"бедро={bal.hipCmdL:F1}°");
        }

        Physics.simulationMode = SimulationMode.FixedUpdate;

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}