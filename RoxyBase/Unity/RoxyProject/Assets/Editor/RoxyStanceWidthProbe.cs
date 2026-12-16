using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОДБОР ШИРИНЫ СТОЙКИ: при какой ширине стопы перестают входить друг в друга.
///
/// ПОЧЕМУ. Раньше коллизия левая-правая была выключена, и стопы стояли
/// внахлёст (0.17 м между центрами при сферах стопы, которые при такой
/// ширине пересекаются). После включения коллизиии «лапа на лапе» стало
/// видно, и решатель выталкивает стопы — она падает даже в тонусе.
///
/// Здесь перебираем ширину стойки и для каждой считаем ПЕРЕКРЫТИЕ между
/// коллайдерами левой и правой стопы/носка. Выбираем минимальную ширину,
/// при которой перекрытия НЕТ.
/// </summary>
public static class RoxyStanceWidthProbe
{
    const string ScenePath = "Assets/Scenes/Stage15_Ragdoll.unity";
    const string OutLog = @"C:\SAIRON\RoxyBase\Docs\stance_width.log";
    static readonly StringBuilder R = new StringBuilder();
    static void L(string s) { R.AppendLine(s); Debug.Log("[SWIDTH] " + s); }

    [MenuItem("Roxy/Ширина стойки: убрать наложение стоп")]
    public static void Run()
    {
        R.Clear();
        L($"# ШИРИНА СТОЙКИ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L("");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        if (root == null) { L("нет ROXY_MASTER"); Finish(); return; }

        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        var rig = root.GetComponent<RagdollRig>();
        var mus = root.GetComponent<RoxyMuscles>();
        var bal = root.GetComponent<RoxyBalance>();
        rig.EnsureInit(); mus.EnsureInit(); bal.EnsureInit();

        var hips = Find(root, "Hips");
        var lf = Find(root, "Left Foot");
        var rf = Find(root, "Right Foot");
        var lt = Find(root, "Left Toe");
        var rt = Find(root, "Right Toe");
        if (lf == null || rf == null) { L("нет костей стоп"); Finish(); return; }

        L($"{"ширина, м",10} | {"перекрытие foot-foot, см",24} | {"перекрытие toe-toe, см",22} | вердикт");
        L(new string('-', 96));

        float best = -1f;
        foreach (float w in new[] { 0.17f, 0.19f, 0.21f, 0.23f, 0.25f, 0.27f, 0.29f, 0.32f })
        {
            // ставим стойку и разводим стопы
            rig.SetFrozen(true);
            mus.PrepareForStance();
            rig.ResetPose();
            rig.SetFrozen(false);
            Physics.SyncTransforms();

            bal.SetStanceWidth(w);
            Physics.SyncTransforms();

            float penFoot = MaxPenetration(lf, rf);
            float penToe = MaxPenetration(lt, rt);

            string verdict = (penFoot <= 0.0005f && penToe <= 0.0005f)
                ? "ЧИСТО (можно ставить)"
                : "стопы пересекаются";
            if (penFoot <= 0.0005f && penToe <= 0.0005f && best < 0f) best = w;

            L($"{w,10:F2} | {penFoot * 100,24:F2} | {penToe * 100,22:F2} | {verdict}");
        }

        L("");
        if (best > 0f)
        {
            L($"МИНИМАЛЬНАЯ ЧИСТАЯ ШИРИНА: {best:F2} м");
            L($"Ноги: расстояние между центрами стоп {best:F2} м " +
              $"(для 105 кг и стоп с сферами — это ближе к человеческой постановке, чем 0.17)");
        }
        else L("даже 0.32 м даёт перекрытие — смотреть размеры коллайдеров стоп");

        Finish();
    }

    static float MaxPenetration(Transform a, Transform b)
    {
        if (a == null || b == null) return 0f;
        float worst = 0f;
        foreach (var ca in a.GetComponents<Collider>())
            foreach (var cb in b.GetComponents<Collider>())
            {
                if (ca == null || cb == null) continue;
                if (Physics.ComputePenetration(ca, a.position, a.rotation,
                        cb, b.position, b.rotation, out _, out float depth))
                    worst = Mathf.Max(worst, depth);
            }
        return worst;
    }

    static Transform Find(GameObject root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    static void Finish()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}
