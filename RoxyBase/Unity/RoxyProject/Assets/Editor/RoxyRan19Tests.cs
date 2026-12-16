using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ТЕСТЫ ДО ЗАПУСКА RAN19 (без них ран не стартует):
///  1) юнит-тест полигона: двойная опора и одна нога, известные точки —
///     ЦМ внутри/снаружи совпадает с ручной оценкой;
///  2) нейтральный тест: нулевая политика, скелет оседает — печатаем знаки
///     и величины всех членов награды (баланс, поза, EMA-скорость, штрафы);
///  3) счёт наблюдений: FillObservations должен вернуть ровно ObsSize.
/// </summary>
public static class RoxyRan19Tests
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\ran19_tests.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[R19T] " + s); }

    [MenuItem("Roxy/RAN19: тесты до запуска")]
    public static void Run()
    {
        R.Clear();
        L("# ТЕСТЫ RAN19 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        L("");
        TestPolygon();
        TestObservations();
        TestNeutral();
        Finish();
    }

    // ---------- 1. ЮНИТ-ТЕСТ ПОЛИГОНА ----------
    static void TestPolygon()
    {
        L("=== 1. ЮНИТ-ТЕСТ ПОЛИГОНА ОПОРЫ ===");
        // Двойная опора: прямоугольник 0.37 x 0.155 (как реальная стойка)
        var pts = new System.Collections.Generic.List<Vector3>
        {
            new Vector3(-0.185f, 0, -0.0775f), new Vector3(0.185f, 0, -0.0775f),
            new Vector3(0.185f, 0, 0.0775f), new Vector3(-0.185f, 0, 0.0775f),
        };
        var hull = new System.Collections.Generic.List<Vector3>();
        RoxySupport.ConvexHull(pts, hull);
        L($"  двойная опора: точек {pts.Count} -> оболочка {hull.Count}");
        Check("центр внутри", RoxySupport.DistanceToPolygon(new Vector3(0, 0, 0), hull), 0f);
        Check("снаружи вперёд 5 см", RoxySupport.DistanceToPolygon(new Vector3(0, 0, 0.0775f + 0.05f), hull), 0.05f);
        Check("снаружи вбок 10 см", RoxySupport.DistanceToPolygon(new Vector3(0.185f + 0.10f, 0, 0), hull), 0.10f);

        // Одна нога: узкий прямоугольник под одной стопой
        var pts1 = new System.Collections.Generic.List<Vector3>
        {
            new Vector3(-0.08f, 0, -0.0775f), new Vector3(0.08f, 0, -0.0775f),
            new Vector3(0.08f, 0, 0.0775f), new Vector3(-0.08f, 0, 0.0775f),
        };
        var hull1 = new System.Collections.Generic.List<Vector3>();
        RoxySupport.ConvexHull(pts1, hull1);
        L($"  одна нога: точек {pts1.Count} -> оболочка {hull1.Count}");
        Check("ЦМ над стопой (внутри)", RoxySupport.DistanceToPolygon(new Vector3(0, 0, 0), hull1), 0f);
        Check("ЦМ между стопами (снаружи 0.125)", RoxySupport.DistanceToPolygon(new Vector3(0.125f, 0, 0), hull1), 0.045f);

        // Награда: при d=5 см exp(-20*0.05)=0.368
        L($"  награда при d=0: {Mathf.Exp(-20f * 0f):F3}; d=5 см: {Mathf.Exp(-20f * 0.05f):F3}; d=10 см: {Mathf.Exp(-20f * 0.10f):F3}");
        L("");
    }

    static void Check(string name, float got, float expect)
    {
        bool ok = Mathf.Abs(got - expect) < 0.005f;
        L($"  [{(ok ? "OK" : "FAIL")}] {name}: получили {got:F3}, ожидали {expect:F3}");
    }

    // ---------- 2. СЧЁТ НАБЛЮДЕНИЙ ----------
    static void TestObservations()
    {
        L("=== 2. СЧЁТ НАБЛЮДЕНИЙ ===");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var body = root.AddComponent<RoxyStanceAgent>();
        body.rig = root.GetComponent<RagdollRig>();
        body.muscles = root.GetComponent<RoxyMuscles>();
        body.balance = root.GetComponent<RoxyBalance>();
        body.ran19Reward = true;
        body.Initialize();
        var obs = new System.Collections.Generic.List<float>(RoxyStanceAgent.ObsSize);
        body.FillObservations(obs);
        L($"  ObsSize={RoxyStanceAgent.ObsSize}, фактически заполнено={obs.Count} {(obs.Count == RoxyStanceAgent.ObsSize ? "OK" : "FAIL")}");
        // ошибка позы: сдвигаем Neck и смотрим знак
        float before = body.RefPoseError("Neck");
        var neck = root.transform.Find("Neck");
        if (neck == null) neck = FindDeep(root.transform, "Neck");
        if (neck != null)
        {
            // кивок — поворот по X (сагитталь), как и меряет RefPoseError
            neck.localRotation = neck.localRotation * Quaternion.Euler(20f, 0, 0f);
            float after = body.RefPoseError("Neck");
            L($"  ошибка позы Neck: до {before:F3} рад, после сдвига +20° по X (кивок) {after:F3} рад " +
              $"({(Mathf.Abs(after) > Mathf.Abs(before) + 0.2f ? "OK, знак и рост верные" : "FAIL")})");
        }
        UnityEngine.Object.DestroyImmediate(body);
        L("");
    }

    // ---------- 3. НЕЙТРАЛЬНЫЙ ТЕСТ ----------
    static void TestNeutral()
    {
        L("=== 3. НЕЙТРАЛЬНЫЙ ТЕСТ: нулевая политика, скелет оседает, знаки награды ===");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var body = root.AddComponent<RoxyStanceAgent>();
        body.rig = rig; body.muscles = mus; body.balance = bal;
        body.ran19Reward = true;
        body.Initialize();
        body.enabled = false;   // не даём агенту решать; только читаем его поля
        // ВАЖНО: Initialize() ставит FixedUpdate — возвращаем Script, иначе
        // Physics.Simulate() игнорируется и тест меряет стоящую куклу.
        Physics.simulationMode = SimulationMode.Script;

        rig.SetFrozen(true); mus.PrepareForStance(); rig.ResetPose(); rig.SetFrozen(false);
        Physics.SyncTransforms();
        bal.SetStanceWidth(0.25f);
        mus.RelaxAll();
        Physics.SyncTransforms();

        int pts0 = 0, hull0 = 0;
        float d0 = 0f;
        for (int i = 0; i < 180; i++)
        {
            Physics.Simulate(1f / 60f); Physics.SyncTransforms();
            if (i == 0 || i == 59 || i == 179)
            {
                var pts = new System.Collections.Generic.List<Vector3>();
                int n = RoxySupport.CollectContacts(body, 0.06f, pts);
                var hull = new System.Collections.Generic.List<Vector3>();
                RoxySupport.ConvexHull(pts, hull);
                float d = RoxySupport.DistanceToPolygon(bal.com, hull);
                if (i == 0) { pts0 = pts.Count; hull0 = hull.Count; d0 = d; }
                L($"  t={(i + 1) / 60f:F1} с: контактов {n}, оболочка {hull.Count}, d={d:F3} м, " +
                  $"exp(-20d)={(d < 1f ? Mathf.Exp(-20f * d) : 0f):F3}, наклон {body.TiltDeg:F1}°");
            }
        }
        // ---- КОНФИГ RAN19c (сверка с промтом): печать фактических весов ----
        L("  --- КОНФИГ RAN19c (сверка с промтом) ---");
        L($"  w_post = {body.postReward:F2} (промт: 1.5) {(Mathf.Abs(body.postReward - 1.5f) < 1e-4 ? "OK" : "FAIL")}");
        L($"  k (postSharp) = {body.postSharp:F1} (промт: 3) {(Mathf.Abs(body.postSharp - 3f) < 1e-4 ? "OK" : "FAIL")}");
        L($"  supportReward = {body.supportReward:F1} (промт: 8) {(Mathf.Abs(body.supportReward - 8f) < 1e-4 ? "OK" : "FAIL")}");
        L($"  c (supportSharp) = {body.supportSharp:F0} /м (промт: 20) {(Mathf.Abs(body.supportSharp - 20f) < 1e-4 ? "OK" : "FAIL")}");
        L($"  вес головы в mean-ошибке = x2 (промт: x2), mean = (2*err_head + err_neck + err_spine)/4");
        L($"  comSpeedPenalty = {body.comSpeedPenalty:F2}, neckOmega = {body.neckOmegaPenalty:F2}, headTilt = {body.headTiltPenalty:F2}, chestTilt = {body.chestTiltPenalty:F2}");
        // доминирование: считаем balance(d) и pose(err) по фактическим весам
        float bal05 = body.supportReward * Mathf.Exp(-body.supportSharp * 0.05f);
        float bal10 = body.supportReward * Mathf.Exp(-body.supportSharp * 0.10f);
        // err по всем трём суставам = 0.2 рад, но голова x2: mean = (2*0.04 + 0.04 + 0.04)/4 = 0.04
        float meanAll = (2f * 0.2f * 0.2f + 0.2f * 0.2f + 0.2f * 0.2f) / 4f;
        float poseAll = body.postReward * Mathf.Exp(-body.postSharp * meanAll);
        float meanHeadOnly = (2f * 0.2f * 0.2f) / 4f;
        float poseHeadOnly = body.postReward * Mathf.Exp(-body.postSharp * meanHeadOnly);
        L($"  БАЛАНС: d=5 см {bal05:F2}/с; d=10 см {bal10:F2}/с");
        L($"  ПОЗА: err=0.2 по всем трём {poseAll:F2}/с; err=0.2 только по голове {poseHeadOnly:F2}/с");
        bool dom5 = bal05 > poseAll, dom10 = bal10 > poseAll;
        L("  доминирование при d=5 см: " + (dom5 ? "OK" : "FAIL") + "; при d=10 см: " +
          (dom10 ? "OK" : ("КОНФЛИКТ (баланс " + bal10.ToString("F2") + " < поза " + poseAll.ToString("F2") + ")")));
        L($"  граница доминирования: balance(d) = pose(err=.2) -> d = {Mathf.Log(body.supportReward / poseAll) / body.supportSharp:F3} м");
        UnityEngine.Object.DestroyImmediate(body);
        L("");
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
