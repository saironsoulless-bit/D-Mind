// RoxyFingerLock.cs (Editor) — что реально задано у основания пальца.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyFingerLock
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);

        foreach (var nm in new[] { "L_IndexA_jnt_036", "L_MiddleA_jnt_034", "L_ThumbA_jnt_038",
                                   "L_Wrist_jnt_030" })
        {
            var go = GameObject.Find(nm);
            if (go == null) { Debug.Log($"FL: {nm} нет"); continue; }
            var ab = go.GetComponent<ArticulationBody>();

            Debug.Log($"FL: === {nm} тип={ab.jointType} dof={ab.dofCount} ===");
            Debug.Log($"FL:   twistLock={ab.twistLock} swingYLock={ab.swingYLock} swingZLock={ab.swingZLock}");
            Debug.Log($"FL:   xDrive [{ab.xDrive.lowerLimit:F0};{ab.xDrive.upperLimit:F0}] stiff={ab.xDrive.stiffness:F0}");
            Debug.Log($"FL:   yDrive [{ab.yDrive.lowerLimit:F0};{ab.yDrive.upperLimit:F0}] stiff={ab.yDrive.stiffness:F0}");
            Debug.Log($"FL:   zDrive [{ab.zDrive.lowerLimit:F0};{ab.zDrive.upperLimit:F0}] stiff={ab.zDrive.stiffness:F0}");
        }
        EditorApplication.Exit(0);
    }
}