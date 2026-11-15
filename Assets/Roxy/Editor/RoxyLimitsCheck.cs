// RoxyLimitsCheck.cs (Editor) — лимиты в РАБОЧЕЙ сцене RagdollScene.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyLimitsCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);

        string[] names = {
            "L_Knee_jnt_055","R_Knee_jnt_059","L_Elbow_jnt_029","R_Elbow_jnt_043",
            "L_UpperLeg_jnt_054","R_UpperLeg_jnt_058","L_Shoulder_jnt_028",
            "L_Wrist_jnt_030","L_Ankle_jnt_056","Neck_jnt_05","Spine_jnt_03",
            "Head_jnt_06","Jaw_jnt_07","TailBase_jnt_062",
            "L_IndexA_jnt_036","L_MiddleA_jnt_034","L_ThumbA_jnt_038" };

        foreach (var nm in names)
        {
            var go = GameObject.Find(nm);
            if (go == null) { Debug.Log($"LIM: {nm} НЕТ"); continue; }
            var ab = go.GetComponent<ArticulationBody>();
            if (ab == null) { Debug.Log($"LIM: {nm} без ArticulationBody"); continue; }

            Debug.Log($"LIM: {nm,-22} X=[{ab.xDrive.lowerLimit:F0};{ab.xDrive.upperLimit:F0}] " +
                      $"Y=[{ab.yDrive.lowerLimit:F0};{ab.yDrive.upperLimit:F0}] " +
                      $"Z=[{ab.zDrive.lowerLimit:F0};{ab.zDrive.upperLimit:F0}] " +
                      $"stiff={ab.xDrive.stiffness:F0}/{ab.yDrive.stiffness:F0}/{ab.zDrive.stiffness:F0} " +
                      $"locks t={ab.twistLock} y={ab.swingYLock} z={ab.swingZLock}");
        }
        EditorApplication.Exit(0);
    }
}