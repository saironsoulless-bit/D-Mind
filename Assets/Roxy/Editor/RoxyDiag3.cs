// RoxyDiag3.cs  (Editor) — работают ли постуральные мышцы корпуса.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyDiag3
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Time.fixedDeltaTime = 0.005f;

        foreach (var nm in new[] { "Spine_jnt_03", "Spine1_jnt_04", "L_UpperLeg_jnt_054", "L_Shoulder_jnt_028" })
        {
            var go = GameObject.Find(nm);
            if (go == null) { Debug.Log($"Diag3: {nm} нет"); continue; }
            var ab = go.GetComponent<ArticulationBody>();
            var ms = go.GetComponents<RoxyMuscle>();
            Debug.Log($"Diag3: {nm} type={ab.jointType} dof={ab.dofCount} мышц={ms.Length} "
                      + string.Join(",", System.Array.ConvertAll(ms, m => m.axis.ToString() + "/" + m.role)));
        }

        // пытаемся согнуть позвоночник моментом по всем трём осям
        var sp = GameObject.Find("Spine1_jnt_04");
        if (sp == null) { EditorApplication.Exit(1); return; }
        var abS = sp.GetComponent<ArticulationBody>();
        foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
        {
            var dr = new ArticulationDrive();
            dr.stiffness = 4000f; dr.damping = 120f; dr.forceLimit = 1500f;
            dr.lowerLimit = -40f; dr.upperLimit = 40f; dr.target = 20f;
            if (ax == ArticulationDriveAxis.X) abS.xDrive = dr;
            else if (ax == ArticulationDriveAxis.Y) abS.yDrive = dr;
            else abS.zDrive = dr;
            for (int i = 0; i < 40; i++) Physics.Simulate(Time.fixedDeltaTime);
            Debug.Log($"Diag3: Spine1 ось={ax} q0={abS.jointPosition[0] * Mathf.Rad2Deg:F2}° "
                      + "");
            abS.xDrive = new ArticulationDrive(); abS.yDrive = new ArticulationDrive(); abS.zDrive = new ArticulationDrive();
            for (int i = 0; i < 20; i++) Physics.Simulate(Time.fixedDeltaTime);
        }
        EditorApplication.Exit(0);
    }
}