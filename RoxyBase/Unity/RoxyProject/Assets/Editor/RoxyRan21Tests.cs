using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// RAN 21 — ТОЛЬКО ДВА ТЕСТА ДО СТАРТА:
///  (1) знак ошибки на шее: сдвиг ±0.2 рад -> ошибка ПРОТИВ сдвига;
///  (2) градиент PostureFit от локального сдвига: 4 кривые (REF_A/REF_B × ±0.2 -> цель).
/// </summary>
public static class RoxyRan21Tests
{
    const string Scene = "Assets/Scenes/StageStance_Train.unity";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ran21_tests.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[R21T] " + s); }

    [MenuItem("Roxy/RAN21: тесты до старта")]
    public static void Run()
    {
        R.Clear();
        L("# ТЕСТЫ RAN 21 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var body = root.GetComponent<RoxyStanceAgent>();
        if (body == null) { L("нет агента"); Finish(); return; }
        L($"конфиг: w_post={body.postReward} (промт 6.0), k={body.postSharp} (3), supportReward={body.supportReward} (8), c={body.supportSharp} (20), голова x2");
        L($"трекинг: {string.Join("/", RoxyStanceAgent.BodyTrackJoints)}; эталон — 13 суставов, локальные углы из логов");
        L("");

        var fRef = typeof(RoxyStanceAgent).GetField("_refIndex",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var neck = Find(root.transform, "Neck");
        var q0 = neck.localRotation;

        // ---- ТЕСТ 1: знак ошибки на шее ----
        L("=== ТЕСТ 1: знак ошибки на шее (локальный угол), сдвиг ±0.2 рад ===");
        fRef.SetValue(body, 0);
        float refX = body.RefTargetLocalRad("Neck");
        L(string.Format(CultureInfo.InvariantCulture, "  REF_A цель локального X шеи: {0:F4} рад", refX));
        foreach (float off in new[] { 0.2f, -0.2f })
        {
            neck.localRotation = q0 * Quaternion.Euler(off * Mathf.Rad2Deg, 0, 0);
            Physics.SyncTransforms();
            float e = body.RefPoseError("Neck");
            bool against = (off > 0 && e > 0) || (off < 0 && e < 0);
            L(string.Format(CultureInfo.InvariantCulture,
                "  сдвиг {0:+0.0;-0.0} рад -> ошибка {1:+0.000;-0.000} рад, PostureFit={2:F4} — {3}",
                off, e, body.PostureFit(), against ? "OK (ошибка ПРОТИВ сдвига: коррекция в обратную сторону)" : "FAIL"));
        }
        // знак в обратную сторону: сдвиг назад -> ошибка отрицательная
        neck.localRotation = q0; Physics.SyncTransforms();
        L("");

        // ---- ТЕСТ 2: градиент PostureFit (4 кривые) ----
        L("=== ТЕСТ 2: градиент PostureFit от локального сдвига (4 кривые) ===");
        L("  post = exp(-k*mean_err^2), mean_err=(2*err_head^2+err_neck^2+err_chest^2)/4; в награде w_post*post*dt");
        foreach (int refIdx in new[] { 0, 1 })
        {
            fRef.SetValue(body, refIdx);
            string nm = refIdx == 0 ? "REF_A" : "REF_B";
            // база = цель: ставим шею так, чтобы локальный X = эталон
            float rx = body.RefTargetLocalRad("Neck");
            float baseX = neck.localRotation.eulerAngles.x; if (baseX > 180f) baseX -= 360f;
            baseX *= Mathf.Deg2Rad;
            var qTarget = neck.localRotation * Quaternion.Euler((rx - baseX) * Mathf.Rad2Deg, 0, 0);
            foreach (float startOffset in new[] { 0.2f, -0.2f })
            {
                var to = new float[11]; var from = new float[11]; var errs = new float[11];
                for (int i = 0; i <= 10; i++)
                {
                    float f = i / 10f;
                    neck.localRotation = qTarget * Quaternion.Euler(startOffset * (1f - f) * Mathf.Rad2Deg, 0, 0);
                    Physics.SyncTransforms();
                    to[i] = body.PostureFit(); errs[i] = body.RefPoseError("Neck");
                    neck.localRotation = qTarget * Quaternion.Euler(startOffset * f * Mathf.Rad2Deg, 0, 0);
                    Physics.SyncTransforms();
                    from[i] = body.PostureFit();
                }
                bool up = true, down = true;
                for (int i = 1; i <= 10; i++)
                {
                    if (to[i] < to[i - 1] - 1e-6f) up = false;
                    if (from[i] > from[i - 1] + 1e-6f) down = false;
                }
                L($"  {nm} offset {startOffset:+0.0;-0.0}: err[0]={errs[0]:+0.000;-0.000} -> err[10]={errs[10]:+0.000;-0.000}; "
                  + $"к цели post {to[0]:F4} -> {to[10]:F4} [{(up ? "OK" : "FAIL")}]; от цели {from[0]:F4} -> {from[10]:F4} [{(down ? "OK" : "FAIL")}]");
                L("     к цели:  " + string.Join(" ", to));
                L("     от цели: " + string.Join(" ", from));
            }
        }
        neck.localRotation = q0; Physics.SyncTransforms();
        Finish();
    }

    static Transform Find(Transform root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Out));
        File.WriteAllText(Out, R.ToString());
        EditorApplication.Exit(0);
    }
}
