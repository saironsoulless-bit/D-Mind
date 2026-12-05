using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// РАБОТАЮТ ЛИ ЛОДЫЖКИ И КОЛЕНИ.
///
/// Заказчик: «она работает будто только тазом и мышцами кора (вбок),
/// топчется с ноги на ногу, высоко наклоняя таз».
///
/// Проверяем числом: насколько РЕАЛЬНО двигаются углы голеностопа, колена
/// и бедра за 10 секунд стойки. Если голеностоп и колено почти не двигаются —
/// значит регулятор ими не управляет, и вся работа идёт через таз.
/// </summary>
public static class RoxyJointMotionProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/joint_motion.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Работа суставов")]
    public static void Run()
    {
        R.Clear();
        Line($"# РАБОТА СУСТАВОВ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();
        var hips = Find(root, "Hips");

        rig.SetFrozen(true);
        bal.enabledBalance = true;
        bal.useDirectTorque = true;
        bal.ankleGain = 1f;
        bal.hipGain = 1f;
        bal.weightLeft = 0.5f;
        bal.hipSideGain = -1.6f;
        bal.hipSideDamping = -0.35f;
        bal.SetStanceWidth(0.17f);
        bal.MeasureGroundTilt();
        bal.ResetState();
        mus.PrepareForStance();
        rig.SetFrozen(false);
        Physics.SyncTransforms();

        // собираем углы суставов покадрово
        var names = new[] { "Left Foot", "Right Foot", "Left Knee", "Right Knee",
                            "Left leg", "Right leg", "Spine", "Chest" };
        var joints = new Dictionary<string, ConfigurableJoint>();
        var restRot = new Dictionary<string, Quaternion>();
        foreach (var n in names)
        {
            var t = Find(root, n);
            if (t == null) continue;
            var j = t.GetComponent<ConfigurableJoint>();
            if (j == null) continue;
            joints[n] = j;
            restRot[n] = t.localRotation;
        }

        var minAng = names.ToDictionary(n => n, n => 999f);
        var maxAng = names.ToDictionary(n => n, n => -999f);
        var sumAbs = names.ToDictionary(n => n, n => 0f);

        // также замер «топтания»: подъём стоп
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        float footL0 = lf.position.y, footR0 = rf.position.y;
        float maxLiftL = 0f, maxLiftR = 0f;
        float hipX0 = hips.position.x;
        float maxHipTilt = 0f;

        int frames = 600;
        for (int i = 0; i < frames; i++)
        {
            bal.Step(1f / 60f);
            Physics.Simulate(1f / 60f);
            Physics.SyncTransforms();

            foreach (var kv in joints)
            {
                // угол отклонения от позы покоя
                float a = Quaternion.Angle(kv.Value.transform.localRotation, restRot[kv.Key]);
                if (a < minAng[kv.Key]) minAng[kv.Key] = a;
                if (a > maxAng[kv.Key]) maxAng[kv.Key] = a;
                sumAbs[kv.Key] += a;
            }

            maxLiftL = Mathf.Max(maxLiftL, lf.position.y - footL0);
            maxLiftR = Mathf.Max(maxLiftR, rf.position.y - footR0);
            maxHipTilt = Mathf.Max(maxHipTilt, Mathf.Abs(hips.position.x - hipX0));
        }

        Line("");
        Line("=== АМПЛИТУДА СУСТАВОВ ЗА 10 С ===");
        Line($"{"сустав",-12} | {"мин",6} | {"макс",6} | {"средн",6} | вердикт");
        foreach (var n in names)
        {
            if (!joints.ContainsKey(n)) continue;
            float avg = sumAbs[n] / frames;
            string verdict;
            if (maxAng[n] < 1.5f) verdict = "НЕ ДВИГАЕТСЯ";
            else if (maxAng[n] < 4f) verdict = "почти стоит";
            else if (maxAng[n] > 40f) verdict = "сильно болтает";
            else verdict = "работает";
            Line($"{n,-12} | {minAng[n],6:F1} | {maxAng[n],6:F1} | {avg,6:F1} | {verdict}");
        }

        Line("");
        Line("=== ТОПТАНИЕ И ТАЗ ===");
        Line($"  подъём стопы L: макс {maxLiftL * 100:F1} см");
        Line($"  подъём стопы R: макс {maxLiftR * 100:F1} см");
        Line($"  смещение таза вбок: макс {maxHipTilt * 100:F1} см");
        Line($"  итог: таз {100f * hips.position.y / (hips.position.y + 0.001f):F0}%");

        // проверить, меняются ли команды в контроллере
        Line("");
        Line("=== КОМАНДЫ РЕГУЛЯТОРА ===");
        Line($"  голеностоп L: {bal.ankleCmdL:F2}°  R: {bal.ankleCmdR:F2}°");
        Line($"  бедро сагитталь: {bal.hipCmdL:F2}°");
        Line($"  hipSideGain: {bal.hipSideGain}, hipSideDamping: {bal.hipSideDamping}");
        Line($"  ankleGain: {bal.ankleGain}, hipGain: {bal.hipGain}");
        Line($"  maxAnkleDeg: {bal.maxAnkleDeg}, maxHipDeg: {bal.maxHipDeg}");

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