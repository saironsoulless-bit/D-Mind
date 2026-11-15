// RoxyKneeTailDiag.cs (Editor) — измеряю КАКАЯ ось реально гнёт колено и что с хвостом.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyKneeTailDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Physics.SyncTransforms();
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        // базис тела
        Vector3 hips = (GameObject.Find("L_UpperLeg_jnt_054").transform.position +
                        GameObject.Find("R_UpperLeg_jnt_058").transform.position) * 0.5f;
        Vector3 headP = GameObject.Find("Head_jnt_06").transform.position;
        Vector3 footL = GameObject.Find("L_Toe_jnt_057").transform.position;
        Vector3 bodyUp = (headP - footL).normalized;
        Vector3 side = (GameObject.Find("R_UpperLeg_jnt_058").transform.position -
                        GameObject.Find("L_UpperLeg_jnt_054").transform.position).normalized;
        Vector3 fwd = Vector3.Cross(bodyUp, side).normalized;

        foreach (var nm in new[] { "L_Knee_jnt_055", "R_Knee_jnt_059", "L_Elbow_jnt_029", "R_Elbow_jnt_043",
                                   "TailBase_jnt_062", "TailC_jnt_064" })
        {
            var go = GameObject.Find(nm);
            if (go == null || go.transform.childCount == 0) { Debug.Log($"KD: {nm} нет"); continue; }
            var ab = go.GetComponent<ArticulationBody>();
            var child = go.transform.GetChild(0);

            Debug.Log($"KD: === {nm} === доки: twist={ab.twistLock} swingY={ab.swingYLock} swingZ={ab.swingZLock}");

            foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
            {
                var d = ax == ArticulationDriveAxis.X ? ab.xDrive : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;
                float lo = d.lowerLimit, hi = d.upperLimit;
                Vector3 p0 = child.position;

                // толкаем к верхнему пределу
                var dd = d;
                dd.stiffness = 12000f; dd.damping = 400f; dd.forceLimit = 3000f;
                dd.target = Mathf.Clamp((lo + hi) * 0.5f + (hi - lo) * 0.4f, lo, hi);
                if (ax == ArticulationDriveAxis.X) ab.xDrive = dd;
                else if (ax == ArticulationDriveAxis.Y) ab.yDrive = dd;
                else ab.zDrive = dd;

                for (int i = 0; i < 60; i++) Physics.Simulate(Time.fixedDeltaTime);
                Vector3 delta = child.position - p0;
                float f = Vector3.Dot(delta, fwd);
                float s = Vector3.Dot(delta, side);
                float u = Vector3.Dot(delta, bodyUp);

                string kind = Mathf.Abs(f) > Mathf.Abs(s) * 1.5f && Mathf.Abs(f) > 0.02f ? "СГИБ"
                            : Mathf.Abs(s) > 0.02f ? "в БОК"
                            : Mathf.Abs(u) > 0.02f ? "вверх/вниз"
                            : (Mathf.Abs(hi - lo) < 3f ? "ЗАБЛОКИРОВАНА" : "почти не двигает");

                Debug.Log($"KD:   {ax} [{lo:F0};{hi:F0}] → fwd={f:+0.00;-0.00} side={s:+0.00;-0.00} up={u:+0.00;-0.00}  {kind}");

                // откат
                var r = d;
                if (ax == ArticulationDriveAxis.X) ab.xDrive = r;
                else if (ax == ArticulationDriveAxis.Y) ab.yDrive = r;
                else ab.zDrive = r;
                Physics.SyncTransforms();
                for (int i = 0; i < 30; i++) Physics.Simulate(Time.fixedDeltaTime);
            }
        }
        EditorApplication.Exit(0);
    }
}