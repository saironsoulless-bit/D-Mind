using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoxyStabProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\stab_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[STAB] " + s); }

    [MenuItem("Roxy/Стабилизатор: дым-тест и тест на земле")]
    public static void Run()
    {
        R.Clear();
        L($"# СТАБИЛИЗАТОР: ДЫМ-ТЕСТ И ЗЕМЛЯ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        mus.ankleForceScale = 0.4f;   // ТЗ: лодыжка 40 % (как в агенте/плеере)
        Debug.Log("[STAB] ankleForceScale = 0.4");
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var go = new GameObject("Stab");
        var stab = go.AddComponent<RoxyStabilizer>();
        stab.balance = bal; stab.muscles = mus;

        // --- ДЫМ-ТЕСТ НА ПОДВЕСЕ: кинематический таз, наклон корпуса -> реакция
        L("--- ДЫМ-ТЕСТ (подвес, кинематический таз) ---");
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms(); bal.SetStanceWidth(0.25f);
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
        var hipsTr = Find(root, "Hips");
        var hipsRb = hipsTr.GetComponent<Rigidbody>();
        hipsRb.isKinematic = true;

        foreach (float lean in new[] { 4f, 10f })
        {
            hipsRb.transform.rotation = Quaternion.Euler(lean, 0f, 0f);
            Physics.SyncTransforms();
            float[] cmd = new float[20];
            for (int i = 0; i < 30; i++) { stab.Step(1f / 60f, cmd); Physics.Simulate(1f/60f); Physics.SyncTransforms(); }
            L($"  наклон корпуса {lean:F0}°: ankleFwd {cmd[8],6:F1}°, hipFwd {cmd[0],6:F1}°, spine {cmd[12],6:F1}°, режим {(stab.HipMode ? "HIP" : "ANKLE")}");
        }
        hipsRb.isKinematic = false;
        hipsTr.rotation = Quaternion.identity;

        // --- ТЕСТ НА ЗЕМЛЕ: держит ли скрипт (перебор нескольких наборов)
        L("");
        L("--- ТЕСТ НА ЗЕМЛЕ (полная физика) ---");
        foreach (var cfg in new[]
        {
            new { n = "учитель(15с)", akp = 120f, akd = 12f, hkp = 80f, hkd = 8f, skp = 2.0f, th = 6f, always = true },
            new { n = "учитель+спина0", akp = 120f, akd = 12f, hkp = 80f, hkd = 8f, skp = 0.0f, th = 6f, always = true },
            new { n = "учитель+спина5", akp = 120f, akd = 12f, hkp = 80f, hkd = 8f, skp = 5.0f, th = 6f, always = true },
            new { n = "порог3+сильные", akp = 150f, akd = 15f, hkp = 120f, hkd = 12f, skp = 2.0f, th = 3f, always = false },
        })
        {
            stab.ankleKp = cfg.akp; stab.ankleKd = cfg.akd;
            stab.hipKp = cfg.hkp; stab.hipKd = cfg.hkd;
            stab.spineKp = cfg.skp; stab.hipThreshold = cfg.th;
            stab.hipAlwaysOn = cfg.always;

            rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
            Physics.SyncTransforms(); bal.SetStanceWidth(0.25f);
            foreach (var rb in rig.bodies)
                if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            physics_wait(rig, mus, bal, stab);

            float y0 = hipsTr.position.y, t = 0f;
            float maxTilt = 0f;
            for (int i = 0; i < 900; i++)
            {
                stab.Step(1f / 60f, new float[20]);
                Physics.Simulate(1f / 60f); Physics.SyncTransforms(); t += 1f / 60f;
                float tilt = Mathf.Abs(stab.TiltFwd) + Mathf.Abs(stab.TiltSide);
                if (tilt > maxTilt) maxTilt = tilt;
                if (hipsTr.position.y < y0 - 0.3f || tilt > 60f) break;
            }
            L($"  {cfg.n,-14}: держала {t:F2} с (макс наклон {maxTilt:F1}°, таз {hipsTr.position.y:F3})");
        }
        Finish();
    }

    static void physics_wait(RagdollRig rig, RoxyMuscles mus, RoxyBalance bal, RoxyStabilizer stab)
    {
        foreach (var jn in RoxyStanceAgent.AllJoints) mus.SetActivation(jn, 0f);
        Physics.SyncTransforms();
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
