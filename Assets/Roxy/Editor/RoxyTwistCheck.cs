// RoxyTwistCheck.cs (Editor) — реальные углы скрутки голени/кисти/челюсти.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyTwistCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;

        var root = GameObject.Find("Root_jnt_02");
        var watch = new[] { "L_Ankle_jnt_056", "R_Ankle_jnt_060", "L_Wrist_jnt_030", "R_Wrist_jnt_044",
                            "Jaw_jnt_07", "L_Knee_jnt_055", "R_Knee_jnt_059" };

        // максимум угла за прогон
        var maxAng = new System.Collections.Generic.Dictionary<string, float>();
        foreach (var w in watch) maxAng[w] = 0f;

        for (int s = 0; s < 800; s++)
        {
            Physics.Simulate(Time.fixedDeltaTime);
            foreach (var w in watch)
            {
                var go = GameObject.Find(w);
                if (go == null) continue;
                var ab = go.GetComponent<ArticulationBody>();
                if (ab == null || ab.dofCount == 0) continue;
                var jp = ab.jointPosition;
                float m = 0f;
                for (int i = 0; i < jp.dofCount; i++) m = Mathf.Max(m, Mathf.Abs(jp[i] * Mathf.Rad2Deg));
                if (m > maxAng[w]) maxAng[w] = m;
            }
        }

        foreach (var w in watch)
        {
            var go = GameObject.Find(w);
            var ab = go != null ? go.GetComponent<ArticulationBody>() : null;
            string lim = ab != null && ab.dofCount > 0
                ? $"X[{ab.xDrive.lowerLimit:F0};{ab.xDrive.upperLimit:F0}] Y[{ab.yDrive.lowerLimit:F0};{ab.yDrive.upperLimit:F0}] Z[{ab.zDrive.lowerLimit:F0};{ab.zDrive.upperLimit:F0}]"
                : "-";
            float norm = w.Contains("Knee") || w.Contains("Elbow") ? 150f
                       : w.Contains("Ankle") ? 60f
                       : w.Contains("Wrist") ? 95f
                       : w.Contains("Jaw") ? 50f : 180f;
            Debug.Log($"Twist: {w,-22} макс угол={maxAng[w]:F0}° (норма человека ~{norm:F0}°) " +
                      $"{(maxAng[w] <= norm + 15f ? "✓" : "✗ ПРЕВЫШЕН")} лимиты {lim}");
        }
        EditorApplication.Exit(0);
    }
}