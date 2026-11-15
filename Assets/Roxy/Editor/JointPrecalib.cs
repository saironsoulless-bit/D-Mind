// JointPrecalib.cs — профилировка осей суставов на ВРЕМЕННОЙ копии.
//
// ЗАЧЕМ: раньше профилировка шла в той же сцене, что и сохраняется. Она
// симулирует физику → тело сдвигалось и поза портилась («свернули шею»,
// «пальцы как вертолёты»). Теперь профилируем КЛОН, результаты — в таблицу,
// сохраняемая сцена вообще не симулируется.
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class JointPrecalib
{
    public struct Prof
    {
        public ArticulationDriveAxis flex, side, twist;
        public float flexRange;
    }

    public static Dictionary<string, Prof> Table = new Dictionary<string, Prof>();
    public static bool Ready => Table.Count > 0;

    public static void Calibrate()
    {
        Table.Clear();

        var assets = AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Roxy" });
        GameObject prefab = null;
        foreach (var g in assets)
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileName(path).Contains("Roxanne"))
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        if (prefab == null) { Debug.Log("Precalib: нет префаба"); return; }

        // временная сцена — сохраняемую НЕ ТРОГАЕМ
        var tmp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, tmp);

        var root = inst.GetComponentsInChildren<Transform>(true)
                       .FirstOrDefault(t => t.name == "Root_jnt_02");
        if (root == null) { Debug.Log("Precalib: нет Root_jnt_02"); return; }

        var all = root.GetComponentsInChildren<Transform>(true);
        foreach (var t in all)
        {
            var ab = t.gameObject.AddComponent<ArticulationBody>();
            ab.mass = 1f;
            ab.jointType = t.name == "Root_jnt_02" || t.name.Contains("_end_")
                         ? ArticulationJointType.FixedJoint : ArticulationJointType.SphericalJoint;
            ab.matchAnchors = true;
        }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = Vector3.zero;
        Physics.defaultSolverIterations = 10;
        Physics.defaultSolverVelocityIterations = 5;
        Time.fixedDeltaTime = 0.005f;
        Physics.SyncTransforms();
        Physics.Simulate(0.005f);
        Physics.SyncTransforms();

        // базис тела
        Vector3 bodyUp = Vector3.up, bodySide = Vector3.right, bodyFwd = Vector3.forward;
        var hL = all.FirstOrDefault(t => t.name == "L_UpperLeg_jnt_054");
        var hR = all.FirstOrDefault(t => t.name == "R_UpperLeg_jnt_058");
        var hd = all.FirstOrDefault(t => t.name == "Head_jnt_06");
        var ft = all.FirstOrDefault(t => t.name == "L_Toe_jnt_057");
        if (hL && hR && hd && ft)
        {
            bodyUp = (hd.position - ft.position).normalized;
            bodySide = (hR.position - hL.position).normalized;
            bodyFwd = Vector3.Cross(bodyUp, bodySide).normalized;
        }

        int n = 0;
        foreach (var t in all)
        {
            var ab = t.GetComponent<ArticulationBody>();
            if (ab == null || ab.jointType == ArticulationJointType.FixedJoint) continue;
            if (t.childCount == 0) continue;

            var p = JointProfiler.Measure(ab, t.GetChild(0), bodyFwd, bodySide, bodyUp);
            Table[t.name] = new Prof
            {
                flex = p.flex, side = p.side, twist = p.twist,
                flexRange = p.flexRange
            };
            n++;
        }

        Debug.Log($"Precalib: профилировано суставов={n}");
        foreach (var kv in Table.Take(6))
            Debug.Log($"Precalib:   {kv.Key} сгиб={kv.Value.flex} бок={kv.Value.side} скрутка={kv.Value.twist}");

        // уничтожаем временную сцену — поза сохраняемой не тронута
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Debug.Log("Precalib: временная сцена уничтожена");
    }
}