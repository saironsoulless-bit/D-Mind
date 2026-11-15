// RoxyJointCheck.cs (Editor) — держат ли CharacterJoint ограничители.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyJointCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.02f;

        var root = GameObject.Find("Root_jnt_02");
        var rbs = root.GetComponentsInChildren<Rigidbody>();
        Debug.Log($"JC: Rigidbody={rbs.Length}, CharacterJoint={root.GetComponentsInChildren<CharacterJoint>().Length}");

        // углы ключевых суставов за 5 секунд падения
        var watch = new[] { "L_Knee_jnt_055", "R_Knee_jnt_059", "L_Elbow_jnt_029",
                            "L_IndexA_jnt_036", "L_MiddleA_jnt_034", "Head_jnt_06", "Jaw_jnt_07" };
        var maxAng = new System.Collections.Generic.Dictionary<string, float>();
        foreach (var w in watch) maxAng[w] = 0f;

        float maxSpeed = 0f;
        for (int s = 0; s < 250; s++)   // 5 секунд
        {
            Physics.Simulate(Time.fixedDeltaTime);
            foreach (var rb in rbs)
            {
                float v = rb.velocity.magnitude;
                if (v > maxSpeed) maxSpeed = v;
            }
            foreach (var w in watch)
            {
                var go = GameObject.Find(w);
                if (go == null) continue;
                var t = go.transform;
                // угол отклонения от родителя
                if (t.parent != null)
                {
                    float a = Quaternion.Angle(t.rotation, t.parent.rotation);
                    if (a > maxAng[w]) maxAng[w] = a;
                }
            }
        }

        Debug.Log($"JC: тазY={root.transform.position.y:F3} upY={root.transform.up.y:F3} макс скорость={maxSpeed:F1} м/с");
        foreach (var w in watch)
            Debug.Log($"JC: {w,-22} макс отклонение от родителя={maxAng[w]:F0}°");

        // габарит — не разлетелось ли
        Bounds b = new Bounds(root.transform.position, Vector3.zero);
        bool first = true;
        foreach (var rb in rbs)
        {
            if (first) { b = new Bounds(rb.transform.position, Vector3.zero); first = false; }
            else b.Encapsulate(rb.transform.position);
        }
        Debug.Log($"JC: габарит по костям={b.size} (норма ~1.7×0.5×2.0)");

        EditorApplication.Exit(0);
    }
}