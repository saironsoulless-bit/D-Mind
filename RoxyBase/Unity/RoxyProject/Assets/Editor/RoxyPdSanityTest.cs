using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЗАДАНИЕ 3: СКРИПТОВЫЙ PD-ТЕСТ СРЕДЫ (не супервизор, не обучение).
/// PD-контроллер ведёт 13 суставов к углам из Docs/ref_pose.log (REF_A):
///   Hips, Spine, Chest, Neck, Head + 8 суставов рук.
/// Сила и демпфер — штатные (SpringFor/DamperFor/ForceFor), как у мышц в обучении.
/// Критерий: тело стоит >= 20 с. Не держит -> проблема в среде.
/// </summary>
public static class RoxyPdSanityTest
{
    const string Scene = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string RefLog = @"C:\SAIRON\RoxyBase\Docs\ref_pose.log";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ran20_pd_sanity.log";
    static readonly string[] Target = { "Hips", "Spine", "Chest", "Neck", "Head",
        "Left Shoulder", "Right Shoulder", "Left Arm", "Right Arm", "Left Elbow", "Right Elbow", "Left Hand", "Right Hand" };
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[PD] " + s); }

    [MenuItem("Roxy/PD-тест среды REF_A (20 с)")]
    public static void Run()
    {
        R.Clear();
        L("# PD-ТЕСТ СРЕДЫ: скриптовый PD ведёт 13 суставов к REF_A (Docs/ref_pose.log) " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        L("# штатные силы мышц (SpringFor/DamperFor/ForceFor), без заморозки, без сети");
        L("");
        // ---- читаем REF_A ----
        var refD = new System.Collections.Generic.Dictionary<string, Quaternion>();
        foreach (var l in File.ReadAllLines(RefLog, Encoding.UTF8))
        {
            if (l.StartsWith("#") || !l.Contains(" parent=")) continue;
            string nm = null;
            foreach (var n in Target) if (l.StartsWith(n + " ")) { nm = n; break; }
            if (nm == null) continue;
            var p = l.Substring(nm.Length + 1).Split('|')[0].Trim().Split(' ');
            float x = float.Parse(p[0], CultureInfo.InvariantCulture) * Mathf.Rad2Deg;
            float y = float.Parse(p[1], CultureInfo.InvariantCulture) * Mathf.Rad2Deg;
            float z = float.Parse(p[2], CultureInfo.InvariantCulture) * Mathf.Rad2Deg;
            refD[nm] = Quaternion.Euler(x, y, z);
        }
        L($"углов из ref_pose.log: {refD.Count}");

        // ТЮНИНГ ДЕМПФИРОВАНИЯ (Kd) при номинальных силах и жёсткости — один проход
        foreach (float kd in new[] { 1f, 2f, 3f, 5f, 8f, 12f, 20f, 30f })
            L($"=== демпфер x{kd} (сила x1, жёсткость x1, ширина 0.25): держала {RunOneKd(kd, refD):F2} с ===");
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        Debug.Log("[PD] " + Out);
        EditorApplication.Exit(0);
    }

    static float RunOneKd(float kdK, System.Collections.Generic.Dictionary<string, Quaternion> refD)
    {
        return RunOneCore(1f, 1f, 0.25f, refD, kdK);
    }

    static float RunOneSeparate(float forceK, float springK, float width, System.Collections.Generic.Dictionary<string, Quaternion> refD)
    {
        return RunOneCore(forceK, springK, width, refD);
    }

    static float RunOne(float boost, float width, System.Collections.Generic.Dictionary<string, Quaternion> refD) => RunOneCore(boost, boost, width, refD);

    static float RunOneCore(float forceK, float springK, float width, System.Collections.Generic.Dictionary<string, Quaternion> refD, float kdK = 1f)
    {
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(width);
        Physics.SyncTransforms();

        // запоминаем rest-локальные повороты и считаем цель относительно rest
        var hips = Find(root, "Hips"); var chest = Find(root, "Chest");
        float y0 = hips.position.y;
        var qRel = new System.Collections.Generic.Dictionary<ConfigurableJoint, Quaternion>();
        foreach (var m in mus.All)
        {
            if (m.joint == null) continue;
            if (refD.ContainsKey(m.bone))
            {
                var tb = Find(root, m.bone);
                // rest-поворот = current local (мы в позе покоя); цель — из лога (это уже localRotation)
                qRel[m.joint] = Quaternion.Inverse(tb.localRotation) * refD[m.bone];
            }
            else qRel[m.joint] = Quaternion.identity;
        }
        // применяем PD через штатные Slerp-приводы: target = qRel, жёсткость/сила штатные * boost
        foreach (var m in mus.All)
        {
            var j = m.joint; if (j == null) continue;
            j.rotationDriveMode = RotationDriveMode.Slerp;
            var d = j.slerpDrive;
            d.positionSpring = RoxyMuscles.SpringFor(m.group) * springK;
            d.positionDamper = RoxyMuscles.DamperFor(m.group) * Mathf.Sqrt(springK) * kdK;
            d.maximumForce = RoxyMuscles.ForceFor(m.group) * forceK;
            j.slerpDrive = d;
            j.targetRotation = qRel[j];
        }
        Physics.SyncTransforms();
        L(string.Format(CultureInfo.InvariantCulture, "  старт: таз {0:F3} м, наклон {1:F2}°", y0, Tilt(hips, chest)));

        float t = 0f; bool fell = false; float fellAt = 0f;
        for (int i = 0; i < 1800; i++)   // 30 с
        {
            Physics.Simulate(1f / 60f); Physics.SyncTransforms(); t += 1f / 60f;
            float tilt = Tilt(hips, chest);
            if (i % 60 == 59)
                L(string.Format(CultureInfo.InvariantCulture, "  t={0,4:F1} с: таз {1:F3}, наклон {2,5:F1}°", t, hips.position.y, tilt));
            if (!fell && (tilt > 45f || hips.position.y < y0 * 0.6f)) { fell = true; fellAt = t; }
            if (fell && t > fellAt + 0.2f) break;
        }
        L(fell ? $"  ПАДЕНИЕ на t={fellAt:F2} с" : $"  СТОИТ ВСЕ 30 с (критерий >=20 с)");
        return fell ? fellAt : t;
    }

    static float Tilt(Transform hips, Transform chest)
    {
        Vector3 up = (chest.position - hips.position).normalized;
        return Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
    }
    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
