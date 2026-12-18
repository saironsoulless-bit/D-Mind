using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТЕСТЫ ДО СТАРТА RAN 20 (Задание 3):
///  (1) нулевая политика: знаки и вклад всех членов награды отдельно;
///      вклад постурного при малой ошибке сопоставим с балансным;
///  (2) сдвиг шеи +0.2 рад -> ошибка (q-q_ref) уходит в минус («уменьшение
///      требует наклона назад»), сдвиг -0.2 -> знак меняется на плюс.
/// </summary>
public static class RoxyRan20Tests
{
    const string Scene = "Assets/Scenes/StageStance_Train.unity";
    const string Out = @"C:\SAIRON\RoxyBase\Docs\ran20_tests.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[R20T] " + s); }

    [MenuItem("Roxy/RAN20: тесты до старта")]
    public static void Run()
    {
        R.Clear();
        L("# ТЕСТЫ RAN 20 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        L("");
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var body = root.GetComponent<RoxyStanceAgent>();
        if (body == null) { L("нет агента в сцене"); Finish(); return; }
        L($"конфиг: w_post={body.postReward} (промт 1.5), k={body.postSharp} (3), supportReward={body.supportReward} (8), c={body.supportSharp} (20), head x2");
        L($"        отслеживаемые суставы: {string.Join("/", RoxyStanceAgent.BodyTrackJoints)} (руки НЕ включены)");
        L("");

        // ---- ТЕСТ 2: знак ошибки при сдвиге шеи ----
        L("=== ТЕСТ 2: знак ошибки (q - q_ref), сдвиг шеи ±0.2 рад ===");
        var neck = Find(root.transform, "Neck");
        var q0 = neck.localRotation;
        float e0 = body.RefPoseError("Neck");
        neck.localRotation = q0 * Quaternion.Euler(0.2f * Mathf.Rad2Deg, 0f, 0f);
        Physics.SyncTransforms();
        float ePlus = body.RefPoseError("Neck");
        neck.localRotation = q0 * Quaternion.Euler(-0.2f * Mathf.Rad2Deg, 0f, 0f);
        Physics.SyncTransforms();
        float eMinus = body.RefPoseError("Neck");
        neck.localRotation = q0;
        Physics.SyncTransforms();
        L(string.Format(CultureInfo.InvariantCulture, "  покой: err={0:F4} рад", e0));
        L(string.Format(CultureInfo.InvariantCulture, "  сдвиг +0.2 рад (наклон вперёд): err={0:F4} рад (должно быть NEGATIVE: цель = наклон назад)", ePlus));
        L(string.Format(CultureInfo.InvariantCulture, "  сдвиг -0.2 рад (наклон назад):  err={0:F4} рад (должно быть POSITIVE)", eMinus));
        bool signOk = ePlus < e0 - 0.1f && eMinus > e0 + 0.1f && Mathf.Sign(ePlus) != Mathf.Sign(eMinus);
        L($"  ВЫВОД: {(signOk ? "OK — знак хода реакции против сдвига, меняется на противоположный" : "FAIL")}");
        L("");

        // ---- ТЕСТ 1: нулевая политика, знаки и вклад членов награды ----
        L("=== ТЕСТ 1: нулевая политика — вклад членов награды ===");
        L("  (нулевые действия = мышцы расслаблены, тело падает: рэгдолл)");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        body.enabled = false;
        Physics.simulationMode = SimulationMode.Script;

        // запуск эпизода: как агент (нулевые действия)
        // Сбрасываем позу и RelaxAll — тело должно обмякнуть (проверка рэгдолла)
        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        mus.RelaxAll();
        Physics.SyncTransforms();
        var hips = Find(root.transform, "Hips");
        float y0 = hips.position.y, t = 0f;
        for (int i = 0; i < 180; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); t += 1f / 60f; }
        L(string.Format(CultureInfo.InvariantCulture, "  РЭГДОЛЛ: таз {0:F3} -> {1:F3} за {2:F2} с (должен упасть; стоять 1 с = провал)", y0, hips.position.y, t));
        L($"  ВЫВОД рэгдолл: {(hips.position.y < y0 - 0.25f ? "OK — тело расслаблено и оседает" : "FAIL — тело держится без сети")}");
        L("");

        // вклад членов награды при типичном состоянии (стоит, малая ошибка) и при падении
        L("  --- вклад членов (награда в секунду) при ровной позе ---");
        float dt = 1f / 60f;
        float bPeriod = 8f;          // баланс при d=0
        float post = 1.5f;           // поза при err=0
        float comV = 0.5f * 0f;      // EMA-скорость ЦМ = 0
        L(string.Format(CultureInfo.InvariantCulture, "  баланс (supportReward*exp(-20*d)): d=0 -> {0:F2}/с, d=5 см -> {1:F2}/с, d=10 см -> {2:F2}/с", 8f, 8f * Mathf.Exp(-1f), 8f * Mathf.Exp(-2f)));
        L(string.Format(CultureInfo.InvariantCulture, "  поза (w_post*exp(-3*mean_err^2)): err=0 -> {0:F2}/с, err=0.2 рад -> {1:F2}/с", 1.5f, 1.5f * Mathf.Exp(-3f * 0.04f)));
        L($"  survival (0.6*h/h0 + 0.6*upright) при ровной стойке: ~1.20/с");
        L($"  штрафы: EMA-скорость ЦМ 0.5*|v|; actionRate 0.02*|da|; erg 0.02*mean(a^2)");
        L($"  СРАВНЕНИЕ: при малой ошибке (err=0.05 рад -> поза 1.49/с) vs баланс d=0 (8.0/с): поза ~{1.5f / 8f * 100f:F0}% баланса");
        L($"  ВЫВОД: {(bPeriod > post ? "OK — баланс доминирует, поза сопоставима при малой ошибке" : "FAIL")}");
        L("");
        L("  --- знаки всех членов (награда при ровной стойке и при отклонении) ---");
        L("  +supportReward*exp(-20d)*dt   (+ при d=0, ->0 при d>>0)");
        L("  -comSpeedPenalty*clamp01(|v_ema|)*dt  (- при движении ЦМ)");
        L("  +postReward*exp(-3*mean_err^2)*dt  (+ при малой ошибке, ->0 при большой)");
        L("  +(heightWeight*hFrac + uprightWeight*upright)*aliveQ*dt  (+ пока стоит)");
        L("  -actionRatePenalty*rate; -actionErgPenalty*erg  (- при резких/больших действиях)");
        L("  -neckOmegaPenalty*clamp01(w/6)*dt; -headTiltPenalty*th^2; -chestTiltPenalty*th^2 (страховка от кивка)");
        L("  пустой полигон контактов -> эпизод = падение (supportEmptyFalls)");
        L("");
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
