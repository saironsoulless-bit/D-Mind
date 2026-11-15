// RoxyFingerWorld.cs (Editor) — ПРАВИЛЬНЫЙ замер пальцев: угол в МИРЕ.
//
// Почему не jointPosition: для сферического сустава Unity хранит поворот
// в СВОЁМ порядке осей (swing/twist), а не в X/Y/Z. Поэтому «259°» могло быть
// артефактом чтения. Здесь меряем угол МЕЖДУ костью и её родителем в мире —
// это то, что реально видно глазами.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyFingerWorld
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.02f;

        var watch = new[] {
            "L_IndexA_jnt_036","L_IndexB_jnt_037","L_MiddleA_jnt_034","L_MiddleB_jnt_035",
            "L_PinkyA_jnt_032","L_ThumbA_jnt_038",
            "L_Knee_jnt_055","L_Elbow_jnt_029","Neck_jnt_05","Jaw_jnt_07" };
        var maxWorld = new System.Collections.Generic.Dictionary<string, float>();
        foreach (var w in watch) maxWorld[w] = 0f;

        for (int s = 0; s < 250; s++)   // 5 сек падения
        {
            Physics.Simulate(Time.fixedDeltaTime);

            foreach (var w in watch)
            {
                var go = GameObject.Find(w);
                if (go == null || go.transform.parent == null) continue;
                // РЕАЛЬНЫЙ угол между костью и родителем (в мире)
                float a = Quaternion.Angle(go.transform.rotation, go.transform.parent.rotation);
                if (a > maxWorld[w]) maxWorld[w] = a;
            }
        }

        Debug.Log($"FW: === РЕАЛЬНЫЕ углы за 5 с падения (в мире) ===");
        foreach (var w in watch)
        {
            var go = GameObject.Find(w);
            var ab = go != null ? go.GetComponent<ArticulationBody>() : null;

            // какой предел разрешён (сумма лимитов drive)
            float lim = 180f;
            if (ab != null)
            {
                float lx = Mathf.Max(Mathf.Abs(ab.xDrive.lowerLimit), Mathf.Abs(ab.xDrive.upperLimit));
                float ly = Mathf.Max(Mathf.Abs(ab.yDrive.lowerLimit), Mathf.Abs(ab.yDrive.upperLimit));
                float lz = Mathf.Max(Mathf.Abs(ab.zDrive.lowerLimit), Mathf.Abs(ab.zDrive.upperLimit));
                // для сферического: максимальный конус = максимальный из двух swing
                lim = Mathf.Max(Mathf.Min(lx + ly, 180f), lz);
                lim = Mathf.Min(lim, 180f);
            }

            string verdict = maxWorld[w] <= lim + 20f ? "✓ в пределах"
                           : maxWorld[w] <= lim + 60f ? "~ близко к пределу"
                           : "✗ ВЫВЁРТЫВАЕТСЯ";
            Debug.Log($"FW: {w,-22} реальный угол={maxWorld[w]:F0}° предел≈{lim:F0}° {verdict}");
        }

        // что реально у пальцев с коллайдерами
        Debug.Log("FW: === коллайдеры пальцев ===");
        foreach (var w in new[] { "L_IndexA_jnt_036", "L_IndexB_jnt_037", "L_MiddleA_jnt_034", "L_ThumbA_jnt_038" })
        {
            var go = GameObject.Find(w);
            if (go == null) { Debug.Log($"FW:   {w} нет"); continue; }
            var c = go.GetComponent<Collider>();
            Debug.Log($"FW:   {w} коллайдер={(c != null ? c.GetType().Name : "НЕТ")} " +
                      $"{(c != null ? $"bounds размер={c.bounds.size}" : "")}");
        }

        EditorApplication.Exit(0);
    }
}