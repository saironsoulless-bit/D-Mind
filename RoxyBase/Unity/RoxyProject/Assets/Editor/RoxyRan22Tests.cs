using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>ТЕСТЫ RAN 22 ДО СТАРТА: (а) клип/цикл; (б) зеркало; (в) цели в наблюдениях; (г) знак и градиент для кадра клипа.</summary>
public static class RoxyRan22Tests
{
    const string Scene = "Assets/Scenes/StageStance_Train.unity";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ran22_tests.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[R22T] " + s); }

    [MenuItem("Roxy/RAN22: тесты до старта")]
    public static void Run()
    {
        R.Clear();
        L("# ТЕСТЫ RAN 22 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        L("");
        L("=== (а) КЛИП IDLE: длина, цикл, движение ===");
        L($"длина {RoxyIdleClip.LengthSec} с, {RoxyIdleClip.Fps} к/с, кадров {RoxyIdleClip.Frames}");
        float dLoop = 0f, dWrap = 0f;
        for (int j = 0; j < 13; j++) for (int a = 0; a < 3; a++)
            {
                dLoop = Mathf.Max(dLoop, Mathf.Abs(RoxyIdleClip.Frame(0)[j][a] - RoxyIdleClip.Frame(240)[j][a]));
                dWrap = Mathf.Max(dWrap, Mathf.Abs(RoxyIdleClip.Frame(241)[j][a] - RoxyIdleClip.Frame(1)[j][a]));
            }
        L($"|frame0 - frame240| = {dLoop:F6} рад -> {(dLoop < 1e-5f ? "цикл замкнут OK" : "FAIL")}");
        L($"wrap: |frame241 - frame1| = {dWrap:F6} -> {(dWrap < 1e-6f ? "OK" : "FAIL")}");
        float ampMax = 0f; string ampJoint = "";
        for (int j = 0; j < 13; j++) for (int a = 0; a < 3; a++)
            {
                float mn = 999f, mx = -999f;
                for (int fi = 0; fi <= 240; fi++) { float v = RoxyIdleClip.Frame(fi)[j][a]; if (v < mn) mn = v; if (v > mx) mx = v; }
                float amp = Mathf.Rad2Deg * (mx - mn);
                if (amp > ampMax) { ampMax = amp; ampJoint = RoxyStanceAgent.RefJoints[j] + " " + "XYZ"[a]; }
            }
        L($"макс. амплитуда по клипу: {ampMax:F1} град ({ampJoint}) -> {(ampMax > 10f ? "клип не статичен, OK" : "FAIL")}");
        L($"голова Y: {Amp(4, 1):F1} град (осматривается); правая рука Arm X: {Amp(8, 0):F1} град; Right Elbow Z: {Amp(10, 2):F1} град (к лицу)");
        L("");

        L("=== (б) ЗЕРКАЛО: L<->R, Y и Z инвертируются, X сохраняется ===");
        float mX = 0f, mY = 0f, mZ = 0f;
        int[] map = { 0, 1, 2, 3, 4, 6, 5, 8, 7, 10, 9, 12, 11 };
        for (int fi = 0; fi <= 240; fi++)
        {
            var src = RoxyIdleClip.Frame(fi); var mir = RoxyStanceAgent.MirrorTargets(src);
            for (int i = 0; i < 13; i++)
            {
                mX = Mathf.Max(mX, Mathf.Abs(mir[i][0] - src[map[i]][0]));
                mY = Mathf.Max(mY, Mathf.Abs(mir[i][1] + src[map[i]][1]));
                mZ = Mathf.Max(mZ, Mathf.Abs(mir[i][2] + src[map[i]][2]));
            }
        }
        L($"X сохраняется max|Δ|={mX:F6}; Y инвертируется max|mir+src|={mY:F6}; Z инвертируется max|mir+src|={mZ:F6}");
        L($"ВЫВОД: {((mX < 1e-6f && mY < 1e-6f && mZ < 1e-6f) ? "OK — зеркало корректно (вертикаль не искажена)" : "FAIL")}");
        L("");

        L("=== (в) ЦЕЛИ В НАБЛЮДЕНИЯХ (179 каналов) ===");
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var body = root.GetComponent<RoxyStanceAgent>();
        if (body == null) { L("нет агента"); Finish(); return; }
        L($"конфиг: ObsSize={RoxyStanceAgent.ObsSize} (было 138), w_post={body.postReward}, k={body.postSharp}, supportReward={body.supportReward}, c={body.supportSharp}, poseAllJoints={body.poseAllJoints}");
        body.Initialize();
        body.ran22Clip = true;
        var fRef = typeof(RoxyStanceAgent).GetField("_refIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var fTime = typeof(RoxyStanceAgent).GetField("_episodeTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var fClip = typeof(RoxyStanceAgent).GetField("_clipT", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var obs = new System.Collections.Generic.List<float>(RoxyStanceAgent.ObsSize);
        fRef.SetValue(body, 0); fTime.SetValue(body, 0f); fClip.SetValue(body, 0f); obs.Clear(); body.FillObservations(obs);
        L($"FillObservations: {obs.Count} каналов -> {(obs.Count == RoxyStanceAgent.ObsSize ? "OK" : "FAIL")}");
        var vA = last39(obs);
        fRef.SetValue(body, 1); fTime.SetValue(body, 1.0f); fClip.SetValue(body, 1.0f); obs.Clear(); body.FillObservations(obs);
        var vL = last39(obs);
        fRef.SetValue(body, 2); fClip.SetValue(body, 1.0f); obs.Clear(); body.FillObservations(obs);
        var vR = last39(obs);
        fTime.SetValue(body, 4.0f); fClip.SetValue(body, 4.0f); obs.Clear(); body.FillObservations(obs);
        var vL4 = last39(obs);
        float dAL = Diff(vA, vL), dAR = Diff(vA, vR), dLR = Diff(vL, vR), dT = Diff(vL, vL4);
        L($"цели (39 каналов): |A - IDLE_L(t=1)| = {dAL:F3}; |A - IDLE_R(t=1)| = {dAR:F3}; |IDLE_L - IDLE_R| = {dLR:F3}");
        L($"цели IDLE_L(t=1) vs IDLE_L(t=4) (кадр меняется): {dT:F3}");
        L($"цели REF_A vs IDLE_L(t=4): {Diff(vA, vL4):F3}");
        // A vs IDLE_L в t=1 мало (клип стартует из позы A) — важное: R отличается от L, и кадр меняется
        L($"ВЫВОД: {((dAR > 0.05f && dLR > 0.05f && dT > 0.02f) ? "OK — вектор целей меняется при смене команды (L vs R) и кадра; A vs L(t=1) мал, т.к. клип стартует из A" : "FAIL")}");
        L("");

        L("=== (г) знак ошибки и градиент PostureFit для кадра клипа (IDLE, t=3.0 c, кадр 90) ===");
        fRef.SetValue(body, 1); fTime.SetValue(body, 3.0f); fClip.SetValue(body, 3.0f);
        var neck = Find(root.transform, "Neck");
        var q0 = neck.localRotation;
        float e0 = body.RefPoseError("Neck");
        L(string.Format(CultureInfo.InvariantCulture, "  цель X шеи на кадре 90: {0:F4} рад; текущая ошибка {1:+0.000;-0.000}", body.ClipTargetX(3), e0));
        foreach (float off in new[] { 0.2f, -0.2f })
        {
            neck.localRotation = q0 * Quaternion.Euler(off * Mathf.Rad2Deg, 0, 0); Physics.SyncTransforms();
            float e = body.RefPoseError("Neck");
            bool against = (off > 0 && e > 0) || (off < 0 && e < 0);
            L(string.Format(CultureInfo.InvariantCulture, "  сдвиг {0:+0.0;-0.0} -> ошибка {1:+0.000;-0.000} ({2})", off, e, against ? "OK, против сдвига" : "FAIL"));
        }
        neck.localRotation = q0; Physics.SyncTransforms();
        float rx = body.ClipTargetX(3);
        float baseX = neck.localRotation.eulerAngles.x; if (baseX > 180f) baseX -= 360f; baseX *= Mathf.Deg2Rad;
        var qT = neck.localRotation * Quaternion.Euler((rx - baseX) * Mathf.Rad2Deg, 0, 0);
        foreach (float off in new[] { 0.2f, -0.2f })
        {
            var to = new float[11]; var from = new float[11];
            for (int i = 0; i <= 10; i++)
            {
                float f = i / 10f;
                neck.localRotation = qT * Quaternion.Euler(off * (1f - f) * Mathf.Rad2Deg, 0, 0); Physics.SyncTransforms(); to[i] = body.PostureFit();
                neck.localRotation = qT * Quaternion.Euler(off * f * Mathf.Rad2Deg, 0, 0); Physics.SyncTransforms(); from[i] = body.PostureFit();
            }
            bool up = true, down = true;
            for (int i = 1; i <= 10; i++) { if (to[i] < to[i - 1] - 1e-6f) up = false; if (from[i] > from[i - 1] + 1e-6f) down = false; }
            L($"  offset {off:+0.0;-0.0}: к цели post {to[0]:F4} -> {to[10]:F4} [{(up ? "OK" : "FAIL")}]; от цели {from[0]:F4} -> {from[10]:F4} [{(down ? "OK" : "FAIL")}]");
        }
        neck.localRotation = q0; Physics.SyncTransforms();
        Finish();
    }

    static float Amp(int j, int a)
    {
        float mn = 999f, mx = -999f;
        for (int fi = 0; fi <= 240; fi++) { float v = RoxyIdleClip.Frame(fi)[j][a]; if (v < mn) mn = v; if (v > mx) mx = v; }
        return Mathf.Rad2Deg * (mx - mn);
    }
    static float[] last39(System.Collections.Generic.List<float> o)
    {
        var v = new float[39];
        for (int i = 0; i < 39; i++) v[i] = o[o.Count - 39 + i];
        return v;
    }
    static float Diff(float[] a, float[] b)
    {
        float s = 0f; for (int i = 0; i < a.Length; i++) s += Mathf.Abs(a[i] - b[i]); return s / a.Length;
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
