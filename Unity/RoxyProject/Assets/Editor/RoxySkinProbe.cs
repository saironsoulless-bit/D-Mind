using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПРОВЕРКА ОСЯЗАНИЯ: чувствует ли кукла вес на зонах стоп.
/// </summary>
public static class RoxySkinProbe
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/skin.log";

    [MenuItem("Roxy/Проверка осязания")]
    public static void Run()
    {
        var R = new StringBuilder();
        void Line(string s) { R.AppendLine(s); Debug.Log(s); }

        Line($"# ОСЯЗАНИЕ  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var rig = root.GetComponent<RagdollRig>();
        var skin = root.GetComponent<RoxySkin>();
        if (skin == null) skin = root.AddComponent<RoxySkin>();

        rig.EnsureInit();
        skin.rig = rig;
        skin.EnsureInit();

        Line($"сенсоров кожи: {skin.SensorCount}");
        Line($"коллайдеров тел: {rig.bodies.Length}");

        // 1. СТОИТ на фиксаторе — есть ли давление на стопы
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        rig.SetFrozen(true);
        Physics.SyncTransforms();
        skin.Sense();

        Line("");
        Line("=== СТОИТ (фиксатор) ===");
        Line($"  контактов: {skin.contactCount}, макс проникновение {skin.maxPenetration * 1000:F2} мм");
        Line($"  пятка L {skin.footPressureL[0]:F1} Н, носок L {skin.footPressureL[1]:F1} Н, " +
             $"внутр L {skin.footPressureL[2]:F1} Н, наружн L {skin.footPressureL[3]:F1} Н");
        Line($"  пятка R {skin.footPressureR[0]:F1} Н, носок R {skin.footPressureR[1]:F1} Н, " +
             $"внутр R {skin.footPressureR[2]:F1} Н, наружн R {skin.footPressureR[3]:F1} Н");
        Line($"  вес L {skin.weightLeft:F1} Н, вес R {skin.weightRight:F1} Н");
        Line($"  торс {skin.torsoPressure:F1}, голова {skin.headPressure:F1}, " +
             $"руки {skin.armPressure:F1}, бёдра {skin.hipPressure:F1}");

        // 2. СНЯТЬ фиксатор — вес должен вырасти (тело опирается)
        rig.SetFrozen(false);
        Physics.SyncTransforms();
        for (int i = 0; i < 60; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        skin.Sense();

        Line("");
        Line("=== СТОИТ (снят фиксатор, 1 с) ===");
        Line($"  контактов: {skin.contactCount}");
        Line($"  вес L {skin.weightLeft:F1} Н, вес R {skin.weightRight:F1} Н");
        Line($"  пятка L {skin.footPressureL[0]:F1}, носок L {skin.footPressureL[1]:F1}");
        Line($"  пятка R {skin.footPressureR[0]:F1}, носок R {skin.footPressureR[1]:F1}");

        // 3. наклонить — давление должно перераспределиться
        var hips = rig.pelvis;
        hips.GetComponent<Rigidbody>().AddForce(Vector3.forward * 200f, ForceMode.Force);
        for (int i = 0; i < 20; i++) { Physics.Simulate(1f / 60f); Physics.SyncTransforms(); }
        skin.Sense();

        Line("");
        Line("=== ПОСЛЕ ТОЛЧКА ВПЕРЁД ===");
        Line($"  пятка L {skin.footPressureL[0]:F1}, носок L {skin.footPressureL[1]:F1}");
        Line($"  пятка R {skin.footPressureR[0]:F1}, носок R {skin.footPressureR[1]:F1}");
        Line("  (при наклоне вперёд носок должен нагрузиться сильнее пятки)");

        Directory.CreateDirectory(Path.GetDirectoryName(OutLog));
        File.WriteAllText(OutLog, R.ToString());
        EditorApplication.Exit(0);
    }
}