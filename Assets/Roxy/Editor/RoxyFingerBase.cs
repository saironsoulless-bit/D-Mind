// RoxyFingerBase.cs (Editor) — 1) сталкиваются ли пальцы друг с другом
// 2) выходит ли основание пальца за лимиты при симуляции.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyFingerBase
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);

        // ── 1. КОЛЛИЗИИ МЕЖДУ ПАЛЬЦАМИ ──
        string[] A = { "L_IndexA_jnt_036", "L_MiddleA_jnt_034", "L_PinkyA_jnt_032", "L_ThumbA_jnt_038" };
        var cols = new System.Collections.Generic.List<(string, Collider)>();
        foreach (var n in A)
        {
            var go = GameObject.Find(n);
            var c = go != null ? go.GetComponent<Collider>() : null;
            if (c != null) cols.Add((n, c));
        }
        Debug.Log($"FB: === коллизии пальцев (родитель у всех: " +
                  $"{(cols.Count > 0 ? cols[0].Item2.transform.parent.name : "?")}) ===");
        int ignored = 0;
        for (int i = 0; i < cols.Count; i++)
            for (int j = i + 1; j < cols.Count; j++)
            {
                bool ig = Physics.GetIgnoreCollision(cols[i].Item2, cols[j].Item2);
                if (ig) ignored++;
                Debug.Log($"FB: {cols[i].Item1} ↔ {cols[j].Item1} игнор={ig} " +
                          $"{(ig ? "← ПРОХОДЯТ СКВОЗЬ" : "сталкиваются ✓")}");
            }
        Debug.Log($"FB: ИТОГ игнорируемых пар пальцев: {ignored}");

        // ── 2. ОСНОВАНИЕ ПАЛЬЦА: выходит ли за лимиты ──
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.02f;

        var watch = new[] { "L_IndexA_jnt_036", "L_MiddleA_jnt_034", "L_PinkyA_jnt_032" };
        var maxAbs = new System.Collections.Generic.Dictionary<string, float>();
        foreach (var w in watch) maxAbs[w] = 0f;

        for (int s = 0; s < 150; s++)   // 3 секунды падения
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
                if (m > maxAbs[w]) maxAbs[w] = m;
            }
        }

        foreach (var w in watch)
        {
            var go = GameObject.Find(w);
            var ab = go != null ? go.GetComponent<ArticulationBody>() : null;
            if (ab == null) continue;
            float lim = Mathf.Max(Mathf.Abs(ab.xDrive.lowerLimit), Mathf.Abs(ab.xDrive.upperLimit));
            lim = Mathf.Max(lim, Mathf.Abs(ab.yDrive.lowerLimit));
            lim = Mathf.Max(lim, Mathf.Abs(ab.yDrive.upperLimit));
            lim = Mathf.Max(lim, Mathf.Abs(ab.zDrive.lowerLimit));
            lim = Mathf.Max(lim, Mathf.Abs(ab.zDrive.upperLimit));
            Debug.Log($"FB: {w,-22} макс угол={maxAbs[w]:F0}° при лимите {lim:F0}° " +
                      $"{(maxAbs[w] <= lim + 15f ? "✓ в пределах" : "✗ ВЫХОДИТ (шарнир свободен)")}");
        }

        EditorApplication.Exit(0);
    }
}