using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТЕСТ ГРАДИЕНТА НАГРАДЫ (запрос заказчика): скриптованная политика плавно
/// ведёт ШЕЮ к цели (REF_A и REF_B) из отклонения ±0.2 рад ОТ ЦЕЛИ.
/// Постурный член exp(-k*mean_err^2) должен МОНОТОННО расти при движении к цели
/// и падать при движении от неё. Кривая в Docs/ran20_gradient.log.
/// </summary>
public static class RoxyRewardGradientTest
{
    const string Scene = "Assets/Scenes/StageStance_Train.unity";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ran20_gradient.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[GRAD] " + s); }

    [MenuItem("Roxy/RAN20: тест градиента награды")]
    public static void Run()
    {
        R.Clear();
        L("# ТЕСТ ГРАДИЕНТА ПОСТУРНОГО ЧЛЕНА НАГРАДЫ " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        L("# политика скриптованная: шея ведётся линейно к цели / от цели за 10 шагов");
        L("# база = ЦЕЛЬ: шея выставлена так, что err_neck = 0 (для REF_A и REF_B своя)");
        L("# отклонение ±0.2 рад считается ОТ ЦЕЛИ");
        L("# post = exp(-k*mean_err^2), mean_err=(2*err_head^2+err_neck^2+err_chest^2)/4; награда = w_post*post (в секунду)");
        L("");
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var body = root.GetComponent<RoxyStanceAgent>();
        if (body == null) { L("нет агента"); Finish(); return; }

        var neck = Find(root.transform, "Neck");
        var q0 = neck.localRotation;
        var fRef = typeof(RoxyStanceAgent).GetField("_refIndex",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        L(string.Format(CultureInfo.InvariantCulture,
            "конфиг: w_post={0}, k={1}, supportReward={2}, c={3}, голова x2", body.postReward, body.postSharp, body.supportReward, body.supportSharp));
        L("");

        foreach (int refIdx in new[] { 0, 1 })
        {
            fRef.SetValue(body, refIdx);
            string nm = refIdx == 0 ? "REF_A" : "REF_B";
            // 1) выставляем шею В ЦЕЛЬ: err_neck -> 0
            neck.localRotation = q0;
            Physics.SyncTransforms();
            float e0 = body.RefPoseError("Neck");
            var qTarget = q0 * Quaternion.Euler(e0 * Mathf.Rad2Deg, 0f, 0f);
            neck.localRotation = qTarget;
            Physics.SyncTransforms();
            float eAtTarget = body.RefPoseError("Neck");
            L($"=== {nm} === цель по шее: ставим шею в err=0 (было {e0:+0.000;-0.000} рад -> стало {eAtTarget:+0.000;-0.000} рад)");

            foreach (float startOffset in new[] { 0.2f, -0.2f })
            {
                var curveTo = new float[11];
                var curveFrom = new float[11];
                var errTo = new float[11];
                for (int i = 0; i <= 10; i++)
                {
                    float f = i / 10f;
                    // К ЦЕЛИ: отклонение startOffset -> 0
                    neck.localRotation = qTarget * Quaternion.Euler(startOffset * (1f - f) * Mathf.Rad2Deg, 0, 0);
                    Physics.SyncTransforms();
                    curveTo[i] = body.PostureFit();
                    errTo[i] = body.RefPoseError("Neck");
                    // ОТ ЦЕЛИ: отклонение 0 -> startOffset (тот же знак отклонения)
                    neck.localRotation = qTarget * Quaternion.Euler(startOffset * f * Mathf.Rad2Deg, 0, 0);
                    Physics.SyncTransforms();
                    curveFrom[i] = body.PostureFit();
                }
                L($"  --- старт-отклонение {startOffset:+0.0;-0.0} рад ---");
                L("   шаг | err_neck (к цели) | к цели: post | от цели: post");
                for (int i = 0; i <= 10; i++)
                    L(string.Format(CultureInfo.InvariantCulture, "   {0,2}  | {1,8:0.000;-0.000}          | {2:F4}       | {3:F4}",
                        i, errTo[i], curveTo[i], curveFrom[i]));
                bool monoUp = true, monoDown = true;
                for (int i = 1; i <= 10; i++)
                {
                    if (curveTo[i] < curveTo[i - 1] - 1e-6f) monoUp = false;
                    if (curveFrom[i] > curveFrom[i - 1] + 1e-6f) monoDown = false;
                }
                L($"  ВЫВОД: к цели монотонно растёт: {(monoUp ? "OK" : "FAIL")}; " +
                  $"от цели монотонно падает: {(monoDown ? "OK" : "FAIL")}; " +
                  $"post {curveTo[0]:F3} -> {curveTo[10]:F3} (w_post*post на цели {body.postReward * curveTo[10]:F3}/с)");
                L("");
            }
        }
        neck.localRotation = q0;
        Physics.SyncTransforms();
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
