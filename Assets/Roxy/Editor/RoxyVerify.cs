// RoxyVerify.cs (Editor) — проверка: меш каждой кости рядом со своей костью.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyVerify
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");

        var keys = new[] {
            "Head_jnt_06", "Jaw_jnt_07", "Neck_jnt_05",
            "L_Shoulder_jnt_028", "L_Elbow_jnt_029", "L_Wrist_jnt_030",
            "R_Shoulder_jnt_042", "R_Elbow_jnt_043", "R_Wrist_jnt_044",
            "L_UpperLeg_jnt_054", "L_Knee_jnt_055", "L_Toe_jnt_057",
            "R_UpperLeg_jnt_058", "R_Knee_jnt_059", "R_Toe_jnt_061",
            "Spine1_jnt_04", "Root_jnt_02"
        };

        int bad = 0;
        foreach (var nm in keys)
        {
            var t = GameObject.Find(nm);
            if (t == null) { Debug.Log($"Verify: {nm} НЕТ"); bad++; continue; }
            var mf = t.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { Debug.Log($"Verify: {nm} без меша"); continue; }

            var m = t.transform.localToWorldMatrix;
            var v = mf.sharedMesh.vertices;
            Vector3 c = Vector3.zero;
            for (int i = 0; i < v.Length; i++) c += m.MultiplyPoint3x4(v[i]);
            c /= Mathf.Max(v.Length, 1);

            // «радиус» меша = среднее расстояние вершин от центра
            float r = 0f;
            for (int i = 0; i < v.Length; i += 5) r += Vector3.Distance(m.MultiplyPoint3x4(v[i]), c);
            r /= Mathf.Max(v.Length / 5, 1);

            float d = Vector3.Distance(t.transform.position, c);
            bool ok = d < r * 1.6f;
            if (!ok) bad++;
            Debug.Log($"Verify: {nm,-22} кость={t.transform.position.ToString("F2")} " +
                      $"мешцентр={c.ToString("F2")} отступ={d:F2} радиус={r:F2} {(ok ? "OK" : "<-- ПЛОХО")}");
        }
        Debug.Log($"Verify: ИТОГ плохих={bad}");
        EditorApplication.Exit(0);
    }
}