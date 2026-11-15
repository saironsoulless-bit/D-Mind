// RoxyFingerAxis.cs (Editor) — детерминированно: какая ЛОКАЛЬНАЯ ось гнёт палец.
// Для пальцев профилировка шумная (длина 2 см), поэтому измеряем НАПРЯМУЮ:
// берём вектор «от сустава к ребёнку» в локальных координатах и смотрим,
// какая ось ему перпендикулярна и соответствует сгибу кисти.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class RoxyFingerAxis
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Roxy/RagdollScene.unity", SceneOpenMode());
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.SyncTransforms();
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        var fingers = new[] {
            "L_IndexA_jnt_036","L_IndexB_jnt_037","L_MiddleA_jnt_034","L_MiddleB_jnt_035",
            "L_PinkyA_jnt_032","L_PinkyB_jnt_033","L_ThumbA_jnt_038","L_ThumbB_jnt_039",
            "R_IndexA_jnt_050","R_IndexB_jnt_051","R_MiddleA_jnt_048","R_MiddleB_jnt_049",
            "R_PinkyA_jnt_046","R_PinkyB_jnt_047","R_ThumbA_jnt_052","R_ThumbB_jnt_053" };

        foreach (var nm in fingers)
        {
            var go = GameObject.Find(nm);
            if (go == null || go.transform.childCount == 0) { Debug.Log($"FA: {nm} нет"); continue; }
            var ab = go.GetComponent<ArticulationBody>();
            var child = go.transform.GetChild(0);

            // 1. локальное направление на ребёнка
            Vector3 dLocal = go.transform.InverseTransformPoint(child.position).normalized;

            // 2. мировая ось сгиба кисти = ось, вокруг которой вращается кулак.
            //    Возьмём направление «ладонь вверх/вниз» — проще: ось X тела (вбок).
            Vector3 bodySide = (GameObject.Find("R_UpperLeg_jnt_058").transform.position -
                                GameObject.Find("L_UpperLeg_jnt_054").transform.position).normalized;
            Vector3 flexAxisWorld = bodySide;   // пальцы сгибаются «в ладонь» вокруг этой оси

            // 3. как эта мировая ось выглядит в ЛОКАЛЬНЫХ координатах пальца
            Vector3 flexLocal = go.transform.InverseTransformDirection(flexAxisWorld);
            float ax = Mathf.Abs(flexLocal.x), ay = Mathf.Abs(flexLocal.y), az = Mathf.Abs(flexLocal.z);
            string best = ax >= ay && ax >= az ? "X" : (az >= ay ? "Z" : "Y");

            // 4. проверим измерением: толкаем каждую ось на 40° и смотрим
            //    куда уходит кончик ОТНОСИТЕЛЬНО направления пальца
            string measured = "-"; float bestPerp = -1f;
            foreach (var axis in new[] { ArticulationDriveAxis.X, ArticulationDriveAxis.Y, ArticulationDriveAxis.Z })
            {
                Zero(ab);
                for (int i = 0; i < 12; i++) Physics.Simulate(Time.fixedDeltaTime);
                Vector3 p0 = child.position;
                Vector3 dir0 = (child.position - go.transform.position).normalized;

                var d = Get(ab, axis);
                d.stiffness = 20000f; d.damping = 500f; d.forceLimit = 2000f;
                d.lowerLimit = -170f; d.upperLimit = 170f;
                d.target = 40f;
                Set(ab, axis, d);

                for (int i = 0; i < 40; i++) Physics.Simulate(Time.fixedDeltaTime);
                Vector3 dir1 = (child.position - go.transform.position).normalized;

                // насколько сильно изменилось НАПРАВЛЕНИЕ пальца (это и есть сгиб)
                float angle = Vector3.Angle(dir0, dir1);
                if (angle > bestPerp) { bestPerp = angle; measured = axis.ToString(); }

                Zero(ab);
                for (int i = 0; i < 12; i++) Physics.Simulate(Time.fixedDeltaTime);
            }

            Debug.Log($"FA: {nm,-22} dLocal=({dLocal.x:+0.00},{dLocal.y:+0.00},{dLocal.z:+0.00}) " +
                      $"геометрия→{best} измерено→{measured} ({bestPerp:F0}°) " +
                      $"{(best == measured ? "СОВПАЛО ✓" : "расхождение")}");
        }
        EditorApplication.Exit(0);
    }

    static UnityEditor.SceneManagement.OpenSceneMode SceneOpenMode()
        => UnityEditor.SceneManagement.OpenSceneMode.Single;

    static void Zero(ArticulationBody ab)
    { ab.xDrive = C(ab.xDrive); ab.yDrive = C(ab.yDrive); ab.zDrive = C(ab.zDrive); }
    static ArticulationDrive C(ArticulationDrive d)
    { d.stiffness = 0f; d.damping = 0f; d.forceLimit = 0f; return d; }
    static ArticulationDrive Get(ArticulationBody ab, ArticulationDriveAxis a)
        => a == ArticulationDriveAxis.X ? ab.xDrive : a == ArticulationDriveAxis.Y ? ab.yDrive : ab.zDrive;
    static void Set(ArticulationBody ab, ArticulationDriveAxis a, ArticulationDrive d)
    {
        if (a == ArticulationDriveAxis.X) ab.xDrive = d;
        else if (a == ArticulationDriveAxis.Y) ab.yDrive = d;
        else ab.zDrive = d;
    }
}