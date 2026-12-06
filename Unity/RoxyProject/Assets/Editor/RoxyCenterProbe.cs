using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ЦЕНТРОВКА ПОЗЫ: где ЦМ относительно середины между стопами.
///
/// Замер (weight_shift): в позе покоя доля веса на левой ноге 0.39, а не
/// 0.50. Значит ЦМ смещён ВПРАВО примерно на 2 см. Из-за этого «симметричный»
/// перенос веса получается асимметричным: до 0.60 влево надо сдвинуться на
/// 0.21, а до 0.40 вправо — всего на 0.01. Сеть училась валиться влево.
///
/// Проверяем: стопы, ЦМ, таз по X. И считаем, на сколько сдвинуть куклу,
/// чтобы ЦМ встал ровно над серединой стоп (как у человека с ровной стойкой).
/// </summary>
public static class RoxyCenterProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = "C:/SAIRON/Roxy/Docs/center.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Центовка позы")]
    public static void Run()
    {
        R.Clear();
        Line($"# ЦЕНТРОВКА ПОЗЫ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        rig.EnsureInit(); mus.EnsureInit();

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        mus.PrepareForStance();
        Physics.SyncTransforms();

        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");

        Vector3 com = Vector3.zero;
        float m = 0f;
        foreach (var rb in rig.bodies)
        {
            if (rb == null) continue;
            com += rb.position * rb.mass;
            m += rb.mass;
        }
        if (m > 1e-3f) com /= m;

        Line($"стопа L: x={lf.position.x:F4}  z={lf.position.z:F4}");
        Line($"стопа R: x={rf.position.x:F4}  z={rf.position.z:F4}");
        float midX = (lf.position.x + rf.position.x) * 0.5f;
        float midZ = (lf.position.z + rf.position.z) * 0.5f;
        Line($"середина стоп: x={midX:F4}  z={midZ:F4}");
        Line("");
        Line($"ЦМ: x={com.x:F4}  y={com.y:F4}  z={com.z:F4}");
        Line($"таз: x={rig.pelvis.position.x:F4}");
        Line("");
        float dx = com.x - midX;
        float dz = com.z - midZ;
        Line($"СМЕЩЕНИЕ ЦМ от середины стоп:");
        Line($"  вбок  {dx * 100:F2} см  ({(Mathf.Abs(dx) > 0.01f ? "ПЕРЕКОС" : "норма")})");
        Line($"  вперёд {dz * 100:F2} см");
        Line("");
        Line($"ширина стойки: {(rf.position.x - lf.position.x) * 100:F1} см");
        Line("");
        if (Mathf.Abs(dx) > 0.005f)
        {
            Line($"РЕКОМЕНДАЦИЯ: сдвинуть куклу по X на {-dx * 100:F2} см,");
            Line("чтобы ЦМ встал ровно над серединой стоп.");
            Line("Это НЕ скриптовое управление: это исходная стойка, как человек");
            Line("ставит вес ровно перед тем, как начать балансировать.");
        }
        else Line("Поза центрирована.");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }
}