using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРАВИЛЬНЫЙ КАНАЛ ANKLE STRATEGY.
///
/// Момент к СТОПЕ уводит её в отрыв (замер: подъём 16-51 см) — стопа
/// свободна, и момент просто раскручивает её.
///
/// Человек ловит равновесие иначе: голеностопный сустав создаёт момент
/// МЕЖДУ стопой и голенью. Чтобы это работало физически, надо прикладывать
/// ПАРУ сил: +момент к голени и −момент к стопе. Тогда стопа остаётся
/// прижатой, а тело получает восстанавливающий момент.
///
/// Проверяем три канала:
///   A. момент к голени (пару к стопе не даём)
///   B. пара: +к голени, −к стопе (правильная пара)
///   C. момент к тазу
/// </summary>
public static class RoxyPairProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/pair_probe.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Пара сил голень-стопа")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПАРА СИЛ  {DateTime.Now:HH:mm:ss}");
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        Line("");
        Line("канал | момент | таз % | наклон кон | макс | подъём стопы");

        foreach (var (name, mode) in new[] {
            ("A. к голени", 0),
            ("B. пара голень/стопа", 1),
            ("C. к тазу", 2) })
        {
            foreach (float tq in new[] { 0f, 60f, -60f, 150f, -150f })
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var root = GameObject.Find("ROXY_MASTER");
                var rig = root.GetComponent<RagdollRig>();
                var mus = root.GetComponent<RoxyMuscles>();
                var bal = root.GetComponent<RoxyBalance>();
                rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

                var hips = Find(root, "Hips");
                var lf = Find(root, "Left Foot");
                var rf = Find(root, "Right Foot");
                var lk = Find(root, "Left Knee");
                var rk = Find(root, "Right Knee");

                rig.SetFrozen(true);
                mus.PrepareForStance();
                bal.enabledBalance = false;
                bal.useDirectTorque = false;
                bal.ResetState();
                rig.SetFrozen(false);
                Physics.SyncTransforms();

                var lfrb = lf.GetComponent<Rigidbody>();
                var rfrb = rf.GetComponent<Rigidbody>();
                var lkrb = lk != null ? lk.GetComponent<Rigidbody>() : null;
                var rkrb = rk != null ? rk.GetComponent<Rigidbody>() : null;
                var hrb = hips.GetComponent<Rigidbody>();

                float h0 = hips.position.y;
                float foot0 = lf.position.y;
                float maxTilt = 0f, maxLift = 0f;

                for (int i = 0; i < 300; i++)
                {
                    if (mode == 0 && lkrb != null)
                    {
                        lkrb.WakeUp(); rkrb.WakeUp();
                        lkrb.AddTorque(Vector3.right * tq, ForceMode.Force);
                        rkrb.AddTorque(Vector3.right * tq, ForceMode.Force);
                    }
                    else if (mode == 1 && lkrb != null)
                    {
                        lkrb.WakeUp(); rkrb.WakeUp();
                        lfrb.WakeUp(); rfrb.WakeUp();
                        lkrb.AddTorque(Vector3.right * tq, ForceMode.Force);
                        rkrb.AddTorque(Vector3.right * tq, ForceMode.Force);
                        lfrb.AddTorque(Vector3.right * -tq, ForceMode.Force);
                        rfrb.AddTorque(Vector3.right * -tq, ForceMode.Force);
                    }
                    else if (mode == 2)
                    {
                        hrb.WakeUp();
                        hrb.AddTorque(Vector3.right * tq, ForceMode.Force);
                    }

                    Physics.Simulate(1f / 60f);
                    Physics.SyncTransforms();
                    bal.Step(1f / 60f);
                    maxTilt = Mathf.Max(maxTilt, Mathf.Abs(bal.tiltFwdDeg));
                    maxLift = Mathf.Max(maxLift, lf.position.y - foot0);
                }

                float pct = 100f * hips.position.y / Mathf.Max(1e-4f, h0);
                Line($"{name,-22} | {tq,6:F0} | {pct,5:F0} | {bal.tiltFwdDeg,10:F1}° | " +
                     $"{maxTilt,5:F1}° | {maxLift * 100,8:F1} см");
            }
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