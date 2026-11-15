// RoxyJointTypes.cs (Editor) — какие типы суставов реально в сцене.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyJointTypes
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        var root = GameObject.Find("Root_jnt_02");
        if (root == null) { Debug.Log("JT: нет корня"); EditorApplication.Exit(1); return; }

        var seen = new System.Collections.Generic.Dictionary<string, int>();
        int xDriveNonZero = 0, targetNonZero = 0;
        foreach (var ab in root.GetComponentsInChildren<ArticulationBody>())
        {
            string k = ab.jointType.ToString();
            seen[k] = seen.TryGetValue(k, out var v) ? v + 1 : 1;
            if (ab.xDrive.stiffness > 0f) xDriveNonZero++;
            if (Mathf.Abs(ab.xDrive.target) > 0.01f) targetNonZero++;
        }
        foreach (var kv in seen) Debug.Log($"JT: {kv.Key} = {kv.Value}");
        Debug.Log($"JT: xDrive.stiffness>0 у {xDriveNonZero} тел, target!=0 у {targetNonZero}");

        // конкретные кости
        foreach (var nm in new[] { "Root_jnt_02", "Spine_jnt_03", "L_UpperLeg_jnt_054", "L_Knee_jnt_055", "L_Ankle_jnt_056" })
        {
            var go = GameObject.Find(nm);
            if (go == null) { Debug.Log($"JT: {nm} НЕТ"); continue; }
            var ab = go.GetComponent<ArticulationBody>();
            Debug.Log($"JT: {nm} тип={ab.jointType} dof={ab.dofCount} "
                      + $"x=[{ab.xDrive.lowerLimit:F1};{ab.xDrive.upperLimit:F1}] tgt={ab.xDrive.target:F1} "
                      + $"stiff={ab.xDrive.stiffness:F0} | y=[{ab.yDrive.lowerLimit:F1};{ab.yDrive.upperLimit:F1}] tgt={ab.yDrive.target:F1} "
                      + $"| z=[{ab.zDrive.lowerLimit:F1};{ab.zDrive.upperLimit:F1}] tgt={ab.zDrive.target:F1}");
        }
        EditorApplication.Exit(0);
    }
}