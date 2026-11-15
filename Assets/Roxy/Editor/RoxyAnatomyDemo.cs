// RoxyAnatomyDemo.cs (Editor) — наглядная проверка анатомии: гнём каждую группу.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyAnatomyDemo
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;          // без гравитации
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Time.fixedDeltaTime = 0.005f;
        Physics.SyncTransforms();

        // (кость, ось, градусы, ожидание)
        Test("колено L", "L_Knee_jnt_055", ArticulationDriveAxis.X, -120f, "назад (пятка к ягодице)");
        Test("колено R", "R_Knee_jnt_059", ArticulationDriveAxis.X, -120f, "назад");
        Test("локоть L", "L_Elbow_jnt_029", ArticulationDriveAxis.X, -120f, "сгиб");
        Test("бедро L", "L_UpperLeg_jnt_054", ArticulationDriveAxis.X, 90f, "вперёд (колено вверх)");
        Test("плечо L", "L_Shoulder_jnt_028", ArticulationDriveAxis.Z, 90f, "поднять руку");
        Test("шея", "Neck_jnt_05", ArticulationDriveAxis.X, 30f, "наклон");
        Test("спина", "Spine_jnt_03", ArticulationDriveAxis.X, 25f, "наклон вперёд");

        EditorApplication.Exit(0);
    }

    static void Test(string label, string boneName, ArticulationDriveAxis ax, float deg, string expect)
    {
        var go = GameObject.Find(boneName);
        if (go == null) { Debug.Log($"Anat: {label} — НЕТ"); return; }
        var ab = go.GetComponent<ArticulationBody>();
        var child = go.transform.childCount > 0 ? go.transform.GetChild(0) : null;
        if (child == null) { Debug.Log($"Anat: {label} — нет ребёнка"); return; }

        // сброс
        ab.xDrive = R(ab.xDrive); ab.yDrive = R(ab.yDrive); ab.zDrive = R(ab.zDrive);
        Physics.SyncTransforms();
        for (int i = 0; i < 20; i++) Physics.Simulate(Time.fixedDeltaTime);
        Vector3 p0 = child.position;

        var d = ax == ArticulationDriveAxis.X ? ab.xDrive : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;
        d.stiffness = 8000f; d.damping = 200f; d.forceLimit = 2000f;
        d.target = Mathf.Clamp(deg, d.lowerLimit, d.upperLimit);
        if (ax == ArticulationDriveAxis.X) ab.xDrive = d; else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d; else ab.zDrive = d;

        for (int i = 0; i < 60; i++) Physics.Simulate(Time.fixedDeltaTime);
        Vector3 p1 = child.position;
        float moved = Vector3.Distance(p0, p1);
        Vector3 delta = p1 - p0;

        Debug.Log($"Anat: {label,-10} цель={d.target:F0}° лимит=[{d.lowerLimit:F0};{d.upperLimit:F0}] " +
                  $"→ сдвиг={moved:F3}м (X={delta.x:+0.00;-0.00} Y={delta.y:+0.00;-0.00} Z={delta.z:+0.00;-0.00}) " +
                  $"ожидание: {expect} {(moved > 0.02f ? "✓" : "✗")}");

        // вернуть
        ab.xDrive = R(ab.xDrive); ab.yDrive = R(ab.yDrive); ab.zDrive = R(ab.zDrive);
        for (int i = 0; i < 20; i++) Physics.Simulate(Time.fixedDeltaTime);
    }

    static ArticulationDrive R(ArticulationDrive d)
    {
        d.stiffness = 0f; d.damping = 0f; d.forceLimit = 0f; d.target = 0f;
        return d;
    }
}