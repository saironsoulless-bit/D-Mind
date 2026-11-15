// RoxyLegsDiag.cs (Editor) — положение ног и правильная ось сгиба колена/бедра.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyLegsDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.SyncTransforms();
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        var root = GameObject.Find("Root_jnt_02");
        var hipL = GameObject.Find("L_UpperLeg_jnt_054");
        var hipR = GameObject.Find("R_UpperLeg_jnt_058");
        var kneeL = GameObject.Find("L_Knee_jnt_055");
        var kneeR = GameObject.Find("R_Knee_jnt_059");
        var toeL = GameObject.Find("L_Toe_jnt_057");
        var toeR = GameObject.Find("R_Toe_jnt_061");
        var head = GameObject.Find("Head_jnt_06");

        Debug.Log($"Legs: корень={root.transform.position} rot={root.transform.rotation.eulerAngles}");
        Debug.Log($"Legs: бедроL={hipL.transform.position} бедроR={hipR.transform.position}");
        Debug.Log($"Legs: коленоL={kneeL.transform.position} коленоR={kneeR.transform.position}");
        Debug.Log($"Legs: стопаL={toeL.transform.position} стопаR={toeR.transform.position}");
        Debug.Log($"Legs: голова={head.transform.position}");

        // ноги СКРЕЩЕНЫ? сравниваем X стоп и бедёр
        float hipDX = hipR.transform.position.x - hipL.transform.position.x;
        float toeDX = toeR.transform.position.x - toeL.transform.position.x;
        Debug.Log($"Legs: бедроΔX={hipDX:F3} стопаΔX={toeDX:F3} → " +
                  $"{(Mathf.Sign(hipDX) == Mathf.Sign(toeDX) ? "НОГИ ПАРАЛЛЕЛЬНЫ ✓" : "НОГИ СКРЕЩЕНЫ ✗ X-образно")}");
        Debug.Log($"Legs: стопаL.z={toeL.transform.position.z:F3} стопаR.z={toeR.transform.position.z:F3} " +
                  $"(разница по глубине {Mathf.Abs(toeL.transform.position.z - toeR.transform.position.z):F3})");

        // ── ось сгиба: двигаем каждую ось, смотрим в МИРЕ куда идёт голень ──
        CheckFlex("колено L", kneeL, "L_Knee_jnt_055");
        CheckFlex("колено R", kneeR, "R_Knee_jnt_059");
        CheckFlex("бедро L", hipL, "L_UpperLeg_jnt_054");

        EditorApplication.Exit(0);
    }

    static void CheckFlex(string label, GameObject j, string nm)
    {
        var ab = j.GetComponent<ArticulationBody>();
        if (ab == null || j.transform.childCount == 0) { Debug.Log($"Legs: {label} нет"); return; }

        // направление тела (от стоп к голове) — «вверх» тела
        var root = GameObject.Find("Root_jnt_02").transform;
        Vector3 bodyUp = (GameObject.Find("Head_jnt_06").transform.position -
                          GameObject.Find("L_Toe_jnt_057").transform.position).normalized;
        // направление «вперёд» тела = up × (бедроR − бедроL)... грубо: перпендикуляр
        Vector3 hipAxis = (GameObject.Find("R_UpperLeg_jnt_058").transform.position -
                           GameObject.Find("L_UpperLeg_jnt_054").transform.position).normalized;
        Vector3 bodyFwd = Vector3.Cross(bodyUp, hipAxis).normalized;

        Debug.Log($"Legs: {label} тело up={bodyUp:F2} fwd={bodyFwd:F2} hipAxis={hipAxis:F2}");

        var child = j.transform.GetChild(0);
        Vector3 p0 = child.position;

        foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
        {
            var d = ax == ArticulationDriveAxis.X ? ab.xDrive : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;
            float lo = d.lowerLimit, hi = d.upperLimit, rest = d.target;

            // обнулить все
            Zero(ab);
            for (int i = 0; i < 20; i++) Physics.Simulate(Time.fixedDeltaTime);
            p0 = child.position;

            var dd = ax == ArticulationDriveAxis.X ? ab.xDrive : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;
            dd.stiffness = 8000f; dd.damping = 200f; dd.forceLimit = 2000f;
            dd.target = Mathf.Clamp(hi - 10f, lo, hi);   // к верхнему концу
            if (ax == ArticulationDriveAxis.X) ab.xDrive = dd; else if (ax == ArticulationDriveAxis.Y) ab.yDrive = dd; else ab.zDrive = dd;

            for (int i = 0; i < 50; i++) Physics.Simulate(Time.fixedDeltaTime);
            Vector3 delta = child.position - p0;

            float fwd = Vector3.Dot(delta, bodyFwd);      // вперёд
            float up = Vector3.Dot(delta, bodyUp);        // вверх
            float side = Vector3.Dot(delta, hipAxis);     // вбок

            Debug.Log($"Legs:   {label} {ax} [{lo:F0};{hi:F0}] → " +
                      $"вперёд={fwd:+0.00;-0.00} вверх={up:+0.00;-0.00} вбок={side:+0.00;-0.00} " +
                      $"{(Mathf.Abs(fwd) > Mathf.Abs(side) && Mathf.Abs(fwd) > Mathf.Abs(up) ? "← САГИТТАЛЬНАЯ ✓" : "")}");

            Zero(ab);
            for (int i = 0; i < 20; i++) Physics.Simulate(Time.fixedDeltaTime);
        }
    }

    static void Zero(ArticulationBody ab)
    {
        ab.xDrive = C(ab.xDrive); ab.yDrive = C(ab.yDrive); ab.zDrive = C(ab.zDrive);
    }
    static ArticulationDrive C(ArticulationDrive d)
    {
        d.stiffness = 0f; d.damping = 0f; d.forceLimit = 0f; return d;
    }
}