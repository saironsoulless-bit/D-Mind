// RoxyAxisTruth.cs (Editor) — ТОЧНЫЙ замер: какая ось даёт сгиб (сагитталь).
// Для каждого сустава гнём каждую ось ДО УПОРА и смотрим проекцию на «вперёд» тела.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyAxisTruth
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RoxyScene.unity", OpenSceneMode.Single);
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.defaultSolverIterations = 20;
        Physics.defaultSolverVelocityIterations = 10;
        Physics.SyncTransforms();
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        // базис тела
        Vector3 hipL = GameObject.Find("L_UpperLeg_jnt_054").transform.position;
        Vector3 hipR = GameObject.Find("R_UpperLeg_jnt_058").transform.position;
        Vector3 footL = GameObject.Find("L_Toe_jnt_057").transform.position;
        Vector3 headP = GameObject.Find("Head_jnt_06").transform.position;

        Vector3 bodyUp = (headP - footL).normalized;
        Vector3 hipAxis = (hipR - hipL).normalized;
        Vector3 bodyFwd = Vector3.Cross(bodyUp, hipAxis).normalized;
        Debug.Log($"TR: bodyUp={bodyUp:F3} fwd={bodyFwd:F3} side={hipAxis:F3}");

        // тестируем ПАРЫ костей (левая/правая), чтобы понять симметрию
        string[] bones = {
            "L_Knee_jnt_055", "R_Knee_jnt_059",
            "L_UpperLeg_jnt_054", "R_UpperLeg_jnt_058",
            "L_Elbow_jnt_029", "R_Elbow_jnt_043",
            "L_Shoulder_jnt_028", "R_Shoulder_jnt_042",
            "L_Ankle_jnt_056", "R_Ankle_jnt_060",
            "Neck_jnt_05", "Spine_jnt_03", "Head_jnt_06"
        };

        foreach (var nm in bones)
        {
            var go = GameObject.Find(nm);
            if (go == null || go.transform.childCount == 0) { Debug.Log($"TR: {nm} — нет"); continue; }
            var ab = go.GetComponent<ArticulationBody>();
            var child = go.transform.GetChild(0);

            // запоминаем лимиты/покой
            var lim = new[] { ab.xDrive.lowerLimit, ab.yDrive.lowerLimit, ab.zDrive.lowerLimit };
            var limU = new[] { ab.xDrive.upperLimit, ab.yDrive.upperLimit, ab.zDrive.upperLimit };
            var rest = new float[3];
            var jp = ab.jointPosition;
            for (int i = 0; i < 3 && i < jp.dofCount; i++) rest[i] = jp[i] * Mathf.Rad2Deg;

            float bestFwd = 0f; string bestAx = "-"; bool bestToLo = true;

            foreach (var ax in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
            {
                int idx = ax == ArticulationDriveAxis.X ? 0 : ax == ArticulationDriveAxis.Y ? 1 : 2;

                foreach (bool toLo in new[] { true, false })
                {
                    Zero(ab);
                    for (int i = 0; i < 25; i++) Physics.Simulate(Time.fixedDeltaTime);
                    Vector3 p0 = child.position;

                    float tgt = toLo ? lim[idx] : limU[idx];
                    if (Mathf.Abs(tgt) < 15f) continue;   // ось почти не ходит — пропуск

                    var d = ax == ArticulationDriveAxis.X ? ab.xDrive : ax == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;
                    d.stiffness = 9000f; d.damping = 250f; d.forceLimit = 2500f;
                    d.lowerLimit = lim[idx]; d.upperLimit = limU[idx];
                    d.target = Mathf.Clamp(tgt, lim[idx], limU[idx]);
                    Set(ab, ax, d);

                    for (int i = 0; i < 55; i++) Physics.Simulate(Time.fixedDeltaTime);
                    Vector3 delta = child.position - p0;
                    float fwd = Vector3.Dot(delta, bodyFwd);
                    float side = Vector3.Dot(delta, hipAxis);
                    float up = Vector3.Dot(delta, bodyUp);

                    // сагитталь = движение вперёд-назад И малый боковой уход
                    if (Mathf.Abs(fwd) > Mathf.Abs(bestFwd) && Mathf.Abs(fwd) > Mathf.Abs(side) * 1.2f)
                    {
                        bestFwd = fwd; bestAx = ax.ToString() + (toLo ? "-lo" : "-hi");
                    }

                    Zero(ab);
                    for (int i = 0; i < 25; i++) Physics.Simulate(Time.fixedDeltaTime);
                }
            }

            Debug.Log($"TR: {nm,-22} СГИБ по {bestAx} (fwd={bestFwd:+0.00;-0.00}) " +
                      $"лимиты X=[{lim[0]:F0};{limU[0]:F0}] Y=[{lim[1]:F0};{limU[1]:F0}] Z=[{lim[2]:F0};{limU[2]:F0}]");
        }

        EditorApplication.Exit(0);
    }

    static void Zero(ArticulationBody ab)
    {
        ab.xDrive = C(ab.xDrive); ab.yDrive = C(ab.yDrive); ab.zDrive = C(ab.zDrive);
    }
    static ArticulationDrive C(ArticulationDrive d)
    {
        d.stiffness = 0f; d.damping = 0f; d.forceLimit = 0f; return d;
    }
    static void Set(ArticulationBody ab, ArticulationDriveAxis ax, ArticulationDrive d)
    {
        if (ax == ArticulationDriveAxis.X) ab.xDrive = d;
        else if (ax == ArticulationDriveAxis.Y) ab.yDrive = d;
        else ab.zDrive = d;
    }
}