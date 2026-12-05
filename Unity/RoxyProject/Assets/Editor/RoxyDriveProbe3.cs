using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ПОИСК БЛОКИРАТОРА ПРИВОДА В РЕАЛЬНОЙ СЦЕНЕ.
/// По очереди снимает подозреваемых и смотрит, когда привод оживёт.
/// </summary>
public static class RoxyDriveProbe3
{
    const string OutLog = "C:/SAIRON/Roxy/Docs/drive_probe3.log";
    static readonly StringBuilder R = new StringBuilder();
    static void Line(string s) { R.AppendLine(s); Debug.Log(s); }

    [MenuItem("Roxy/Тест привода 3")]
    public static void Run()
    {
        R.Clear();
        Line($"# ПОИСК БЛОКИРАТОРА  {DateTime.Now:HH:mm:ss}");

        var prev = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        var prevG = Physics.gravity;
        Physics.gravity = Vector3.zero;

        EditorSceneManager.OpenScene("Assets/Scenes/Stage15_Ragdoll.unity", OpenSceneMode.Single);
        var root = GameObject.Find("ROXY_MASTER");
        var mus = root.GetComponent<RoxyMuscles>();
        var rig = root.GetComponent<RagdollRig>();
        mus.EnsureInit(); rig.EnsureInit();
        rig.SetFrozen(false);
        mus.RestoreAll();

        var foot = Find(root, "Left Foot");
        var fj = foot.GetComponent<ConfigurableJoint>();

        float Probe(string label)
        {
            mus.SetTarget("Left Foot", 0f);
            Physics.SyncTransforms();
            Quaternion a = foot.localRotation;
            foreach (var rb in rig.bodies)
                if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            mus.SetTarget("Left Foot", 20f);
            Physics.SyncTransforms();
            float mx = 0f;
            for (int i = 0; i < 120; i++)
            {
                Physics.Simulate(1f / 60f);
                Physics.SyncTransforms();
                mx = Mathf.Max(mx, Quaternion.Angle(a, foot.localRotation));
            }
            Line($"  {label}: {mx:F2}°");
            return mx;
        }

        Line("");
        Line("=== ПОШАГОВО ===");
        Probe("как есть");

        // 1. отключить все коллайдеры
        var cols = root.GetComponentsInChildren<Collider>(true);
        foreach (var c in cols) c.enabled = false;
        Probe("все коллайдеры персонажа отключены");
        foreach (var c in cols) c.enabled = true;

        // 2. отключить коллайдер пола
        var floor = GameObject.Find("Floor");
        var fcol = floor != null ? floor.GetComponent<Collider>() : null;
        if (fcol != null) fcol.enabled = false;
        Probe("пол без коллайдера");
        if (fcol != null) fcol.enabled = true;

        // 3. снять проекцию
        var pm = fj.projectionMode;
        fj.projectionMode = JointProjectionMode.None;
        Probe("projectionMode=None");
        fj.projectionMode = pm;

        // 4. отключить preprocessing
        bool pp = fj.enablePreprocessing;
        fj.enablePreprocessing = false;
        Probe("enablePreprocessing=false");
        fj.enablePreprocessing = pp;

        // 5. убрать лимиты
        fj.angularXMotion = ConfigurableJointMotion.Free;
        fj.angularYMotion = ConfigurableJointMotion.Free;
        fj.angularZMotion = ConfigurableJointMotion.Free;
        Probe("лимиты сняты (Free)");

        // 6. отключить дочерние шарниры стопы
        foreach (Transform c in foot)
        {
            var cj = c.GetComponent<ConfigurableJoint>();
            if (cj != null) UnityEngine.Object.DestroyImmediate(cj);
        }
        Probe("дочерние шарниры стопы отключены");

        // 7. увеличить силу
        var d = fj.slerpDrive;
        d.positionSpring = 100000f;
        d.positionDamper = 1000f;
        d.maximumForce = 100000f;
        fj.slerpDrive = d;
        Probe("spring/maxForce = 100000");

        // 8. отключить ВСЕ остальные шарниры персонажа
        foreach (var j in root.GetComponentsInChildren<ConfigurableJoint>(true))
            if (j != fj) UnityEngine.Object.DestroyImmediate(j);
        Probe("все прочие шарниры отключены");

        Line("");
        Line("=== ИТОГ ===");
        Line("  см. выше, на каком шаге угол стал > 2°");

        Physics.gravity = prevG;
        Physics.simulationMode = prev;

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